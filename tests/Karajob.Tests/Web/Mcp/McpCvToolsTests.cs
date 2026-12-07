using System.Security.Claims;
using System.Text.Json;
using Karajob.Application.MasterProfiles;
using Karajob.Application.Persistence;
using Karajob.Application.Users;
using Karajob.Domain.Cvs;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Karajob.Tests.Web.Mcp;

public class McpCvToolsTests : IDisposable
{
  private const string McpPath = "/mcp";
  private const string CvToolName = "get_cv_text";
  private const string MasterProfileToolName = "get_master_profile";
  private static readonly DateTime Created = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

  private readonly string root = Path.Combine(Path.GetTempPath(), "karajob-web-mcp-cv-" + Guid.NewGuid().ToString("N"));
  private readonly WebApplicationFactory<Program> factory;

  [Fact]
  public async Task ListTools_ValidToken_ContainsCvTextAndMasterProfileTools()
  {
    await using var client = await ConnectNewProfileAsync("Lister");

    var tools = await client.ListToolsAsync();

    Assert.Contains(tools, t => t.Name == CvToolName);
    Assert.Contains(tools, t => t.Name == MasterProfileToolName);
  }

  [Fact]
  public async Task GetCvText_VersionIdOfTokenOwner_ReturnsItsText()
  {
    var profile = await CreateProfileAsync("Version reader");
    var cvName = UniqueName("CV");
    var cv = await AddCvAsync(profile.Id, cvName, ("v1.pdf", Created, "Jane Doe\nUnity Developer"));
    var version = cv.Versions.Single();
    await using var client = await ConnectAsync(profile.Id);

    var result = await client.CallToolAsync(CvToolName, new Dictionary<string, object?> { ["id"] = version.Id });

    Assert.NotEqual(true, result.IsError);
    var content = StructuredOf(result);
    Assert.Equal("Jane Doe\nUnity Developer", content.GetProperty("text").GetString());
    Assert.Equal(version.Id, content.GetProperty("cvVersionId").GetGuid());
    Assert.Equal(cv.Id, content.GetProperty("cvDocumentId").GetGuid());
    Assert.Equal(cvName, content.GetProperty("cvName").GetString());
    Assert.Equal("v1.pdf", content.GetProperty("fileName").GetString());
    Assert.Equal(Created, content.GetProperty("createdAt").GetDateTime().ToUniversalTime());
  }

  [Fact]
  public async Task GetCvText_CvIdOfTokenOwner_ReturnsNewestVersion()
  {
    var profile = await CreateProfileAsync("Newest reader");
    var cv = await AddCvAsync(
      profile.Id,
      UniqueName("CV"),
      ("old.pdf", Created, "Old edition"),
      ("new.pdf", Created.AddDays(2), "New edition"));
    await using var client = await ConnectAsync(profile.Id);

    var result = await client.CallToolAsync(CvToolName, new Dictionary<string, object?> { ["id"] = cv.Id });

    Assert.NotEqual(true, result.IsError);
    var content = StructuredOf(result);
    Assert.Equal("New edition", content.GetProperty("text").GetString());
    Assert.Equal("new.pdf", content.GetProperty("fileName").GetString());
  }

  [Fact]
  public async Task GetCvText_IdOfAnotherProfile_ReturnsToolError()
  {
    var owner = await CreateProfileAsync("Owner");
    var stranger = await CreateProfileAsync("Stranger");
    var foreign = await AddCvAsync(owner.Id, UniqueName("CV"), ("secret.pdf", Created, "Secret text"));
    await using var client = await ConnectAsync(stranger.Id);

    var byCv = await client.CallToolAsync(CvToolName, new Dictionary<string, object?> { ["id"] = foreign.Id });
    var byVersion = await client.CallToolAsync(CvToolName, new Dictionary<string, object?> { ["id"] = foreign.Versions.Single().Id });

    Assert.True(byCv.IsError);
    Assert.True(byVersion.IsError);
  }

  [Fact]
  public async Task GetCvText_UnknownId_ReturnsToolError()
  {
    await using var client = await ConnectNewProfileAsync("Unknown id");

    var result = await client.CallToolAsync(CvToolName, new Dictionary<string, object?> { ["id"] = Guid.NewGuid() });

    Assert.True(result.IsError);
  }

  [Fact]
  public async Task GetMasterProfile_FreshProfile_ReturnsNotExisting()
  {
    await using var client = await ConnectNewProfileAsync("Fresh");

    var result = await client.CallToolAsync(MasterProfileToolName);

    Assert.NotEqual(true, result.IsError);
    var content = StructuredOf(result);
    Assert.False(content.GetProperty("exists").GetBoolean());
    Assert.Equal(JsonValueKind.Null, content.GetProperty("markdown").ValueKind);
  }

