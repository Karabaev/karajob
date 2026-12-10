using System.Security.Claims;
using System.Text.Json;
using Karajob.Application.Persistence;
using Karajob.Application.Tracks;
using Karajob.Application.Users;
using Karajob.Application.Vacancies;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Karajob.Tests.Web.Mcp;

public class McpTrackToolsTests : IDisposable
{
  private const string ReportTool = "get_track_report";
  private const string CheckInTool = "record_checkin";
  private const string DecisionTool = "record_decision";

  private readonly string root = Path.Combine(Path.GetTempPath(), "karajob-web-mcp-tracks-" + Guid.NewGuid().ToString("N"));
  private readonly WebApplicationFactory<Program> factory;

  [Theory]
  [InlineData(ReportTool)]
  [InlineData(CheckInTool)]
  [InlineData(DecisionTool)]
  public async Task ListTools_ValidToken_ContainsTrackTool(string name)
  {
    var (client, _) = await ConnectWithProfileAsync();
    await using var disposable = client;

    var tools = await client.ListToolsAsync();

    Assert.Contains(tools, t => t.Name == name);
  }

  [Fact]
  public async Task ListTools_GetTrackReport_IsReadOnly()
  {
    var (client, _) = await ConnectWithProfileAsync();
    await using var disposable = client;

    var tools = await client.ListToolsAsync();

    var tool = Assert.Single(tools, t => t.Name == ReportTool);
    Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);
  }

  [Theory]
  [InlineData(CheckInTool)]
  [InlineData(DecisionTool)]
  public async Task ListTools_WriteTool_DescriptionAsksForConfirmation(string name)
  {
    var (client, _) = await ConnectWithProfileAsync();
    await using var disposable = client;

    var tools = await client.ListToolsAsync();

    var tool = Assert.Single(tools, t => t.Name == name);
    Assert.Contains("confirm", tool.Description, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("themselves", tool.Description, StringComparison.OrdinalIgnoreCase);
    Assert.NotEqual(true, tool.ProtocolTool.Annotations?.ReadOnlyHint);
  }

  [Fact]
  public async Task GetTrackReport_SeededProfile_MatchesDashboardNumbers()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");
    await CreateMatchedVacancyAsync(userId, trackId);
    await SaveCheckInAsync(userId, trackId, 4, 3);
    var (review, activity) = await LoadDashboardAsync(userId, trackId);

    var content = StructuredOf(await client.CallToolAsync(ReportTool, new Dictionary<string, object?>()));

    Assert.Equal(1, content.GetProperty("activeCount").GetInt32());
    Assert.Equal(0, content.GetProperty("drafts").GetArrayLength());
    var actualActivity = content.GetProperty("activity");
    Assert.Equal(activity.Applications, actualActivity.GetProperty("applications").GetInt32());
    Assert.Equal(activity.WeeklyTarget, actualActivity.GetProperty("weeklyTarget").GetInt32());

    var track = Assert.Single(content.GetProperty("tracks").EnumerateArray());
    Assert.Equal(trackId, track.GetProperty("trackId").GetGuid());
    Assert.Equal("Unity RU", track.GetProperty("name").GetString());
    Assert.Equal("Active", track.GetProperty("status").GetString());
    Assert.True(track.GetProperty("checkedInThisWeek").GetBoolean());
    Assert.Equal(4, track.GetProperty("latestCheckIn").GetProperty("motivation").GetInt32());
    Assert.Equal(JsonValueKind.Null, track.GetProperty("latestDecision").ValueKind);

    var actual = track.GetProperty("review");
    Assert.Equal(review.Hint.ToString(), actual.GetProperty("hint").GetString());
    Assert.Equal(review.WellBeingThreshold, actual.GetProperty("wellBeingThreshold").GetInt32());
    Assert.Equal(35, actual.GetProperty("wellBeing").GetProperty("latestTenths").GetInt32());
    var market = actual.GetProperty("metrics").GetProperty("market");
    Assert.Equal(1, market.GetProperty("vacanciesThisWeek").GetInt32());
    Assert.Equal(review.Metrics.Market.ThresholdPerWeek, market.GetProperty("thresholdPerWeek").GetInt32());
    var conversion = actual.GetProperty("metrics").GetProperty("conversion");
    Assert.Equal(review.Metrics.Conversion.Positive, conversion.GetProperty("positive").GetInt32());
    Assert.Equal(review.Metrics.Conversion.Matured, conversion.GetProperty("matured").GetInt32());
    Assert.True(conversion.GetProperty("isInsufficientData").GetBoolean());
  }

  [Fact]
  public async Task GetTrackReport_TrackId_ReturnsOnlyThatTrackAndListsDrafts()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");
    await CreateTrackAsync(userId, "Another");
    var draftId = await CreateTrackAsync(userId, "Backend", TrackStatus.Draft);

    var content = StructuredOf(await client.CallToolAsync(ReportTool, new Dictionary<string, object?> { ["trackId"] = trackId }));

    var track = Assert.Single(content.GetProperty("tracks").EnumerateArray());
    Assert.Equal(trackId, track.GetProperty("trackId").GetGuid());
    Assert.Equal(2, content.GetProperty("activeCount").GetInt32());
    var draft = Assert.Single(content.GetProperty("drafts").EnumerateArray());
    Assert.Equal(draftId, draft.GetProperty("id").GetGuid());
    Assert.Equal("Backend", draft.GetProperty("name").GetString());
  }

  [Fact]
  public async Task GetTrackReport_AnotherProfile_SeesNothingOfTheOwner()
  {
    var (owner, ownerId) = await ConnectWithProfileAsync();
    await using var disposableOwner = owner;
    await CreateTrackAsync(ownerId, "Unity RU");
    await CreateTrackAsync(ownerId, "Backend", TrackStatus.Draft);
    var (stranger, _) = await ConnectWithProfileAsync("Stranger");
    await using var disposableStranger = stranger;

    var content = StructuredOf(await stranger.CallToolAsync(ReportTool, new Dictionary<string, object?>()));

    Assert.Equal(0, content.GetProperty("tracks").GetArrayLength());
    Assert.Equal(0, content.GetProperty("drafts").GetArrayLength());
    Assert.Equal(0, content.GetProperty("activeCount").GetInt32());
  }

  [Fact]
  public async Task GetTrackReport_UnknownTrackId_ReturnsNotFoundError()
  {
    var (client, _) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = Guid.NewGuid();

    var result = await client.CallToolAsync(ReportTool, new Dictionary<string, object?> { ["trackId"] = trackId });

    AssertError(result, $"Track {trackId} was not found.");
  }

  [Fact]
  public async Task GetTrackReport_AnotherProfilesTrack_ReturnsNotFoundError()
  {
    var (owner, ownerId) = await ConnectWithProfileAsync();
    await using var disposableOwner = owner;
    var trackId = await CreateTrackAsync(ownerId, "Unity RU");
    var (stranger, _) = await ConnectWithProfileAsync("Stranger");
    await using var disposableStranger = stranger;

    var result = await stranger.CallToolAsync(ReportTool, new Dictionary<string, object?> { ["trackId"] = trackId });

    AssertError(result, $"Track {trackId} was not found.");
  }

  [Fact]
  public async Task RecordCheckIn_NewWeek_ReturnsResultAndStoresItForTheTokensProfile()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");

    var content = StructuredOf(await client.CallToolAsync(CheckInTool, CheckInArgs(trackId, 4, 2, "ok", "2020-01-08")));

    Assert.False(content.GetProperty("updatedExisting").GetBoolean());
    var checkIn = content.GetProperty("checkIn");
    Assert.Equal("2020-01-06", checkIn.GetProperty("week").GetString());
    Assert.Equal(4, checkIn.GetProperty("motivation").GetInt32());
    Assert.Equal(2, checkIn.GetProperty("confidence").GetInt32());
    Assert.Equal("ok", checkIn.GetProperty("note").GetString());
    var stored = Assert.Single(await LoadCheckInsAsync(userId, trackId));
    Assert.Equal(userId, stored.UserId);
    Assert.Equal(new DateOnly(2020, 1, 6), stored.Week);
  }

  [Fact]
  public async Task RecordCheckIn_WithoutDayAndNote_UsesCurrentWeek()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");
    var before = MondayOfToday();

    var content = StructuredOf(await client.CallToolAsync(CheckInTool, new Dictionary<string, object?>
    {
      ["trackId"] = trackId,
      ["motivation"] = 3,
      ["confidence"] = 3,
    }));

    var stored = Assert.Single(await LoadCheckInsAsync(userId, trackId));
    Assert.InRange(stored.Week, before, MondayOfToday());
    Assert.Null(stored.Note);
    Assert.Equal(JsonValueKind.Null, content.GetProperty("checkIn").GetProperty("note").ValueKind);
  }

  [Fact]
  public async Task RecordCheckIn_SameWeekAgainWithoutNote_UpdatesAndKeepsNote()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");
    StructuredOf(await client.CallToolAsync(CheckInTool, CheckInArgs(trackId, 2, 2, "keep me", "2020-01-06")));

    var content = StructuredOf(await client.CallToolAsync(CheckInTool, CheckInArgs(trackId, 5, 5, null, "2020-01-10")));

    Assert.True(content.GetProperty("updatedExisting").GetBoolean());
    var stored = Assert.Single(await LoadCheckInsAsync(userId, trackId));
    Assert.Equal(5, stored.Motivation);
    Assert.Equal("keep me", stored.Note);
  }

  [Theory]
  [InlineData(0, 3, "2020-01-06", "Motivation must be between 1 and 5")]
  [InlineData(3, 6, "2020-01-06", "Confidence must be between 1 and 5")]
  [InlineData(3, 3, "2999-01-07", "A check-in cannot be for a future week")]
  public async Task RecordCheckIn_InvalidInput_ReturnsValidationMessageAndStoresNothing(
    int motivation,
    int confidence,
    string day,
    string message)
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");

    var result = await client.CallToolAsync(CheckInTool, CheckInArgs(trackId, motivation, confidence, null, day));

    AssertError(result, message);
    Assert.Empty(await LoadCheckInsAsync(userId, trackId));
  }

  [Fact]
  public async Task RecordCheckIn_DraftTrack_ReturnsValidationMessage()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU", TrackStatus.Draft);

    var result = await client.CallToolAsync(CheckInTool, CheckInArgs(trackId, 3, 3));

    AssertError(result, "This is only possible for an Active or Expanded track");
    Assert.Empty(await LoadCheckInsAsync(userId, trackId));
  }

  [Fact]
  public async Task RecordCheckIn_UnknownTrack_ReturnsNotFoundError()
  {
    var (client, _) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = Guid.NewGuid();

    var result = await client.CallToolAsync(CheckInTool, CheckInArgs(trackId, 3, 3));

    AssertError(result, $"Track {trackId} was not found.");
  }

  [Fact]
  public async Task RecordCheckIn_AnotherProfilesTrack_ReturnsNotFoundErrorAndStoresNothing()
  {
    var (owner, ownerId) = await ConnectWithProfileAsync();
    await using var disposableOwner = owner;
    var trackId = await CreateTrackAsync(ownerId, "Unity RU");
    var (stranger, _) = await ConnectWithProfileAsync("Stranger");
    await using var disposableStranger = stranger;

    var result = await stranger.CallToolAsync(CheckInTool, CheckInArgs(trackId, 3, 3));

    AssertError(result, $"Track {trackId} was not found.");
    Assert.Empty(await LoadCheckInsAsync(ownerId, trackId));
  }

  [Fact]
  public async Task RecordDecision_Continue_ReturnsResultAndStoresItForTheTokensProfile()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");

    var content = StructuredOf(await client.CallToolAsync(DecisionTool, DecisionArgs(trackId, "Continue")));

    Assert.Equal("Continue", content.GetProperty("decision").GetProperty("kind").GetString());
    Assert.Equal("Active", content.GetProperty("status").GetString());
    Assert.Equal(1, content.GetProperty("activeCount").GetInt32());
    var stored = Assert.Single(await LoadDecisionsAsync(userId, trackId));
    Assert.Equal(userId, stored.UserId);
    Assert.Equal(TrackDecisionKind.Continue, stored.Kind);
    Assert.Equal(content.GetProperty("decision").GetProperty("id").GetGuid(), stored.Id);
  }

  [Fact]
  public async Task RecordDecision_ExpandWithChanges_ExpandsTrack()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");

    var content = StructuredOf(await client.CallToolAsync(
      DecisionTool,
      DecisionArgs(trackId, "Expand", new Dictionary<string, object?> { ["changes"] = "Added EU remote" })));

    Assert.Equal("Expanded", content.GetProperty("status").GetString());
    Assert.Equal("Added EU remote", content.GetProperty("decision").GetProperty("changes").GetString());
    Assert.Equal("Added EU remote", Assert.Single(await LoadDecisionsAsync(userId, trackId)).Changes);
  }

  [Fact]
  public async Task RecordDecision_DisableWithDraft_DisablesTrackAndActivatesDraft()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");
    var draftId = await CreateTrackAsync(userId, "Backend", TrackStatus.Draft);

    var content = StructuredOf(await client.CallToolAsync(DecisionTool, DecisionArgs(trackId, "Disable", new Dictionary<string, object?>
    {
      ["reason"] = "No market",
      ["activateDraftId"] = draftId,
    })));

    Assert.Equal("Disabled", content.GetProperty("status").GetString());
    Assert.Equal("No market", content.GetProperty("decision").GetProperty("reason").GetString());
    Assert.Equal(TrackStatus.Disabled, await LoadStatusAsync(userId, trackId));
    Assert.Equal(TrackStatus.Active, await LoadStatusAsync(userId, draftId));
  }

  [Theory]
  [InlineData("Expand", "Describe what was changed")]
  [InlineData("Disable", "A reason is required to disable a track")]
  public async Task RecordDecision_MissingRequiredText_ReturnsValidationMessageAndStoresNothing(string kind, string message)
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");

    var result = await client.CallToolAsync(DecisionTool, DecisionArgs(trackId, kind));

    AssertError(result, message);
    Assert.Empty(await LoadDecisionsAsync(userId, trackId));
    Assert.Equal(TrackStatus.Active, await LoadStatusAsync(userId, trackId));
  }

  [Fact]
  public async Task RecordDecision_UnknownTrack_ReturnsNotFoundError()
  {
    var (client, _) = await ConnectWithProfileAsync();
    await using var disposable = client;
    var trackId = Guid.NewGuid();

    var result = await client.CallToolAsync(DecisionTool, DecisionArgs(trackId, "Continue"));

    AssertError(result, $"Track {trackId} was not found.");
  }

  [Fact]
  public async Task RecordDecision_AnotherProfilesTrack_ReturnsNotFoundErrorAndChangesNothing()
  {
    var (owner, ownerId) = await ConnectWithProfileAsync();
    await using var disposableOwner = owner;
    var trackId = await CreateTrackAsync(ownerId, "Unity RU");
    var (stranger, _) = await ConnectWithProfileAsync("Stranger");
    await using var disposableStranger = stranger;

    var result = await stranger.CallToolAsync(
      DecisionTool,
      DecisionArgs(trackId, "Disable", new Dictionary<string, object?> { ["reason"] = "hijack" }));

    AssertError(result, $"Track {trackId} was not found.");
    Assert.Empty(await LoadDecisionsAsync(ownerId, trackId));
    Assert.Equal(TrackStatus.Active, await LoadStatusAsync(ownerId, trackId));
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

  private static void AssertError(CallToolResult result, string message)
  {
    Assert.True(result.IsError);
    Assert.Contains(message, string.Join(" ", result.Content.OfType<TextContentBlock>().Select(b => b.Text)));
  }

  private static Dictionary<string, object?> CheckInArgs(
    Guid trackId,
    int motivation,
    int confidence,
    string? note = null,
    string? day = null)
  {
    var args = new Dictionary<string, object?>
    {
      ["trackId"] = trackId,
      ["motivation"] = motivation,
      ["confidence"] = confidence,
    };
    if (note is not null)
    {
      args["note"] = note;
    }

    if (day is not null)
    {
      args["day"] = day;
    }

    return args;
  }

  private static Dictionary<string, object?> DecisionArgs(Guid trackId, string kind, Dictionary<string, object?>? extra = null)
  {
    var args = new Dictionary<string, object?>
    {
      ["trackId"] = trackId,
      ["kind"] = kind,
    };
    foreach (var (key, value) in extra ?? [])
    {
      args[key] = value;
    }

    return args;
  }

  // New profiles are in UTC, so the server's "today" is the UTC date.
  private static DateOnly MondayOfToday()
  {
    var today = DateOnly.FromDateTime(DateTime.UtcNow);
    return today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
  }

  private IServiceScope ScopeFor(Guid userId)
  {
    var scope = factory.Services.CreateScope();
    var currentUser = Assert.IsType<ProfileCurrentUser>(scope.ServiceProvider.GetRequiredService<ICurrentUser>());
    currentUser.SetUser(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test")));
    return scope;
  }

  private async Task<Guid> CreateTrackAsync(Guid userId, string name, TrackStatus status = TrackStatus.Active)
  {
    using var scope = ScopeFor(userId);
    var track = await scope.ServiceProvider.GetRequiredService<TrackService>().CreateAsync(new TrackInput(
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
      null,
      status,
      []));
    return track.Id;
  }

  private async Task CreateMatchedVacancyAsync(Guid userId, Guid trackId)
  {
    using var scope = ScopeFor(userId);
    await scope.ServiceProvider.GetRequiredService<VacancyService>().CreateAsync(new VacancyInput(
      "https://example.com/jobs/mcp-track-1", "Matched vacancy", null, null, null, null, [], [], null, null, null, null, null, [trackId], null, null));
  }

  private async Task SaveCheckInAsync(Guid userId, Guid trackId, int motivation, int confidence)
  {
    using var scope = ScopeFor(userId);
    await scope.ServiceProvider.GetRequiredService<TrackDecisionService>()
      .SaveCheckInAsync(trackId, new CheckInInput(DateOnly.FromDateTime(DateTime.UtcNow), motivation, confidence, null));
  }

  private async Task<(TrackReview Review, Karajob.Application.Metrics.ProfileActivity Activity)> LoadDashboardAsync(Guid userId, Guid trackId)
  {
    using var scope = ScopeFor(userId);
    var review = await scope.ServiceProvider.GetRequiredService<TrackDecisionService>().GetReviewAsync(trackId);
    var activity = await scope.ServiceProvider.GetRequiredService<Karajob.Application.Metrics.TrackMetricsService>().GetActivityAsync();
    return (review, activity);
  }

  private async Task<List<TrackCheckIn>> LoadCheckInsAsync(Guid userId, Guid trackId)
  {
    using var scope = ScopeFor(userId);
    await using var db = await scope.ServiceProvider.GetRequiredService<IKarajobDbContextFactory>().CreateDbContextAsync();
    return await db.TrackCheckIns.AsNoTracking().Where(c => c.TrackId == trackId).ToListAsync();
  }

  private async Task<List<TrackDecision>> LoadDecisionsAsync(Guid userId, Guid trackId)
  {
    using var scope = ScopeFor(userId);
    await using var db = await scope.ServiceProvider.GetRequiredService<IKarajobDbContextFactory>().CreateDbContextAsync();
    return await db.TrackDecisions.AsNoTracking().Where(d => d.TrackId == trackId).ToListAsync();
  }

  private async Task<TrackStatus> LoadStatusAsync(Guid userId, Guid trackId)
  {
    using var scope = ScopeFor(userId);
    await using var db = await scope.ServiceProvider.GetRequiredService<IKarajobDbContextFactory>().CreateDbContextAsync();
    return await db.Tracks.AsNoTracking().Where(t => t.Id == trackId).Select(t => t.Status).SingleAsync();
  }

  private async Task<(McpClient Client, Guid UserId)> ConnectWithProfileAsync(string profileName = "Tracks")
  {
    string token;
    Guid userId;
    using (var scope = factory.Services.CreateScope())
    {
      var users = scope.ServiceProvider.GetRequiredService<UserService>();
      var profile = await users.CreateAsync(new UserInput(profileName, "#26a69a"));
      userId = profile.Id;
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
    return (await McpClient.CreateAsync(transport), userId);
  }

  public McpTrackToolsTests()
  {
    factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Files:RootDirectory", root));
  }
}
