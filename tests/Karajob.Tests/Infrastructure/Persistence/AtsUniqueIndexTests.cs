using Karajob.Domain.Companies;
using Karajob.Domain.Vacancies;
using Karajob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Infrastructure.Persistence;

public class AtsUniqueIndexTests
{
  private static Company CompanyWithBoard(string slug, AtsProvider provider, string boardSlug)
  {
    var company = new Company(slug, slug);
    company.SetAtsBoard(new AtsBoard(provider, boardSlug));
    return company;
  }

  private static Vacancy VacancyWithExternalId(Guid userId, string url, AtsProvider provider, string postingId)
  {
    var vacancy = new Vacancy(userId, url, VacancySource.Manual, PersistenceFixtures.Moment);
    vacancy.SetExternalId(provider, postingId);
    return vacancy;
  }

  [Fact]
  public async Task SaveChanges_SameAtsBoardOnTwoCompanies_ThrowsDbUpdateException()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using (var first = database.CreateContext(SeedData.OwnerId))
    {
      first.Companies.Add(CompanyWithBoard("board-one", AtsProvider.Lever, "shared"));
      await first.SaveChangesAsync();
    }

    await using var second = database.CreateContext(SeedData.OwnerId);
    second.Companies.Add(CompanyWithBoard("board-two", AtsProvider.Lever, "shared"));

    await Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync());
  }

  [Fact]
  public async Task SaveChanges_SameBoardSlugOnDifferentProviders_Succeeds()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using var context = database.CreateContext(SeedData.OwnerId);
    context.Companies.Add(CompanyWithBoard("board-one", AtsProvider.Lever, "shared"));
    context.Companies.Add(CompanyWithBoard("board-two", AtsProvider.Ashby, "shared"));

    await context.SaveChangesAsync();

    Assert.Equal(2, await context.Companies.CountAsync(c => c.AtsBoardSlug == "shared"));
  }

  [Fact]
  public async Task SaveChanges_TwoCompaniesWithoutBoard_Succeeds()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using var context = database.CreateContext(SeedData.OwnerId);
    context.Companies.Add(new Company("no-board-one", "One"));
    context.Companies.Add(new Company("no-board-two", "Two"));

    await context.SaveChangesAsync();

    Assert.Equal(2, await context.Companies.CountAsync(c => c.AtsProvider == null));
  }

  [Fact]
  public async Task SaveChanges_SameExternalIdForSameUser_ThrowsDbUpdateException()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using (var first = database.CreateContext(SeedData.OwnerId))
    {
      first.Vacancies.Add(VacancyWithExternalId(SeedData.OwnerId, "https://example.com/jobs/1", AtsProvider.Lever, "abc"));
      await first.SaveChangesAsync();
    }

    await using var second = database.CreateContext(SeedData.OwnerId);
    second.Vacancies.Add(VacancyWithExternalId(SeedData.OwnerId, "https://example.com/jobs/2", AtsProvider.Lever, "abc"));

    await Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync());
  }

  [Fact]
  public async Task SaveChanges_SameExternalIdForDifferentUsers_Succeeds()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    var other = await PersistenceFixtures.AddUserAsync(database);
    await using (var first = database.CreateContext(SeedData.OwnerId))
    {
      first.Vacancies.Add(VacancyWithExternalId(SeedData.OwnerId, "https://example.com/jobs/1", AtsProvider.Lever, "abc"));
      await first.SaveChangesAsync();
    }

    await using var second = database.CreateContext(other.Id);
    second.Vacancies.Add(VacancyWithExternalId(other.Id, "https://example.com/jobs/1", AtsProvider.Lever, "abc"));
    await second.SaveChangesAsync();

    Assert.Equal(1, await second.Vacancies.CountAsync(v => v.ExternalPostingId == "abc"));
  }

  [Fact]
  public async Task SaveChanges_SamePostingIdOnDifferentProviders_Succeeds()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using var context = database.CreateContext(SeedData.OwnerId);
    context.Vacancies.Add(VacancyWithExternalId(SeedData.OwnerId, "https://example.com/jobs/1", AtsProvider.Lever, "abc"));
    context.Vacancies.Add(VacancyWithExternalId(SeedData.OwnerId, "https://example.com/jobs/2", AtsProvider.Ashby, "abc"));

    await context.SaveChangesAsync();

    Assert.Equal(2, await context.Vacancies.CountAsync(v => v.ExternalPostingId == "abc"));
  }

  [Fact]
  public async Task SaveChanges_PostingIdsDifferingOnlyByCase_Succeeds()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using var context = database.CreateContext(SeedData.OwnerId);
    context.Vacancies.Add(VacancyWithExternalId(SeedData.OwnerId, "https://example.com/jobs/1", AtsProvider.Workable, "A1B2C3"));
    context.Vacancies.Add(VacancyWithExternalId(SeedData.OwnerId, "https://example.com/jobs/2", AtsProvider.Workable, "a1b2c3"));

    await context.SaveChangesAsync();

    Assert.Equal(2, await context.Vacancies.CountAsync(v => v.ExternalProvider == AtsProvider.Workable));
  }

  [Fact]
  public async Task SaveChanges_TwoVacanciesWithoutExternalId_Succeeds()
  {
    await using var database = await SqliteTestDatabase.CreateAsync();
    await using var context = database.CreateContext(SeedData.OwnerId);
    context.Vacancies.Add(new Vacancy(SeedData.OwnerId, "https://example.com/jobs/1", VacancySource.Manual, PersistenceFixtures.Moment));
    context.Vacancies.Add(new Vacancy(SeedData.OwnerId, "https://example.com/jobs/2", VacancySource.Manual, PersistenceFixtures.Moment));

    await context.SaveChangesAsync();

    Assert.Equal(2, await context.Vacancies.CountAsync(v => v.ExternalProvider == null));
  }
}