  [Fact]
  public async Task GetMasterProfile_SavedProfile_ReturnsMarkdownAndVersionId()
  {
    var profile = await CreateProfileAsync("Saver");
    var versionId = await SaveMasterProfileAsync(profile.Id, "# Saved over MCP");
    await using var client = await ConnectAsync(profile.Id);

    var result = await client.CallToolAsync(MasterProfileToolName);

    Assert.NotEqual(true, result.IsError);
    var content = StructuredOf(result);
    Assert.True(content.GetProperty("exists").GetBoolean());
    Assert.Equal("# Saved over MCP", content.GetProperty("markdown").GetString());
    Assert.Equal(versionId, content.GetProperty("versionId").GetGuid());
    Assert.NotEqual(JsonValueKind.Null, content.GetProperty("savedAt").ValueKind);
  }

  [Fact]
  public async Task GetMasterProfile_AnotherProfileSavedOne_ReturnsNotExisting()
  {
    var saver = await CreateProfileAsync("Saver");
    var reader = await CreateProfileAsync("Reader");
    await SaveMasterProfileAsync(saver.Id, "# Not yours");
    await using var client = await ConnectAsync(reader.Id);

    var content = StructuredOf(await client.CallToolAsync(MasterProfileToolName));

    Assert.False(content.GetProperty("exists").GetBoolean());
  }

  public void Dispose()
  {
    factory.Dispose();
    if (Directory.Exists(root))
    {
      Directory.Delete(root, recursive: true);
    }
  }

  private static string UniqueName(string prefix)
  {
    return $"{prefix} {Guid.NewGuid():N}";
  }

  private static JsonElement StructuredOf(CallToolResult result)
  {
    Assert.NotNull(result.StructuredContent);
    return result.StructuredContent.Value;
  }

  private static IServiceScope ScopeFor(IServiceProvider services, Guid userId)
  {
    var scope = services.CreateScope();
    var currentUser = Assert.IsType<ProfileCurrentUser>(scope.ServiceProvider.GetRequiredService<ICurrentUser>());
    currentUser.SetUser(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test")));
    return scope;
  }

  private async Task<McpClient> ConnectNewProfileAsync(string name)
  {
    var profile = await CreateProfileAsync(name);
    return await ConnectAsync(profile.Id);
  }

  private async Task<McpClient> ConnectAsync(Guid userId)
  {
    string token;
    using (var scope = factory.Services.CreateScope())
    {
      token = await scope.ServiceProvider.GetRequiredService<UserService>().IssueApiTokenAsync(userId);
    }

    var httpClient = ProfileClient.CreateClient(factory);
    var options = new HttpClientTransportOptions
    {
      Endpoint = new Uri(httpClient.BaseAddress!, McpPath),
      TransportMode = HttpTransportMode.StreamableHttp,
      AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + token },
    };
    return await McpClient.CreateAsync(new HttpClientTransport(options, httpClient));
  }

  private async Task<UserDto> CreateProfileAsync(string name)
  {
    using var scope = factory.Services.CreateScope();
    return await scope.ServiceProvider.GetRequiredService<UserService>().CreateAsync(new UserInput(name, "#26a69a"));
  }

  private async Task<CvSeed> AddCvAsync(Guid userId, string name, params (string FileName, DateTime CreatedAt, string? Text)[] versions)
  {
    var document = new CvDocument(userId, name, SeedData.EnglishLanguageId, Created);
    var seeded = new List<Guid>();
    foreach (var (fileName, createdAt, text) in versions)
    {
      var version = document.AddVersion(fileName, $"cv/{userId:N}/{Guid.NewGuid():N}.pdf", "application/pdf", 10, null, createdAt, text);
      seeded.Add(version.Id);
    }

    using var scope = ScopeFor(factory.Services, userId);
    await using var db = await scope.ServiceProvider.GetRequiredService<IKarajobDbContextFactory>().CreateDbContextAsync();
    db.CvDocuments.Add(document);
    await db.SaveChangesAsync();
    return new CvSeed(document.Id, seeded.Select(id => new SeededVersion(id)).ToList());
  }

  private async Task<Guid> SaveMasterProfileAsync(Guid userId, string markdown)
  {
    using var scope = ScopeFor(factory.Services, userId);
    var details = await scope.ServiceProvider.GetRequiredService<MasterProfileService>().SaveAsync(new MasterProfileInput(markdown, null));
    return details.CurrentVersionId;
  }

  private record SeededVersion(Guid Id);

  private record CvSeed(Guid Id, IReadOnlyList<SeededVersion> Versions);

  public McpCvToolsTests()
  {
    factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Files:RootDirectory", root));
  }
}
