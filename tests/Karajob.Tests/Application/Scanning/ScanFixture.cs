using Karajob.Application.Notifications;
using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Karajob.Domain.JobBoards;
using Karajob.Domain.Scanning;
using Karajob.Domain.Tracks;
using Karajob.Domain.Users;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Application.Notifications;
using Karajob.Tests.Application.Tracks;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Application.Scanning;

public abstract class ScanFixture : IAsyncLifetime
{
  protected static readonly DateTime Now = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);

  internal FixedTimeProvider Clock { get; } = new(Now);
  internal FakeAtsClient Greenhouse { get; } = new(AtsProvider.Greenhouse);
  internal FakeAtsClient Lever { get; } = new(AtsProvider.Lever);
  internal FakeDescriptionReader Reader { get; } = new(AtsProvider.Greenhouse);
  internal FakeNotifier Notifier { get; } = new();
  internal FakeJobFeedReader Feeds { get; } = new();
  internal FakeJobPostingPageReader Pages { get; } = new();
  protected NotificationOptions NotificationOptions { get; } = new() { BaseUrl = "https://karajob.example.com" };
  protected SqliteTestDatabase Database { get; private set; } = null!;
  protected Guid OwnerId { get; } = SeedData.OwnerId;
  protected Guid SecondUserId { get; private set; }
  protected ScanService Service { get; private set; } = null!;

  protected static AtsPosting Posting(
    string externalId,
    string title,
    string? url = null,
    string? description = "Posting description",
    DateTime? publishedAt = null)
  {
    return new AtsPosting(externalId, title, url ?? $"https://boards.greenhouse.io/acme/jobs/{externalId}", null, false, description, publishedAt);
  }

  protected ScanLogService LogFor(Guid userId)
  {
    return new ScanLogService(new TestDbContextFactory(Database, userId));
  }

  internal ProfileScanService ProfileScanFor(Guid userId)
  {
    return TestProfileScanRunner.CreateProfileScanService(Database, userId, [Reader], Clock, Notifier, NotificationOptions, Pages);
  }

  protected Task RunAsync(ScanTrigger trigger = ScanTrigger.Scheduled)
  {
    return Service.RunAsync(trigger);
  }

  protected async Task<Guid> AddCompanyAsync(
    string slug,
    string name,
    string? boardSlug = null,
    AtsProvider provider = AtsProvider.Greenhouse)
  {
    await using var context = Database.CreateContext(OwnerId);
    var company = new Company(slug, name);
    if (boardSlug is not null)
    {
      company.SetAtsBoard(new AtsBoard(provider, boardSlug));
    }

    context.Companies.Add(company);
    await context.SaveChangesAsync();
    return company.Id;
  }

  // The feed URL is written past JobBoard's own validation so that scan tests depend on the scan alone.
  protected async Task<Guid> AddJobBoardAsync(string name, string url, string? feedUrl = null)
  {
    await using var context = Database.CreateContext(OwnerId);
    var board = new JobBoard(name, url);
    context.JobBoards.Add(board);
    context.Entry(board).Property(b => b.FeedUrl).CurrentValue = feedUrl;
    await context.SaveChangesAsync();
    return board.Id;
  }

  protected async Task<List<Company>> LoadCompaniesAsync()
  {
    await using var context = Database.CreateContext(OwnerId);
    return await context.Companies.OrderBy(c => c.Name).ToListAsync();
  }

  protected async Task<Guid> AddTrackAsync(
    Guid userId,
    IReadOnlyList<string> keywords,
    IReadOnlyList<string>? stopWords = null,
    TrackStatus status = TrackStatus.Active,
    Guid? roleId = null,
    string name = "Track")
  {
    await using var context = Database.CreateContext(userId);
    var track = new Track(userId, name, roleId ?? SeedData.UnityDeveloperRoleId, SeedData.EnglishLanguageId, Now)
    {
      Status = status,
    };
    track.TitleKeywords.AddRange(keywords);
    track.TitleStopWords.AddRange(stopWords ?? []);
    context.Tracks.Add(track);
    await context.SaveChangesAsync();
    return track.Id;
  }

  protected async Task AddDismissedVacancyAsync(Guid userId, string url, string? externalId = null)
  {
    await using var context = Database.CreateContext(userId);
    var vacancy = new Vacancy(userId, url, VacancySource.Manual, Now);
    if (externalId is not null)
    {
      vacancy.SetExternalId(AtsProvider.Greenhouse, externalId);
    }

    vacancy.Dismiss(DismissReason.WrongRole, null, Now);
    context.Vacancies.Add(vacancy);
    await context.SaveChangesAsync();
  }

  protected async Task LinkTelegramAsync(Guid userId, long chatId)
  {
    await using var context = Database.CreateContext(userId);
    var user = await context.Users.SingleAsync(u => u.Id == userId);
    user.StartTelegramLink("test-hash", Now);
    user.CompleteTelegramLink("test-hash", chatId, Now);
    await context.SaveChangesAsync();
  }

  protected async Task<List<Vacancy>> LoadVacanciesAsync(Guid userId)
  {
    await using var context = Database.CreateContext(userId);
    return await context.Vacancies.Include(v => v.Matches).OrderBy(v => v.Title).ToListAsync();
  }

  public async Task InitializeAsync()
  {
    Database = await SqliteTestDatabase.CreateAsync();
    var second = new User("Second", "#26a69a", Now);
    SecondUserId = second.Id;
    await using (var context = Database.CreateContext(OwnerId))
    {
      context.Users.Add(second);
      await context.SaveChangesAsync();
    }

    Service = new ScanService(
      new TestDbContextFactory(Database, OwnerId),
      new AtsClients([Greenhouse, Lever]),
      Feeds,
      new TestProfileScanRunner(Database, [Reader], Clock, Notifier, NotificationOptions, Pages),
      Clock,
      NullLogger<ScanService>.Instance);
  }

  public async Task DisposeAsync()
  {
    await Database.DisposeAsync();
  }
}
