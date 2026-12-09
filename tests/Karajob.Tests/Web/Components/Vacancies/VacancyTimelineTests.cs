using Bunit;
using Karajob.Application.Users;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Users;
using Karajob.Web.Components.Vacancies;
using Microsoft.Extensions.DependencyInjection;

namespace Karajob.Tests.Web.Components.Vacancies;

public class VacancyTimelineTests : VacancyWebFixture
{
  private static readonly DateTime Start = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);

  [Fact]
  public void Render_HasApplication_ShowsScheduleButton()
  {
    var cut = RenderTimeline(hasApplication: true);

    Assert.Single(cut.FindAll(".timeline-schedule"));
  }

  [Fact]
  public void Render_NoApplication_HidesScheduleButton()
  {
    var cut = RenderTimeline(hasApplication: false);

    Assert.Empty(cut.FindAll(".timeline-schedule"));
  }

  [Fact]
  public void ClickSchedule_Always_InvokesOnSchedule()
  {
    var calls = 0;
    var cut = RenderTimeline(hasApplication: true, onSchedule: () => calls++);

    cut.Find(".timeline-schedule").Click();

    Assert.Equal(1, calls);
  }

  [Fact]
  public void Render_MeetingItem_ShowsStartAndEndInProfileTimeZone()
  {
    UseProfileZone("Asia/Tokyo");
    var cut = RenderTimeline(MeetingItem("Asia/Tokyo"));

    var text = cut.Find(".timeline-item").TextContent;

    Assert.Contains("12.11.2026 19:00", text);
    Assert.Contains("12.11.2026 19:45", text);
  }

  [Fact]
  public void Render_MeetingItemInUtcProfile_ShowsUtcTimes()
  {
    var cut = RenderTimeline(MeetingItem("UTC"));

    var text = cut.Find(".timeline-item").TextContent;

    Assert.Contains("12.11.2026 10:00", text);
    Assert.Contains("12.11.2026 10:45", text);
  }

  [Fact]
  public void Render_MeetingWithCallUrl_ShowsSafeExternalLink()
  {
    var cut = RenderTimeline(MeetingItem("UTC", callUrl: "https://meet.example.com/abc"));

    var link = cut.Find("a.meeting-call-link");

    Assert.Equal("https://meet.example.com/abc", link.GetAttribute("href"));
    Assert.Equal("_blank", link.GetAttribute("target"));
    Assert.Contains("noopener", link.GetAttribute("rel"));
  }

  [Fact]
  public void Render_MeetingWithoutCallUrl_HidesCallLink()
  {
    var cut = RenderTimeline(MeetingItem("UTC"));

    Assert.Empty(cut.FindAll(".meeting-call-link"));
  }

  [Fact]
  public void Render_MeetingWithCalendarEventUrl_ShowsCalendarLink()
  {
    var cut = RenderTimeline(MeetingItem("UTC", calendarEventUrl: "https://calendar.example.com/e/1"));

    var link = cut.Find("a.meeting-calendar-link");

    Assert.Equal("https://calendar.example.com/e/1", link.GetAttribute("href"));
  }

  [Fact]
  public void Render_MeetingWithoutCalendarEventUrl_HidesCalendarLink()
  {
    var cut = RenderTimeline(MeetingItem("UTC", calendarEventId: "cal-1"));

    Assert.Empty(cut.FindAll(".meeting-calendar-link"));
  }

  [Fact]
  public void Render_MeetingZoneDiffersFromProfile_ShowsMeetingZone()
  {
    UseProfileZone("Asia/Tokyo");
    var cut = RenderTimeline(MeetingItem("Europe/Belgrade"));

    Assert.Contains("Europe/Belgrade", cut.Find(".meeting-zone").TextContent);
  }

  [Fact]
  public void Render_MeetingZoneSameAsProfile_HidesMeetingZone()
  {
    UseProfileZone("Asia/Tokyo");
    var cut = RenderTimeline(MeetingItem("Asia/Tokyo"));

    Assert.Empty(cut.FindAll(".meeting-zone"));
  }

  [Fact]
  public void Render_ItemWithoutMeeting_ShowsNoMeetingElements()
  {
    var item = new TimelineItem(Guid.NewGuid(), ApplicationEventType.Note, Start, null, null, "plain note");

    var cut = RenderTimeline(item);

    Assert.Empty(cut.FindAll(".meeting-call-link"));
    Assert.Empty(cut.FindAll(".meeting-calendar-link"));
    Assert.Empty(cut.FindAll(".meeting-zone"));
    Assert.DoesNotContain("19:45", cut.Find(".timeline-item").TextContent);
  }

  private void UseProfileZone(string id)
  {
    Context.Services.AddSingleton<ICurrentUser>(new FixedCurrentUser(SeedData.OwnerId, TimeZoneInfo.FindSystemTimeZoneById(id)));
  }

  private static TimelineItem MeetingItem(
    string zone,
    string? callUrl = null,
    string? calendarEventId = null,
    string? calendarEventUrl = null)
  {
    return new TimelineItem(
      Guid.NewGuid(),
      ApplicationEventType.Screening,
      Start,
      null,
      null,
      null,
      new MeetingItem(Start.AddMinutes(45), zone, callUrl, calendarEventId, calendarEventUrl));
  }

  private IRenderedComponent<VacancyTimeline> RenderTimeline(
    TimelineItem? item = null,
    bool hasApplication = false,
    Action? onSchedule = null)
  {
    IReadOnlyList<TimelineItem> items = item is null ? [] : [item];
    return Context.Render<VacancyTimeline>(p =>
    {
      p.Add(c => c.Items, items);
      p.Add(c => c.DiscoveredAt, Start.AddDays(-1));
      p.Add(c => c.HasApplication, hasApplication);
      if (onSchedule is not null)
      {
        p.Add(c => c.OnSchedule, onSchedule);
      }
    });
  }
}
