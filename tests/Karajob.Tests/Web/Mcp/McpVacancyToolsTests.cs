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

  private async Task<McpClient> ConnectAsync()
  {
    string token;
    using (var scope = factory.Services.CreateScope())
    {
      var users = scope.ServiceProvider.GetRequiredService<UserService>();
      var profile = await users.CreateAsync(new UserInput("Vacancies", "#26a69a"));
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
