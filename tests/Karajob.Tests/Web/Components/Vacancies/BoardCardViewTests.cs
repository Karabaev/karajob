using Bunit;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Vacancies;
using Karajob.Web.Components.Vacancies;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public class BoardCardViewTests : VacancyWebFixture
{
  private const string CompanyIconUrl = "https://pixel-forge.example/favicon.ico";

  private static readonly Guid CardId = Guid.Parse("11111111-1111-1111-1111-111111111111");

  [Theory]
  [InlineData(VacancyStage.Targeted, null)]
  [InlineData(VacancyStage.Preparing, null)]
  [InlineData(VacancyStage.Applied, null)]
  [InlineData(VacancyStage.Interviewing, null)]
  [InlineData(VacancyStage.Closed, ApplicationOutcome.Rejected)]
  public void Render_OpenableUrl_ShowsOpenLinkInEveryStage(VacancyStage stage, ApplicationOutcome? outcome)
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", stage, outcome));

    var link = Assert.Single(cut.FindAll("a.board-open-link"));
    Assert.Equal("https://example.com/jobs/1", link.GetAttribute("href"));
  }

  [Fact]
  public void Render_OpenLink_OpensInNewTabWithoutOpener()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1"));

    var link = cut.Find("a.board-open-link");
    Assert.Equal("_blank", link.GetAttribute("target"));
    var rel = link.GetAttribute("rel");
    Assert.Contains("noopener", rel);
    Assert.Contains("noreferrer", rel);
  }

  [Fact]
  public void Render_OpenLink_HasAccessibleLabel()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1"));

    Assert.Equal("Open the link", cut.Find("a.board-open-link").GetAttribute("aria-label"));
  }

  [Fact]
  public void Render_OpenLink_DoesNotPointToVacancyPage()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1"));

    var href = cut.Find("a.board-open-link").GetAttribute("href");
    Assert.DoesNotContain("/vacancies", href);
  }

  [Fact]
  public void Render_Card_TitleStillLinksToVacancyPage()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", title: "Unity Developer"));

    var titleLink = Assert.Single(cut.FindAll("a"), a => a.GetAttribute("href") == $"/vacancies/{CardId}");
    Assert.Contains("Unity Developer", titleLink.TextContent);
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("javascript:alert(1)")]
  [InlineData("ftp://x.com")]
  [InlineData("")]
  public void Render_UrlNotOpenable_HidesOpenLink(string url)
  {
    var cut = RenderCard(Card(url));

    Assert.Empty(cut.FindAll(".board-open-link"));
  }

  [Fact]
  public void Render_UrlNotOpenable_StillShowsTitleLink()
  {
    var cut = RenderCard(Card("not a url", title: "Unity Developer"));

    Assert.Single(cut.FindAll("a"), a => a.GetAttribute("href") == $"/vacancies/{CardId}");
  }

  [Fact]
  public void Render_StageDaysZero_ShowsToday()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", stageDays: 0));

    Assert.Equal("today", cut.Find(".board-stage-age").TextContent.Trim());
  }

  [Theory]
  [InlineData(1)]
  [InlineData(3)]
  [InlineData(7)]
  public void Render_StageDaysUpToWeek_ShowsDaysAgo(int days)
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", stageDays: days));

    Assert.Equal($"{days}d ago", cut.Find(".board-stage-age").TextContent.Trim());
  }

  [Fact]
  public void Render_StageDaysOverWeek_ShowsLocalDate()
  {
    var enteredAt = new DateTime(2026, 3, 5, 12, 30, 0, DateTimeKind.Utc);

    var cut = RenderCard(Card("https://example.com/jobs/1", stageEnteredAt: enteredAt, stageDays: 8));

    Assert.Equal("05.03.2026", cut.Find(".board-stage-age").TextContent.Trim());
  }

  [Fact]
  public void Render_StageAge_ExposesLocalDateTimeAsEnteredAttribute()
  {
    var enteredAt = new DateTime(2026, 3, 5, 12, 30, 0, DateTimeKind.Utc);

    var cut = RenderCard(Card("https://example.com/jobs/1", stageEnteredAt: enteredAt, stageDays: 2));

    Assert.Equal("05.03.2026 12:30", cut.Find(".board-stage-age").GetAttribute("data-entered"));
  }

  [Fact]
  public void Render_Stale_AddsStaleClassToCard()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", VacancyStage.Applied, isStale: true));

    Assert.Contains("board-card-stale", cut.Find(".board-card").ClassList);
  }

  [Fact]
  public void Render_NotStale_DoesNotAddStaleClass()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", VacancyStage.Applied, isStale: false));

    Assert.DoesNotContain("board-card-stale", cut.Find(".board-card").ClassList);
  }

  [Theory]
  [InlineData(true, "mud-warning-text")]
  [InlineData(false, "mud-text-secondary")]
  public void Render_StageAge_ColorFollowsStaleness(bool isStale, string expectedClass)
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", VacancyStage.Applied, isStale: isStale));

    Assert.Contains(expectedClass, cut.Find(".board-stage-age").ClassList);
  }

  [Fact]
  public void Render_CompanyAndTitle_ShowsCompanyLabelInSecondLine()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", title: "Unity Developer") with
    {
      CompanyName = "Pixel Forge",
      RoleName = "Gameplay",
      CompanyIconUrl = CompanyIconUrl,
    });

    var label = Assert.Single(cut.FindAll(".company-label"));
    Assert.Contains("Pixel Forge", label.TextContent);
    Assert.Equal(CompanyIconUrl, label.QuerySelector(".company-icon img")?.GetAttribute("src"));
    Assert.Null(cut.Find($"a[href='/vacancies/{CardId}']").QuerySelector(".company-label"));
    Assert.Contains("Gameplay", cut.Find(".board-card").TextContent);
  }

  [Fact]
  public void Render_CompanyWithoutTitle_ShowsCompanyLabelInVacancyLink()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1") with
    {
      CompanyName = "Pixel Forge",
      RoleName = "Gameplay",
      CompanyIconUrl = CompanyIconUrl,
    });

    var link = cut.Find($"a[href='/vacancies/{CardId}']");
    var label = link.QuerySelector(".company-label");
    Assert.NotNull(label);
    Assert.Contains("Pixel Forge", label.TextContent);
    Assert.Equal(CompanyIconUrl, label.QuerySelector(".company-icon img")?.GetAttribute("src"));
    Assert.Contains("Gameplay", link.TextContent);
  }

  [Fact]
  public void Render_CompanyWithoutIconUrl_ShowsLetterIconWithoutImage()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1") with { CompanyName = "Pixel Forge" });

    var icon = Assert.Single(cut.FindAll(".company-label .company-icon"));
    Assert.Null(icon.QuerySelector("img"));
  }

  [Theory]
  [InlineData(null, null)]
  [InlineData("Unity Developer", null)]
  [InlineData(null, "Gameplay")]
  [InlineData("Unity Developer", "Gameplay")]
  public void Render_NoCompany_HasNoCompanyIcon(string? title, string? role)
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", title: title) with { RoleName = role });

    Assert.Empty(cut.FindAll(".company-icon"));
  }

  [Theory]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Interviewing)]
  public void Render_StageClosableFromBoard_ShowsCloseButton(VacancyStage stage)
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", stage));

    Assert.Single(cut.FindAll(".board-close"));
  }

  [Theory]
  [InlineData(VacancyStage.Targeted, null)]
  [InlineData(VacancyStage.Preparing, null)]
  [InlineData(VacancyStage.Closed, ApplicationOutcome.Rejected)]
  public void Render_StageNotClosableFromBoard_HidesCloseButton(VacancyStage stage, ApplicationOutcome? outcome)
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", stage, outcome));

    Assert.Empty(cut.FindAll(".board-close"));
  }

  [Theory]
  [InlineData(VacancyStage.Applied)]
  [InlineData(VacancyStage.Interviewing)]
  public void ClickClose_StageClosableFromBoard_RequestsMoveToClosed(VacancyStage stage)
  {
    var requested = new List<VacancyStage>();
    var cut = RenderCard(Card("https://example.com/jobs/1", stage), requested.Add);

    cut.Find(".board-close").Click();

    Assert.Equal([VacancyStage.Closed], requested);
  }

  [Theory]
  [InlineData(VacancyStage.Targeted)]
  [InlineData(VacancyStage.Preparing)]
  [InlineData(VacancyStage.Applied)]
  public void Render_StageWithForwardMove_ShowsNextButton(VacancyStage stage)
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", stage));

    Assert.Single(cut.FindAll(".board-next"));
  }

  [Fact]
  public void Render_InterviewingCard_HasNoNextButton()
  {
    var cut = RenderCard(Card("https://example.com/jobs/1", VacancyStage.Interviewing));

    Assert.Empty(cut.FindAll(".board-next"));
  }

  private IRenderedComponent<BoardCardView> RenderCard(BoardCard card, Action<VacancyStage>? onMoveRequested = null)
  {
    Context.Render<MudPopoverProvider>();
    return Context.Render<BoardCardView>(p =>
    {
      p.Add(c => c.Card, card);
      if (onMoveRequested is not null)
      {
        p.Add(c => c.OnMoveRequested, onMoveRequested);
      }
    });
  }

  private static BoardCard Card(
    string url,
    VacancyStage stage = VacancyStage.Targeted,
    ApplicationOutcome? outcome = null,
    string? title = null,
    DateTime? stageEnteredAt = null,
    int stageDays = 0,
    bool isStale = false)
  {
    var entered = stageEnteredAt ?? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    return new BoardCard(CardId, url, title, null, null, stage, outcome, entered, stageDays, isStale);
  }
}
