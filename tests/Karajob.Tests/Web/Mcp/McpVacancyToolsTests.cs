using System.Text.Json;
using Karajob.Application.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Karajob.Tests.Web.Mcp;

public class McpVacancyToolsTests : IDisposable
{
  private const string IngestTool = "ingest_vacancy";
  private const string SearchTool = "search_vacancies";
  private const string GetTool = "get_vacancy";
  private const string Url = "https://example.com/jobs/mcp-1";

  private readonly string root = Path.Combine(Path.GetTempPath(), "karajob-web-mcp-vacancies-" + Guid.NewGuid().ToString("N"));
  private readonly WebApplicationFactory<Program> factory;

  [Fact]
  public async Task ListTools_ValidToken_ContainsIngestVacancyTool()
  {
    await using var client = await ConnectAsync();

    var tools = await client.ListToolsAsync();

    Assert.Contains(tools, t => t.Name == IngestTool);
  }

  [Fact]
  public async Task IngestVacancy_NewUrl_ReturnsStructuredResult()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(IngestTool, new Dictionary<string, object?>
    {
      ["url"] = Url,
      ["title"] = "Unity Developer at Acme",
    });

    var content = StructuredOf(result);
    Assert.NotEqual(Guid.Empty, content.GetProperty("vacancyId").GetGuid());
    Assert.False(content.GetProperty("alreadyExisted").GetBoolean());
    Assert.Equal(JsonValueKind.Array, content.GetProperty("warnings").ValueKind);
  }

  [Fact]
  public async Task IngestVacancy_SameUrlTwice_ReturnsExistingIdWithAlreadyExisted()
  {
    await using var client = await ConnectAsync();
    var args = new Dictionary<string, object?> { ["url"] = Url, ["title"] = "Unity Developer at Acme" };
    var first = StructuredOf(await client.CallToolAsync(IngestTool, args));

    var second = StructuredOf(await client.CallToolAsync(IngestTool, args));

    Assert.True(second.GetProperty("alreadyExisted").GetBoolean());
    Assert.Equal(first.GetProperty("vacancyId").GetGuid(), second.GetProperty("vacancyId").GetGuid());
    Assert.Single(second.GetProperty("warnings").EnumerateArray());
  }

  [Fact]
  public async Task IngestVacancy_InvalidUrl_ReturnsErrorWithMessage()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(IngestTool, new Dictionary<string, object?>
    {
      ["url"] = "not a url",
      ["title"] = "T",
    });

    Assert.True(result.IsError);
    Assert.False(string.IsNullOrWhiteSpace(TextOf(result)));
  }

  [Fact]
  public async Task ListTools_ValidToken_ContainsVacancyReadTools()
  {
    await using var client = await ConnectAsync();

    var tools = await client.ListToolsAsync();

    Assert.Contains(tools, t => t.Name == SearchTool);
    Assert.Contains(tools, t => t.Name == GetTool);
  }

  [Fact]
  public async Task SearchVacancies_AfterIngest_ReturnsTotalAndItemsWithStringEnums()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var content = StructuredOf(await client.CallToolAsync(SearchTool, new Dictionary<string, object?>()));

    Assert.Equal(1, content.GetProperty("total").GetInt32());
    var item = Assert.Single(content.GetProperty("items").EnumerateArray());
    Assert.Equal(id, item.GetProperty("id").GetGuid());
    Assert.Equal("Inbox", item.GetProperty("stage").GetString());
    Assert.Equal("AiLink", item.GetProperty("source").GetString());
  }

  [Theory]
  [InlineData("Inbox", 1)]
  [InlineData("Targeted", 0)]
  public async Task SearchVacancies_StageArgument_Filters(string stage, int expected)
  {
    await using var client = await ConnectAsync();
    await IngestAsync(client);

    var content = StructuredOf(await client.CallToolAsync(SearchTool, new Dictionary<string, object?> { ["stage"] = stage }));

    Assert.Equal(expected, content.GetProperty("total").GetInt32());
    Assert.Equal(expected, content.GetProperty("items").GetArrayLength());
  }

  [Fact]
  public async Task SearchVacancies_LimitZero_ReturnsErrorWithValidationMessage()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(SearchTool, new Dictionary<string, object?> { ["limit"] = 0 });

    Assert.True(result.IsError);
    var text = TextOf(result);
    Assert.False(string.IsNullOrWhiteSpace(text));
    // The SDK replaces the message of unexpected exceptions with this generic text.
    Assert.DoesNotContain("An error occurred invoking", text);
  }

  [Fact]
  public async Task GetVacancy_IngestedVacancy_ReturnsCard()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));

    Assert.Equal(id, card.GetProperty("id").GetGuid());
    Assert.Equal(Url, card.GetProperty("url").GetString());
    Assert.Equal("Unity Developer at Acme", card.GetProperty("title").GetString());
    Assert.Equal("Inbox", card.GetProperty("stage").GetString());
    Assert.Equal("AiLink", card.GetProperty("source").GetString());
    Assert.Equal(JsonValueKind.Array, card.GetProperty("timeline").ValueKind);
  }

  [Fact]
  public async Task GetVacancy_AnotherProfilesVacancy_ReturnsNotFoundError()
  {
    await using var owner = await ConnectAsync();
    var id = await IngestAsync(owner);
    await using var stranger = await ConnectAsync("Stranger");

    var result = await stranger.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id });

    Assert.True(result.IsError);
    Assert.Contains("not found", TextOf(result), StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task SearchVacancies_AnotherProfile_SeesNothing()
  {
    await using var owner = await ConnectAsync();
    await IngestAsync(owner);
    await using var stranger = await ConnectAsync("Stranger");

    var content = StructuredOf(await stranger.CallToolAsync(SearchTool, new Dictionary<string, object?>()));

    Assert.Equal(0, content.GetProperty("total").GetInt32());
    Assert.Equal(0, content.GetProperty("items").GetArrayLength());
  }

  public void Dispose()
  {
    factory.Dispose();
    if (Directory.Exists(root))
    {
      Directory.Delete(root, recursive: true);
    }
  }

  private static JsonElement StructuredOf(CallToolResult result)
  {
    Assert.NotEqual(true, result.IsError);
    Assert.NotNull(result.StructuredContent);
    return result.StructuredContent.Value;
  }

  private static string TextOf(CallToolResult result)
  {
    return string.Join(" ", result.Content.OfType<TextContentBlock>().Select(b => b.Text));
  }

  private static async Task<Guid> IngestAsync(McpClient client)
  {
    var content = StructuredOf(await client.CallToolAsync(IngestTool, new Dictionary<string, object?>
    {
      ["url"] = Url,
      ["title"] = "Unity Developer at Acme",
    }));
    return content.GetProperty("vacancyId").GetGuid();
  }

  private async Task<McpClient> ConnectAsync(string profileName = "Vacancies")
  {
    string token;
    using (var scope = factory.Services.CreateScope())
    {
      var users = scope.ServiceProvider.GetRequiredService<UserService>();
      var profile = await users.CreateAsync(new UserInput(profileName, "#26a69a"));
      token = await users.IssueApiTokenAsync(profile.Id);
    }

    var httpClient = ProfileClient.CreateClient(factory);
    var transport = new HttpClientTransport(
      new HttpClientTransportOptions
      {
        Endpoint = new Uri(httpClient.BaseAddress!, "/mcp"),
        TransportMode = HttpTransportMode.StreamableHttp,
        AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + token },
      },
      httpClient);
    return await McpClient.CreateAsync(transport);
  }

  public McpVacancyToolsTests()
  {
    factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Files:RootDirectory", root));
  }
}
