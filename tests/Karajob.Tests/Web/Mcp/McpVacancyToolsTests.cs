using System.Security.Claims;
using System.Text.Json;
using Karajob.Application.Cvs;
using Karajob.Application.Tracks;
using Karajob.Application.Users;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Tracks;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Web.Users;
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
  private const string SaveDraftTool = "save_cover_letter_draft";
  private const string SetMatchTool = "set_match";
  private const string MoveTool = "move_vacancy";
  private const string AddEventTool = "add_event";
  private const string UpdateTool = "update_vacancy";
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
    Assert.Contains("from 1 to 200", TextOf(result));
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

  [Fact]
  public async Task ListTools_ValidToken_ContainsVacancyWriteTools()
  {
    await using var client = await ConnectAsync();

    var tools = await client.ListToolsAsync();

    Assert.Contains(tools, t => t.Name == SetMatchTool);
    Assert.Contains(tools, t => t.Name == MoveTool);
    Assert.Contains(tools, t => t.Name == AddEventTool);
  }

  [Fact]
  public async Task SetMatch_NewMatch_ReturnsCreatedResultAndGetVacancyShowsIt()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await IngestAsync(client);
    var trackId = await CreateTrackAsync(userId, "Unity RU");

    var result = StructuredOf(await client.CallToolAsync(SetMatchTool, SetMatchArgs(id, trackId, 85, "Great fit")));

    Assert.True(result.GetProperty("created").GetBoolean());
    Assert.Equal(85, result.GetProperty("score").GetInt32());
    Assert.Equal("Ai", result.GetProperty("matchedBy").GetString());
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    var match = Assert.Single(card.GetProperty("matches").EnumerateArray());
    Assert.Equal(trackId, match.GetProperty("trackId").GetGuid());
    Assert.Equal("Unity RU", match.GetProperty("trackName").GetString());
    Assert.Equal(85, match.GetProperty("score").GetInt32());
    Assert.Equal("Great fit", match.GetProperty("rationale").GetString());
    Assert.Equal("Ai", match.GetProperty("matchedBy").GetString());
  }

  [Fact]
  public async Task SetMatch_CalledTwice_UpdatesMatchAndReportsNotCreated()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await IngestAsync(client);
    var trackId = await CreateTrackAsync(userId, "Unity RU");
    await client.CallToolAsync(SetMatchTool, SetMatchArgs(id, trackId, 40, "First"));

    var second = StructuredOf(await client.CallToolAsync(SetMatchTool, SetMatchArgs(id, trackId, 90, "Second")));

    Assert.False(second.GetProperty("created").GetBoolean());
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    var match = Assert.Single(card.GetProperty("matches").EnumerateArray());
    Assert.Equal(90, match.GetProperty("score").GetInt32());
    Assert.Equal("Second", match.GetProperty("rationale").GetString());
  }

  [Fact]
  public async Task SetMatch_ScoreOutOfRange_ReturnsError()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await IngestAsync(client);
    var trackId = await CreateTrackAsync(userId, "Unity RU");

    var result = await client.CallToolAsync(SetMatchTool, SetMatchArgs(id, trackId, 101, "Too high"));

    Assert.True(result.IsError);
    Assert.Contains("between 0 and 100", TextOf(result));
  }

  [Fact]
  public async Task SetMatch_UnknownVacancy_ReturnsError()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var trackId = await CreateTrackAsync(userId, "Unity RU");

    var result = await client.CallToolAsync(SetMatchTool, SetMatchArgs(Guid.NewGuid(), trackId, 50, "Why"));

    Assert.True(result.IsError);
    Assert.Contains("was not found", TextOf(result));
  }

  [Fact]
  public async Task MoveVacancy_InboxToTargetedWithTrackIds_MovesAndTimelineHasStageChanged()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await IngestAsync(client);
    var trackId = await CreateTrackAsync(userId, "Unity RU");

    var result = StructuredOf(await client.CallToolAsync(MoveTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["stage"] = "Targeted",
      ["trackIds"] = new[] { trackId },
    }));

    Assert.Equal("Inbox", result.GetProperty("from").GetString());
    Assert.Equal("Targeted", result.GetProperty("to").GetString());
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.Equal("Targeted", card.GetProperty("stage").GetString());
    Assert.Contains(card.GetProperty("timeline").EnumerateArray(), e =>
      e.GetProperty("type").GetString() == "StageChanged"
      && e.GetProperty("fromStage").GetString() == "Inbox"
      && e.GetProperty("toStage").GetString() == "Targeted");
  }

  [Fact]
  public async Task MoveVacancy_ToApplied_ReturnsError()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await IngestAsync(client);
    var trackId = await CreateTrackAsync(userId, "Unity RU");
    await client.CallToolAsync(MoveTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["stage"] = "Targeted",
      ["trackIds"] = new[] { trackId },
    });

    var result = await client.CallToolAsync(MoveTool, new Dictionary<string, object?> { ["vacancyId"] = id, ["stage"] = "Applied" });

    Assert.True(result.IsError);
    Assert.Contains("I applied", TextOf(result));
  }

  [Fact]
  public async Task MoveVacancy_InvalidTransition_ReturnsErrorAndKeepsStage()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var result = await client.CallToolAsync(MoveTool, new Dictionary<string, object?> { ["vacancyId"] = id, ["stage"] = "Interviewing" });

    Assert.True(result.IsError);
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.Equal("Inbox", card.GetProperty("stage").GetString());
  }

  [Fact]
  public async Task MoveVacancy_ClosedWithoutOutcome_ReturnsErrorAndKeepsStage()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);

    var result = await client.CallToolAsync(MoveTool, new Dictionary<string, object?> { ["vacancyId"] = id, ["stage"] = "Closed" });

    Assert.True(result.IsError);
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.Equal("Applied", card.GetProperty("stage").GetString());
  }

  [Fact]
  public async Task MoveVacancy_ClosedWithOutcome_ClosesVacancy()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);

    var result = StructuredOf(await client.CallToolAsync(MoveTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["stage"] = "Closed",
      ["outcome"] = "Rejected",
    }));

    Assert.Equal("Applied", result.GetProperty("from").GetString());
    Assert.Equal("Closed", result.GetProperty("to").GetString());
  }

  [Fact]
  public async Task MoveVacancy_DismissedWithoutReason_ReturnsError()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var result = await client.CallToolAsync(MoveTool, new Dictionary<string, object?> { ["vacancyId"] = id, ["stage"] = "Dismissed" });

    Assert.True(result.IsError);
  }

  [Fact]
  public async Task MoveVacancy_DismissedWithReason_DismissesVacancy()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var result = StructuredOf(await client.CallToolAsync(MoveTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["stage"] = "Dismissed",
      ["dismissReason"] = "WrongRole",
      ["comment"] = "Not for me",
    }));

    Assert.Equal("Dismissed", result.GetProperty("to").GetString());
  }

  [Fact]
  public async Task MoveVacancy_UnknownVacancy_ReturnsError()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(MoveTool, new Dictionary<string, object?> { ["vacancyId"] = Guid.NewGuid(), ["stage"] = "Targeted" });

    Assert.True(result.IsError);
  }

  [Fact]
  public async Task AddEvent_Note_AppearsInGetVacancyTimeline()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var item = StructuredOf(await client.CallToolAsync(AddEventTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["type"] = "Note",
      ["note"] = "Recruiter replied",
    }));

    Assert.Equal("Note", item.GetProperty("type").GetString());
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.Contains(card.GetProperty("timeline").EnumerateArray(), e =>
      e.GetProperty("type").GetString() == "Note" && e.GetProperty("note").GetString() == "Recruiter replied");
  }

  [Fact]
  public async Task AddEvent_WithoutOccurredAt_DefaultsToNowUtc()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);
    var before = DateTime.UtcNow.AddMinutes(-1);

    var item = StructuredOf(await client.CallToolAsync(AddEventTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["type"] = "Note",
      ["note"] = "now",
    }));

    var occurredAt = item.GetProperty("occurredAt").GetDateTime().ToUniversalTime();
    Assert.InRange(occurredAt, before, DateTime.UtcNow.AddMinutes(1));
  }

  [Fact]
  public async Task AddEvent_NoteWithExplicitOccurredAt_UsesGivenTime()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);
    var at = DateTime.UtcNow.AddMinutes(-5);

    var item = StructuredOf(await client.CallToolAsync(AddEventTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["type"] = "Note",
      ["occurredAt"] = at.ToString("O"),
      ["note"] = "explicit",
    }));

    Assert.Equal(at, item.GetProperty("occurredAt").GetDateTime().ToUniversalTime());
  }

  [Fact]
  public async Task AddEvent_NoteWithOccurredAtWithoutOffset_TreatsItAsUtc()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);
    var at = DateTime.UtcNow.AddSeconds(-30);

    var item = StructuredOf(await client.CallToolAsync(AddEventTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["type"] = "Note",
      ["occurredAt"] = at.ToString("yyyy-MM-ddTHH:mm:ss"),
    }));

    Assert.Equal(at.ToString("yyyy-MM-ddTHH:mm:ss"), item.GetProperty("occurredAt").GetDateTime().ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss"));
  }

  [Fact]
  public async Task AddEvent_Rejected_ReturnsError()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var result = await client.CallToolAsync(AddEventTool, new Dictionary<string, object?> { ["vacancyId"] = id, ["type"] = "Rejected" });

    Assert.True(result.IsError);
  }

  [Fact]
  public async Task AddEvent_ScreeningWithoutApplication_ReturnsError()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var result = await client.CallToolAsync(AddEventTool, new Dictionary<string, object?> { ["vacancyId"] = id, ["type"] = "Screening" });

    Assert.True(result.IsError);
  }

  [Fact]
  public async Task AddEvent_UnknownVacancy_ReturnsError()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(AddEventTool, new Dictionary<string, object?> { ["vacancyId"] = Guid.NewGuid(), ["type"] = "Note" });

    Assert.True(result.IsError);
  }

  [Fact]
  public async Task WriteTools_AnotherProfilesVacancy_ReturnError()
  {
    await using var owner = await ConnectAsync();
    var id = await IngestAsync(owner);
    await using var stranger = await ConnectAsync("Stranger");

    var move = await stranger.CallToolAsync(MoveTool, new Dictionary<string, object?> { ["vacancyId"] = id, ["stage"] = "Dismissed", ["dismissReason"] = "Other" });
    var note = await stranger.CallToolAsync(AddEventTool, new Dictionary<string, object?> { ["vacancyId"] = id, ["type"] = "Note" });

    Assert.True(move.IsError);
    Assert.True(note.IsError);
  }

  [Fact]
  public async Task ListTools_ValidToken_ContainsSaveCoverLetterDraftTool()
  {
    await using var client = await ConnectAsync();

    var tools = await client.ListToolsAsync();

    Assert.Contains(tools, t => t.Name == SaveDraftTool);
  }

  [Fact]
  public async Task SaveCoverLetterDraft_NewText_ReturnsSavedWithoutReplacing()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var result = StructuredOf(await client.CallToolAsync(SaveDraftTool, new Dictionary<string, object?>
    {
      ["id"] = id,
      ["text"] = "Dear team",
    }));

    Assert.Equal(id, result.GetProperty("vacancyId").GetGuid());
    Assert.True(result.GetProperty("saved").GetBoolean());
    Assert.False(result.GetProperty("replacedExisting").GetBoolean());
  }

  [Fact]
  public async Task SaveCoverLetterDraft_ExistingDraft_ReportsReplacedAndGetVacancyReturnsNewDraft()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);
    await client.CallToolAsync(SaveDraftTool, new Dictionary<string, object?> { ["id"] = id, ["text"] = "first" });

    var result = StructuredOf(await client.CallToolAsync(SaveDraftTool, new Dictionary<string, object?>
    {
      ["id"] = id,
      ["text"] = "second",
    }));

    Assert.True(result.GetProperty("saved").GetBoolean());
    Assert.True(result.GetProperty("replacedExisting").GetBoolean());
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.Equal("second", card.GetProperty("coverLetterDraft").GetString());
  }

  [Fact]
  public async Task SaveCoverLetterDraft_BlankText_ClearsDraftAndReportsNotSaved()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);
    await client.CallToolAsync(SaveDraftTool, new Dictionary<string, object?> { ["id"] = id, ["text"] = "first" });

    var result = StructuredOf(await client.CallToolAsync(SaveDraftTool, new Dictionary<string, object?>
    {
      ["id"] = id,
      ["text"] = "   ",
    }));

    Assert.False(result.GetProperty("saved").GetBoolean());
    Assert.True(result.GetProperty("replacedExisting").GetBoolean());
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.Equal(JsonValueKind.Null, card.GetProperty("coverLetterDraft").ValueKind);
  }

  [Fact]
  public async Task SaveCoverLetterDraft_UnknownId_ReturnsError()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(SaveDraftTool, new Dictionary<string, object?>
    {
      ["id"] = Guid.NewGuid(),
      ["text"] = "Dear team",
    });

    Assert.True(result.IsError);
    Assert.Contains("not found", TextOf(result), StringComparison.OrdinalIgnoreCase);
  }

  [Fact]
  public async Task SaveCoverLetterDraft_AnotherProfilesVacancy_ReturnsErrorAndKeepsDraftEmpty()
  {
    await using var owner = await ConnectAsync();
    var id = await IngestAsync(owner);
    await using var stranger = await ConnectAsync("Stranger");

    var result = await stranger.CallToolAsync(SaveDraftTool, new Dictionary<string, object?>
    {
      ["id"] = id,
      ["text"] = "hijack",
    });

    Assert.True(result.IsError);
    var card = StructuredOf(await owner.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.Equal(JsonValueKind.Null, card.GetProperty("coverLetterDraft").ValueKind);
  }

  [Fact]
  public async Task ListTools_ValidToken_ContainsUpdateVacancyToolMarkedDestructiveAndIdempotent()
  {
    await using var client = await ConnectAsync();

    var tools = await client.ListToolsAsync();

    var tool = Assert.Single(tools, t => t.Name == UpdateTool);
    Assert.True(tool.ProtocolTool.Annotations?.DestructiveHint);
    Assert.True(tool.ProtocolTool.Annotations?.IdempotentHint);
  }

  [Fact]
  public async Task UpdateVacancy_NewTitle_ReturnsChangeAndGetVacancyShowsIt()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var result = StructuredOf(await client.CallToolAsync(UpdateTool, new Dictionary<string, object?>
    {
      ["id"] = id,
      ["title"] = "Senior Unity Developer",
    }));

    Assert.Equal(id, result.GetProperty("vacancyId").GetGuid());
    var change = Assert.Single(result.GetProperty("changes").EnumerateArray());
    Assert.Equal("Title", change.GetProperty("field").GetString());
    Assert.Equal("Unity Developer at Acme", change.GetProperty("oldValue").GetString());
    Assert.Equal("Senior Unity Developer", change.GetProperty("newValue").GetString());
    Assert.Empty(result.GetProperty("warnings").EnumerateArray());
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.Equal("Senior Unity Developer", card.GetProperty("title").GetString());
  }

  [Fact]
  public async Task UpdateVacancy_ListsAndClearFields_AreBoundFromArguments()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var result = StructuredOf(await client.CallToolAsync(UpdateTool, new Dictionary<string, object?>
    {
      ["id"] = id,
      ["platforms"] = new[] { "PC" },
      ["engines"] = new[] { "Godot" },
      ["clearFields"] = new[] { "Title" },
    }));

    var fields = result.GetProperty("changes").EnumerateArray().Select(c => c.GetProperty("field").GetString()).Order();
    Assert.Equal(["Engines", "Platforms", "Title"], fields);
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.Equal(JsonValueKind.Null, card.GetProperty("title").ValueKind);
  }

  [Fact]
  public async Task UpdateVacancy_UnknownRole_ReturnsWarningWithValue()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);

    var result = StructuredOf(await client.CallToolAsync(UpdateTool, new Dictionary<string, object?>
    {
      ["id"] = id,
      ["role"] = "Wizard Supreme",
    }));

    Assert.Empty(result.GetProperty("changes").EnumerateArray());
    Assert.Contains(result.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("Wizard Supreme"));
  }

  [Fact]
  public async Task UpdateVacancy_UnknownId_ReturnsNotFoundError()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(UpdateTool, new Dictionary<string, object?>
    {
      ["id"] = Guid.NewGuid(),
      ["title"] = "T",
    });

    Assert.True(result.IsError);
    Assert.Contains("was not found", TextOf(result));
  }

  [Fact]
  public async Task UpdateVacancy_AnotherProfilesVacancy_ReturnsNotFoundErrorAndKeepsCard()
  {
    await using var owner = await ConnectAsync();
    var id = await IngestAsync(owner);
    await using var stranger = await ConnectAsync("Stranger");

    var result = await stranger.CallToolAsync(UpdateTool, new Dictionary<string, object?>
    {
      ["id"] = id,
      ["title"] = "hijack",
    });

    Assert.True(result.IsError);
    Assert.Contains("was not found", TextOf(result));
    var card = StructuredOf(await owner.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.Equal("Unity Developer at Acme", card.GetProperty("title").GetString());
  }

  [Fact]
  public async Task UpdateVacancy_InvalidUrl_ReturnsValidationMessage()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);
    var expected = TextOf(await client.CallToolAsync(IngestTool, new Dictionary<string, object?> { ["url"] = "not a url" }));

    var result = await client.CallToolAsync(UpdateTool, new Dictionary<string, object?>
    {
      ["id"] = id,
      ["url"] = "not a url",
    });

    Assert.True(result.IsError);
    // The SDK names the invoked tool in the error text; the rest must match.
    Assert.Equal(expected.Replace(IngestTool, UpdateTool), TextOf(result));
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

  private static Dictionary<string, object?> SetMatchArgs(Guid vacancyId, Guid trackId, int score, string rationale)
  {
    return new Dictionary<string, object?>
    {
      ["vacancyId"] = vacancyId,
      ["trackId"] = trackId,
      ["score"] = score,
      ["rationale"] = rationale,
    };
  }

  private IServiceScope ScopeFor(Guid userId)
  {
    var scope = factory.Services.CreateScope();
    var currentUser = Assert.IsType<ProfileCurrentUser>(scope.ServiceProvider.GetRequiredService<ICurrentUser>());
    currentUser.SetUser(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test")));
    return scope;
  }

  private async Task<Guid> CreateTrackAsync(Guid userId, string name, Guid? primaryCvDocumentId = null)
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
      primaryCvDocumentId,
      TrackStatus.Active,
      []));
    return track.Id;
  }

  private async Task<Guid> SeedAppliedVacancyAsync(Guid userId)
  {
    using var scope = ScopeFor(userId);
    var vacancies = scope.ServiceProvider.GetRequiredService<VacancyService>();
    var cvs = scope.ServiceProvider.GetRequiredService<CvService>();
    var content = new byte[] { 0x25, 0x50, 0x44, 0x46, 1, 2, 3 };
    var cv = await cvs.CreateAsync(
      new CvInput("Main CV", SeedData.EnglishLanguageId, []),
      new CvUpload("cv.pdf", content.Length, () => new MemoryStream(content), null));
    var trackId = await CreateTrackAsync(userId, "Unity RU", cv.Id);
    var vacancy = await vacancies.CreateAsync(new VacancyInput(
      Url, "Applied vacancy", null, null, null, null, [], [], null, null, null, null, null, [trackId], null, null));
    await vacancies.MoveToBoardAsync(vacancy.Id, [trackId]);
    await vacancies.ApplyAsync(
      vacancy.Id,
      VacancyStage.Targeted,
      new ApplyInput(trackId, cv.Versions[0].Id, ApplicationChannel.Website, DateTime.UtcNow, null));
    return vacancy.Id;
  }

  private async Task<McpClient> ConnectAsync(string profileName = "Vacancies")
  {
    var (client, _) = await ConnectWithProfileAsync(profileName);
    return client;
  }

  private async Task<(McpClient Client, Guid UserId)> ConnectWithProfileAsync(string profileName = "Vacancies")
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

  public McpVacancyToolsTests()
  {
    factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseSetting("Files:RootDirectory", root));
  }

  [Fact]
  public async Task AddEvent_MeetingWithAllFields_ReturnsMeetingInTimelineItem()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);
    var start = DateTime.UtcNow.AddDays(2);
    var end = start.AddMinutes(45);

    var item = StructuredOf(await client.CallToolAsync(AddEventTool, MeetingArgs(id, start, end, new Dictionary<string, object?>
    {
      ["timeZone"] = "Europe/Belgrade",
      ["callUrl"] = "https://meet.example.com/abc",
      ["calendarEventId"] = "cal-1",
      ["calendarEventUrl"] = "https://calendar.example.com/e/1",
    })));

    Assert.Equal("Screening", item.GetProperty("type").GetString());
    var meeting = item.GetProperty("meeting");
    Assert.Equal(end, meeting.GetProperty("endUtc").GetDateTime().ToUniversalTime(), TimeSpan.FromSeconds(1));
    Assert.Equal("Europe/Belgrade", meeting.GetProperty("timeZoneId").GetString());
    Assert.Equal("https://meet.example.com/abc", meeting.GetProperty("callUrl").GetString());
    Assert.Equal("cal-1", meeting.GetProperty("calendarEventId").GetString());
    Assert.Equal("https://calendar.example.com/e/1", meeting.GetProperty("calendarEventUrl").GetString());
  }

  [Fact]
  public async Task AddEvent_MeetingWithAllFields_AppearsInGetVacancyTimeline()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);
    var start = DateTime.UtcNow.AddDays(2);
    var end = start.AddMinutes(45);
    await client.CallToolAsync(AddEventTool, MeetingArgs(id, start, end, new Dictionary<string, object?>
    {
      ["timeZone"] = "Europe/Belgrade",
      ["callUrl"] = "https://meet.example.com/abc",
    }));

    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));

    var entry = Assert.Single(card.GetProperty("timeline").EnumerateArray(), e => e.GetProperty("type").GetString() == "Screening");
    var meeting = entry.GetProperty("meeting");
    Assert.Equal(end, meeting.GetProperty("endUtc").GetDateTime().ToUniversalTime(), TimeSpan.FromSeconds(1));
    Assert.Equal("Europe/Belgrade", meeting.GetProperty("timeZoneId").GetString());
    Assert.Equal("https://meet.example.com/abc", meeting.GetProperty("callUrl").GetString());
    Assert.Equal("Applied", card.GetProperty("stage").GetString());
  }

  [Fact]
  public async Task AddEvent_MeetingEndWithoutOffset_TreatsItAsUtc()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);
    var start = new DateTime(2099, 3, 1, 10, 0, 0, DateTimeKind.Utc);

    var item = StructuredOf(await client.CallToolAsync(AddEventTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["type"] = "TechInterview",
      ["occurredAt"] = start.ToString("O"),
      ["meetingEnd"] = "2099-03-01T11:30:00",
    }));

    var end = item.GetProperty("meeting").GetProperty("endUtc").GetDateTime().ToUniversalTime();
    Assert.Equal(new DateTime(2099, 3, 1, 11, 30, 0, DateTimeKind.Utc), end);
  }

  [Fact]
  public async Task AddEvent_MeetingEndWithOffset_IsConvertedToUtc()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);
    var start = new DateTime(2099, 3, 1, 10, 0, 0, DateTimeKind.Utc);

    var item = StructuredOf(await client.CallToolAsync(AddEventTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["type"] = "TechInterview",
      ["occurredAt"] = start.ToString("O"),
      ["meetingEnd"] = "2099-03-01T13:30:00+02:00",
    }));

    var end = item.GetProperty("meeting").GetProperty("endUtc").GetDateTime().ToUniversalTime();
    Assert.Equal(new DateTime(2099, 3, 1, 11, 30, 0, DateTimeKind.Utc), end);
  }

  [Fact]
  public async Task AddEvent_MeetingEndWithoutOccurredAt_ReturnsErrorAndAddsNothing()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);

    var result = await client.CallToolAsync(AddEventTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["type"] = "Screening",
      ["meetingEnd"] = DateTime.UtcNow.AddDays(2).ToString("O"),
    });

    Assert.True(result.IsError);
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.DoesNotContain(card.GetProperty("timeline").EnumerateArray(), e => e.GetProperty("type").GetString() == "Screening");
  }

  [Fact]
  public async Task AddEvent_BlankMeetingFieldsWithoutMeetingEnd_AddsPlainEvent()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);

    var result = await client.CallToolAsync(AddEventTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["type"] = "Note",
      ["note"] = "called",
      ["timeZone"] = "",
      ["callUrl"] = " ",
    });

    Assert.NotEqual(true, result.IsError);
  }

  [Fact]
  public async Task AddEvent_MeetingWithoutTimeZone_UsesProfileTimeZone()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);
    var start = DateTime.UtcNow.AddDays(2);

    var item = StructuredOf(await client.CallToolAsync(AddEventTool, MeetingArgs(id, start, start.AddHours(1))));

    Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("meeting").GetProperty("timeZoneId").GetString()));
  }

  [Theory]
  [InlineData("timeZone", "Europe/Belgrade")]
  [InlineData("callUrl", "https://meet.example.com/abc")]
  [InlineData("calendarEventId", "cal-1")]
  [InlineData("calendarEventUrl", "https://calendar.example.com/e/1")]
  public async Task AddEvent_MeetingFieldWithoutMeetingEnd_ReturnsErrorAndAddsNothing(string name, string value)
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);

    var result = await client.CallToolAsync(AddEventTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["type"] = "Screening",
      [name] = value,
    });

    Assert.True(result.IsError);
    var card = StructuredOf(await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["id"] = id }));
    Assert.DoesNotContain(card.GetProperty("timeline").EnumerateArray(), e => e.GetProperty("type").GetString() == "Screening");
  }

  [Fact]
  public async Task AddEvent_MeetingEndBeforeStart_ReturnsError()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);
    var start = DateTime.UtcNow.AddDays(2);

    var result = await client.CallToolAsync(AddEventTool, MeetingArgs(id, start, start.AddMinutes(-10)));

    Assert.True(result.IsError);
    Assert.False(string.IsNullOrWhiteSpace(TextOf(result)));
  }

  [Fact]
  public async Task AddEvent_MeetingInvalidCallUrl_ReturnsError()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);
    var start = DateTime.UtcNow.AddDays(2);

    var result = await client.CallToolAsync(AddEventTool, MeetingArgs(id, start, start.AddHours(1), new Dictionary<string, object?>
    {
      ["callUrl"] = "not a url",
    }));

    Assert.True(result.IsError);
  }

  [Fact]
  public async Task AddEvent_MeetingOnNote_ReturnsError()
  {
    var (client, userId) = await ConnectWithProfileAsync();
    await using var _ = client;
    var id = await SeedAppliedVacancyAsync(userId);
    var start = DateTime.UtcNow.AddDays(2);

    var result = await client.CallToolAsync(AddEventTool, new Dictionary<string, object?>
    {
      ["vacancyId"] = id,
      ["type"] = "Note",
      ["occurredAt"] = start.ToString("O"),
      ["meetingEnd"] = start.AddHours(1).ToString("O"),
    });

    Assert.True(result.IsError);
  }

  [Fact]
  public async Task AddEvent_MeetingWithoutApplication_ReturnsError()
  {
    await using var client = await ConnectAsync();
    var id = await IngestAsync(client);
    var start = DateTime.UtcNow.AddDays(2);

    var result = await client.CallToolAsync(AddEventTool, MeetingArgs(id, start, start.AddHours(1)));

    Assert.True(result.IsError);
  }

  private static Dictionary<string, object?> MeetingArgs(
    Guid vacancyId,
    DateTime start,
    DateTime end,
    Dictionary<string, object?>? extra = null)
  {
    var args = new Dictionary<string, object?>
    {
      ["vacancyId"] = vacancyId,
      ["type"] = "Screening",
      ["occurredAt"] = start.ToString("O"),
      ["meetingEnd"] = end.ToString("O"),
    };
    foreach (var (key, value) in extra ?? [])
    {
      args[key] = value;
    }

    return args;
  }
}
