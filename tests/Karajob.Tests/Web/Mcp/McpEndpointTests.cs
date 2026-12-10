using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Karajob.Application.Cvs;
using Karajob.Application.Tracks;
using Karajob.Application.Users;
using Karajob.Domain.Tracks;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Karajob.Tests.Web.Mcp;

public class McpEndpointTests : IDisposable
{
  private const string McpPath = "/mcp";
  private const string ToolName = "get_search_context";
  private const string InitializeBody =
    """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"tests","version":"1.0"}}}""";

  private readonly string root = Path.Combine(Path.GetTempPath(), "karajob-web-mcp-" + Guid.NewGuid().ToString("N"));
  private readonly WebApplicationFactory<Program> factory;

  [Fact]
  public async Task Post_InitializeWithoutAuthorization_ReturnsUnauthorizedWithoutRedirectOrHtml()
  {
    var client = ProfileClient.CreateClient(factory);

    var response = await PostInitializeAsync(client, null);

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Null(response.Headers.Location);
    Assert.DoesNotContain("<html", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task Post_InitializeWithWrongToken_ReturnsUnauthorizedWithoutRedirectOrHtml()
  {
    var client = ProfileClient.CreateClient(factory);

    var response = await PostInitializeAsync(client, "kj_" + new string('0', 64));

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Null(response.Headers.Location);
    Assert.DoesNotContain("<html", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task Post_InitializeWithProfileCookieOnly_ReturnsUnauthorized()
  {
    var client = await ProfileClient.AuthenticatedClientAsync(factory, SeedData.OwnerId);

    var response = await PostInitializeAsync(client, null);

    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Theory]
  [InlineData("GET")]
  [InlineData("DELETE")]
  public async Task NonPostWithoutAuthorization_IsNotServed(string method)
  {
    var client = ProfileClient.CreateClient(factory);

    var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), McpPath));

    Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
  }

  [Fact]
  public async Task Post_InitializeWithValidToken_ReturnsOk()
  {
    var profile = await CreateProfileAsync("Initialize");
    var token = await IssueTokenAsync(profile.Id);
    var client = ProfileClient.CreateClient(factory);

    var response = await PostInitializeAsync(client, token);

    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
  }

  [Fact]
  public async Task CreateClient_WithoutToken_Throws()
  {
    var httpClient = ProfileClient.CreateClient(factory);

    var exception = await Assert.ThrowsAsync<HttpRequestException>(() => ConnectAsync(httpClient, null));

    Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
  }

  [Fact]
  public async Task CreateClient_WithWrongToken_Throws()
  {
    var httpClient = ProfileClient.CreateClient(factory);

    var exception = await Assert.ThrowsAsync<HttpRequestException>(() => ConnectAsync(httpClient, "kj_" + new string('0', 64)));

    Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
  }

  [Fact]
  public async Task CreateClient_WithRevokedToken_Throws()
  {
    var profile = await CreateProfileAsync("Revoked");
    var token = await IssueTokenAsync(profile.Id);
    using (var scope = factory.Services.CreateScope())
    {
      await scope.ServiceProvider.GetRequiredService<UserService>().RevokeApiTokenAsync(profile.Id);
    }

    var httpClient = ProfileClient.CreateClient(factory);

    var exception = await Assert.ThrowsAsync<HttpRequestException>(() => ConnectAsync(httpClient, token));

    Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
  }

  [Fact]
  public async Task ListTools_ValidToken_ContainsGetSearchContext()
  {
    var profile = await CreateProfileAsync("Lister");
    var token = await IssueTokenAsync(profile.Id);
    await using var client = await ConnectAsync(ProfileClient.CreateClient(factory), token);

    var tools = await client.ListToolsAsync();

    Assert.Contains(tools, t => t.Name == ToolName);
  }

  [Fact]
  public async Task CallTool_NewProfile_ReturnsStructuredContentWithEmptyTracksAndCvs()
  {
    var profile = await CreateProfileAsync("Fresh");
    var token = await IssueTokenAsync(profile.Id);
    await using var client = await ConnectAsync(ProfileClient.CreateClient(factory), token);

    var result = await client.CallToolAsync(ToolName);

    Assert.NotEqual(true, result.IsError);
    var content = StructuredOf(result);
    Assert.Equal(JsonValueKind.Object, content.GetProperty("goal").ValueKind);
    Assert.Empty(content.GetProperty("tracks").EnumerateArray());
    Assert.Empty(content.GetProperty("cvs").EnumerateArray());
  }

  [Fact]
  public async Task CallTool_ProfileWithTrackAndCv_ReturnsThatTrackAndCvInStructuredContent()
  {
    var profile = await CreateProfileAsync("Owner of data");
    var trackName = UniqueName("Track");
    var cvName = UniqueName("CV");
    var cv = await CreateCvAsync(profile.Id, cvName);
    await CreateTrackAsync(profile.Id, trackName, cv.Id);
    var token = await IssueTokenAsync(profile.Id);
    await using var client = await ConnectAsync(ProfileClient.CreateClient(factory), token);

    var result = await client.CallToolAsync(ToolName);

    var content = StructuredOf(result);
    var track = Assert.Single(content.GetProperty("tracks").EnumerateArray());
    Assert.Equal(trackName, track.GetProperty("name").GetString());
    Assert.Equal(cv.Id, track.GetProperty("primaryCvDocumentId").GetGuid());
    Assert.Equal(cvName, track.GetProperty("primaryCvName").GetString());
    Assert.Equal("en", track.GetProperty("language").GetString());
    var cvSummary = Assert.Single(content.GetProperty("cvs").EnumerateArray());
    Assert.Equal(cvName, cvSummary.GetProperty("name").GetString());
    Assert.Equal("cv.pdf", Assert.Single(cvSummary.GetProperty("versions").EnumerateArray()).GetProperty("fileName").GetString());
  }

  [Fact]
  public async Task CallTool_TrackWithAdditionalRole_ReturnsAdditionalRolesInStructuredContent()
  {
    var profile = await CreateProfileAsync("Multi role");
    await CreateTrackAsync(profile.Id, UniqueName("Track"), null, [SeedData.UnrealDeveloperRoleId]);
    var token = await IssueTokenAsync(profile.Id);
    await using var client = await ConnectAsync(ProfileClient.CreateClient(factory), token);

    var result = await client.CallToolAsync(ToolName);

    var track = Assert.Single(StructuredOf(result).GetProperty("tracks").EnumerateArray());
    Assert.Equal("Unity Developer", track.GetProperty("role").GetString());
    Assert.Equal(["Unreal Developer"], track.GetProperty("additionalRoles").EnumerateArray().Select(r => r.GetString()));
  }

  [Fact]
  public async Task CallTool_ProfileWithCoverLetterInstructions_ReturnsThemInStructuredContent()
  {
    var profile = await CreateProfileAsync("Cover letter");
    using (var scope = factory.Services.CreateScope())
    {
      await scope.ServiceProvider.GetRequiredService<UserService>().SetCoverLetterInstructionsAsync(profile.Id, "Keep it short.");
    }

    var token = await IssueTokenAsync(profile.Id);
    await using var client = await ConnectAsync(ProfileClient.CreateClient(factory), token);

    var result = await client.CallToolAsync(ToolName);

    Assert.Equal("Keep it short.", StructuredOf(result).GetProperty("coverLetterInstructions").GetString());
  }

  [Fact]
  public async Task CallTool_TextContentBlock_CarriesTheSameJsonAsStructuredContent()
  {
    var profile = await CreateProfileAsync("Text block");
    var trackName = UniqueName("Track");
    await CreateTrackAsync(profile.Id, trackName, null);
    var token = await IssueTokenAsync(profile.Id);
    await using var client = await ConnectAsync(ProfileClient.CreateClient(factory), token);

    var result = await client.CallToolAsync(ToolName);

    var text = Assert.Single(result.Content.OfType<TextContentBlock>());
    var fromText = JsonDocument.Parse(text.Text).RootElement;
    Assert.Equal(trackName, Assert.Single(fromText.GetProperty("tracks").EnumerateArray()).GetProperty("name").GetString());
    Assert.Equal(Names(StructuredOf(result), "tracks"), Names(fromText, "tracks"));
  }

  [Fact]
  public async Task CallTool_TwoProfilesWithTheirOwnTokens_EachSeesOnlyOwnTracksAndCvs()
  {
    var first = await CreateProfileAsync("First");
    var second = await CreateProfileAsync("Second");
    var firstTrack = UniqueName("TrackA");
    var secondTrack = UniqueName("TrackB");
    var firstCv = UniqueName("CvA");
    var secondCv = UniqueName("CvB");
    await CreateTrackAsync(first.Id, firstTrack, null);
    await CreateCvAsync(first.Id, firstCv);
    await CreateTrackAsync(second.Id, secondTrack, null);
    await CreateCvAsync(second.Id, secondCv);
    var firstToken = await IssueTokenAsync(first.Id);
    var secondToken = await IssueTokenAsync(second.Id);

    await using var firstClient = await ConnectAsync(ProfileClient.CreateClient(factory), firstToken);
    await using var secondClient = await ConnectAsync(ProfileClient.CreateClient(factory), secondToken);
    var firstContent = StructuredOf(await firstClient.CallToolAsync(ToolName));
    var secondContent = StructuredOf(await secondClient.CallToolAsync(ToolName));

    Assert.Equal([firstTrack], Names(firstContent, "tracks"));
    Assert.Equal([firstCv], Names(firstContent, "cvs"));
    Assert.Equal([secondTrack], Names(secondContent, "tracks"));
    Assert.Equal([secondCv], Names(secondContent, "cvs"));
  }

  [Fact]
  public async Task CallTool_CookieOfOneProfileAndTokenOfAnother_ReturnsTokenOwnersData()
  {
    var tokenOwner = await CreateProfileAsync("Token owner");
    var ownerTrack = UniqueName("TokenOwnerTrack");
    var cookieTrack = UniqueName("CookieTrack");
    await CreateTrackAsync(tokenOwner.Id, ownerTrack, null);
    await CreateTrackAsync(SeedData.OwnerId, cookieTrack, null);
    var token = await IssueTokenAsync(tokenOwner.Id);
    var httpClient = await ProfileClient.AuthenticatedClientAsync(factory, SeedData.OwnerId);
    await using var client = await ConnectAsync(httpClient, token);

    var content = StructuredOf(await client.CallToolAsync(ToolName));

    var names = Names(content, "tracks");
    Assert.Contains(ownerTrack, names);
    Assert.DoesNotContain(cookieTrack, names);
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

  private static List<string> Names(JsonElement content, string property)
  {
    return content.GetProperty(property).EnumerateArray().Select(e => e.GetProperty("name").GetString()!).ToList();
  }

  private static async Task<HttpResponseMessage> PostInitializeAsync(HttpClient client, string? token)
  {
    var request = new HttpRequestMessage(HttpMethod.Post, McpPath)
    {
      Content = new StringContent(InitializeBody, Encoding.UTF8, "application/json"),
    };
    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
    if (token is not null)
    {
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    return await client.SendAsync(request);
  }

  private static async Task<McpClient> ConnectAsync(HttpClient httpClient, string? token)
  {
    var options = new HttpClientTransportOptions
    {
      Endpoint = new Uri(httpClient.BaseAddress!, McpPath),
      TransportMode = HttpTransportMode.StreamableHttp,
    };
    if (token is not null)
    {
      options.AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + token };
    }

    var transport = new HttpClientTransport(options, httpClient);
    return await McpClient.CreateAsync(transport);
  }

  private async Task<UserDto> CreateProfileAsync(string name)
  {
    using var scope = factory.Services.CreateScope();
    return await scope.ServiceProvider.GetRequiredService<UserService>().CreateAsync(new UserInput(name, "#26a69a"));
  }

  private async Task<string> IssueTokenAsync(Guid userId)
  {
    using var scope = factory.Services.CreateScope();
    return await scope.ServiceProvider.GetRequiredService<UserService>().IssueApiTokenAsync(userId);
  }

  private static IServiceScope ScopeFor(IServiceProvider services, Guid userId)
  {
    var scope = services.CreateScope();
    var currentUser = Assert.IsType<ProfileCurrentUser>(scope.ServiceProvider.GetRequiredService<ICurrentUser>());
    currentUser.SetUser(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test")));
    return scope;
  }

  private async Task<CvDetails> CreateCvAsync(Guid userId, string name)
  {
    byte[] bytes = [0x25, 0x50, 0x44, 0x46, 1, 2, 3];
    using var scope = ScopeFor(factory.Services, userId);
    return await scope.ServiceProvider.GetRequiredService<CvService>().CreateAsync(
      new CvInput(name, SeedData.EnglishLanguageId, []),
      new CvUpload("cv.pdf", bytes.Length, () => new MemoryStream(bytes), null));
  }

  private async Task<TrackDetails> CreateTrackAsync(
    Guid userId,
    string name,
    Guid? primaryCvDocumentId,
    IReadOnlyList<Guid>? additionalRoleIds = null)
  {
    using var scope = ScopeFor(factory.Services, userId);
    return await scope.ServiceProvider.GetRequiredService<TrackService>().CreateAsync(new TrackInput(
      name,
      SeedData.UnityDeveloperRoleId,
      [],
      [],
      [],
      [],
      [],
      [],
      WorkFormat.Remote,
      SeedData.EnglishLanguageId,
      null,
      primaryCvDocumentId,
      TrackStatus.Active,
      additionalRoleIds ?? []));
  }

  public McpEndpointTests()
  {
    factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Files:RootDirectory", root));
  }
}
