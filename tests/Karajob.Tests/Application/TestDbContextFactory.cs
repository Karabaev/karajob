using Karajob.Application.Applications;
using Karajob.Application.Catalogs;
using Karajob.Application.Companies;
using Karajob.Application.Cvs;
using Karajob.Application.Files;
using Karajob.Application.Goals;
using Karajob.Application.JobBoards;
using Karajob.Application.Tracks;
using Karajob.Application.MasterProfiles;
using Karajob.Application.Metrics;
using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Karajob.Application.SearchContexts;
using Karajob.Application.Users;
using Karajob.Application.Vacancies;
using Karajob.Infrastructure.Cvs;
using Karajob.Application.WeeklyReviews;
using Karajob.Infrastructure.Users;
using Karajob.Tests.Application.Companies;
using Karajob.Tests.Application.Vacancies;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Application;

internal class TestDbContextFactory(SqliteTestDatabase database, Guid userId) : IKarajobDbContextFactory
{
  public static CompanyService CreateCompanyService(SqliteTestDatabase database, Guid userId, ISiteIconReader? iconReader = null)
  {
    return new CompanyService(
      new TestDbContextFactory(database, userId),
      new FixedCurrentUser(userId),
      TestLocalizer.For<CompanyMessages>(),
      iconReader ?? new StubSiteIconReader());
  }

  public static CompanyImportService CreateCompanyImportService(SqliteTestDatabase database, Guid userId)
  {
    return new CompanyImportService(CreateCompanyService(database, userId), TestLocalizer.For<CompanyMessages>());
  }

  public static JobBoardService CreateJobBoardService(SqliteTestDatabase database, Guid userId, IPageTitleReader? titleReader = null)
  {
    return new JobBoardService(
      new TestDbContextFactory(database, userId),
      titleReader ?? new StubPageTitleReader(),
      TestLocalizer.For<JobBoardMessages>());
  }

  public static CatalogService CreateCatalogService(SqliteTestDatabase database, Guid userId)
  {
    return new CatalogService(new TestDbContextFactory(database, userId), TestLocalizer.For<CatalogMessages>());
  }

  public static TrackService CreateTrackService(SqliteTestDatabase database, Guid userId, TimeProvider timeProvider)
  {
    return new TrackService(new TestDbContextFactory(database, userId), new FixedCurrentUser(userId), timeProvider, TestLocalizer.For<TrackMessages>());
  }

  public static CvService CreateCvService(
    SqliteTestDatabase database,
    Guid userId,
    IFileStorage fileStorage,
    TimeProvider timeProvider,
    CvOptions options,
    ICvTextExtractor? textExtractor = null)
  {
    return new CvService(new TestDbContextFactory(database, userId), new FixedCurrentUser(userId), fileStorage, textExtractor ?? new CvTextExtractor(NullLogger<CvTextExtractor>.Instance), timeProvider, options, NullLogger<CvService>.Instance, TestLocalizer.For<CvMessages>());
  }

  public static TagService CreateTagService(SqliteTestDatabase database, Guid userId)
  {
    return new TagService(new TestDbContextFactory(database, userId), TestLocalizer.For<CvMessages>());
  }

  public static MasterProfileService CreateMasterProfileService(SqliteTestDatabase database, Guid userId, TimeProvider timeProvider)
  {
    return new MasterProfileService(new TestDbContextFactory(database, userId), new FixedCurrentUser(userId), timeProvider, TestLocalizer.For<MasterProfileMessages>());
  }

  public static VacancyService CreateVacancyService(
    SqliteTestDatabase database,
    Guid userId,
    TimeProvider timeProvider,
    IPageTitleReader? titleReader = null,
    TimeZoneInfo? timeZone = null)
  {
    return new VacancyService(
      new TestDbContextFactory(database, userId),
      new FixedCurrentUser(userId, timeZone),
      timeProvider,
      titleReader ?? new StubPageTitleReader(),
      TestLocalizer.For<VacancyMessages>());
  }

  public static CompanyUpsertService CreateCompanyUpsertService(SqliteTestDatabase database, Guid userId)
  {
    return new CompanyUpsertService(
      CreateCompanyService(database, userId),
      new TestDbContextFactory(database, userId),
      TestLocalizer.For<CompanyMessages>());
  }

  public static IngestService CreateIngestService(
    SqliteTestDatabase database,
    Guid userId,
    TimeProvider timeProvider,
    IPageTitleReader? titleReader = null)
  {
    var reader = titleReader ?? new StubPageTitleReader();
    return new IngestService(
      new TestDbContextFactory(database, userId),
      new FixedCurrentUser(userId),
      timeProvider,
      reader,
      CreateCompanyUpsertService(database, userId),
      CreateVacancyService(database, userId, timeProvider, reader),
      TestLocalizer.For<VacancyMessages>());
  }

  public static VacancyReadService CreateVacancyReadService(SqliteTestDatabase database, Guid userId)
  {
    return new VacancyReadService(
      new TestDbContextFactory(database, userId),
      CreateCompanyService(database, userId),
      TestLocalizer.For<VacancyMessages>());
  }

  public static ApplicationService CreateApplicationService(SqliteTestDatabase database, Guid userId)
  {
    return new ApplicationService(new TestDbContextFactory(database, userId));
  }

  public static UserService CreateUserService(SqliteTestDatabase database, Guid userId, TimeProvider timeProvider)
  {
    return new UserService(new TestDbContextFactory(database, userId), timeProvider, TestLocalizer.For<UserMessages>());
  }

  public static SearchGoalService CreateSearchGoalService(SqliteTestDatabase database, Guid userId)
  {
    return new SearchGoalService(new TestDbContextFactory(database, userId), TestLocalizer.For<GoalMessages>());
  }

  public static SearchContextService CreateSearchContextService(SqliteTestDatabase database, Guid userId)
  {
    return new SearchContextService(new TestDbContextFactory(database, userId));
  }

  public static TrackDecisionService CreateTrackDecisionService(
    SqliteTestDatabase database,
    Guid userId,
    TimeProvider timeProvider,
    TimeZoneInfo? timeZone = null)
  {
    return new TrackDecisionService(
      new TestDbContextFactory(database, userId),
      new FixedCurrentUser(userId, timeZone),
      timeProvider,
      CreateTrackMetricsService(database, userId, timeProvider, timeZone),
      TestLocalizer.For<TrackMessages>());
  }

  public static WeeklyReviewService CreateWeeklyReviewService(
    SqliteTestDatabase database,
    Guid userId,
    TimeProvider timeProvider,
    TimeZoneInfo? timeZone = null)
  {
    return new WeeklyReviewService(
      new TestDbContextFactory(database, userId),
      new FixedCurrentUser(userId, timeZone),
      timeProvider,
      CreateTrackMetricsService(database, userId, timeProvider, timeZone));
  }

  public static TrackMetricsService CreateTrackMetricsService(SqliteTestDatabase database, Guid userId, TimeProvider timeProvider, TimeZoneInfo? timeZone = null)
  {
    return new TrackMetricsService(new TestDbContextFactory(database, userId), new FixedCurrentUser(userId, timeZone), timeProvider);
  }

  public Task<IKarajobDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
  {
    return Task.FromResult<IKarajobDbContext>(database.CreateContext(userId));
  }
}
