using Bunit;
using Karajob.Application.Users;
using Karajob.Application.Vacancies;
using Karajob.Domain.Applications;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Users;
using Karajob.Tests.Web.Components.Shared;
using Karajob.Web.Components.Vacancies;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Vacancies;

public class ScheduleMeetingDialogTests : VacancyWebFixture
{
  [Fact]
  public async Task Save_Defaults_AddsOneHourMeetingInProfileZoneAsUtc()
  {
    Context.Services.AddSingleton<ICurrentUser>(new FixedCurrentUser(SeedData.OwnerId, TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo")));
    var vacancyId = await AppliedVacancyAsync();
    var (provider, reference) = await ShowDialogAsync(Parameters(vacancyId));

    provider.Find(".meeting-save").Click();

    var result = await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    Assert.False(result!.Canceled);
    var found = await Vacancies.FindAsync(vacancyId);
    var item = Assert.Single(found!.Timeline, e => e.Type == ApplicationEventType.Screening);
    var meeting = Assert.IsType<MeetingItem>(item.Meeting);
    Assert.Equal(TimeSpan.FromHours(1), meeting.EndUtc - item.OccurredAt);
    Assert.Equal(DateTimeKind.Utc, item.OccurredAt.Kind);
    Assert.Equal("Asia/Tokyo", meeting.TimeZoneId);
    Assert.Equal(VacancyStage.Applied, found.Stage);
  }

  [Fact]
  public async Task Save_MeetingZoneDiffersFromProfile_ConvertsEnteredTimesFromMeetingZone()
  {
    Context.Services.AddSingleton<ICurrentUser>(new FixedCurrentUser(SeedData.OwnerId, TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo")));
    var vacancyId = await AppliedVacancyAsync();
    var (provider, reference) = await ShowDialogAsync(Parameters(vacancyId));
    var zone = provider.FindComponent<MudAutocomplete<string>>();
    await provider.InvokeAsync(() => zone.Instance.ValueChanged.InvokeAsync("Europe/Belgrade"));

    provider.Find(".meeting-save").Click();

    await reference.Result!.WaitAsync(TimeSpan.FromSeconds(5));
    var found = await Vacancies.FindAsync(vacancyId);
    var item = Assert.Single(found!.Timeline, e => e.Type == ApplicationEventType.Screening);
    Assert.Equal("Europe/Belgrade", item.Meeting!.TimeZoneId);
    var belgrade = TimeZoneInfo.FindSystemTimeZoneById("Europe/Belgrade");
    var wallClock = TimeZoneInfo.ConvertTimeFromUtc(item.OccurredAt, belgrade);
    Assert.Equal(0, wallClock.Minute);
    Assert.Equal(TimeSpan.FromHours(1), item.Meeting.EndUtc - item.OccurredAt);
  }

  [Fact]
  public async Task Save_InvalidCallLink_KeepsDialogOpenAndAddsNothing()
  {
    var vacancyId = await AppliedVacancyAsync();
    var (provider, reference) = await ShowDialogAsync(Parameters(vacancyId));
    provider.Find(".meeting-call-url input").Input("not a link");

    provider.Find(".meeting-save").Click();

    provider.WaitForAssertion(() => Assert.Contains("mud-input-error", provider.Find(".meeting-call-url").InnerHtml));
    Assert.False(reference.Result!.IsCompleted);
    var found = await Vacancies.FindAsync(vacancyId);
    Assert.DoesNotContain(found!.Timeline, e => e.Meeting is not null);
  }

  [Theory]
  [InlineData(".meeting-call-url", "https://meet.example.com/abc")]
  [InlineData(".meeting-calendar-url", "https://calendar.example.com/event/1")]
  public async Task Input_UrlField_ShowsOpenLink(string field, string url)
  {
    var (provider, _) = await ShowDialogAsync(Parameters(Guid.NewGuid()));

    await UrlFieldProbe.TypeAsync(provider, field, url);

    UrlFieldProbe.AssertOpens(provider, field, url);
  }

  private static DialogParameters<ScheduleMeetingDialog> ParametersFor(Guid vacancyId, DateTime discoveredAt)
  {
    return new DialogParameters<ScheduleMeetingDialog>
    {
      { d => d.VacancyId, vacancyId },
      { d => d.DiscoveredAt, discoveredAt },
    };
  }

  private DialogParameters<ScheduleMeetingDialog> Parameters(Guid vacancyId)
  {
    return ParametersFor(vacancyId, DateTime.UtcNow.AddDays(-1));
  }

  private async Task<Guid> AppliedVacancyAsync()
  {
    var trackId = await CreateTrackAsync();
    return await CreateOnBoardAsync(VacancyStage.Applied, trackId, "https://example.com/jobs/meeting");
  }
}
