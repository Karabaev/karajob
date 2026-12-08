using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Karajob.Application.Users;
using Karajob.Domain.Catalogs;
using Karajob.Domain.Normalization;
using Karajob.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Vacancies;

public class IngestService(
  IKarajobDbContextFactory dbContextFactory,
  ICurrentUser currentUser,
  TimeProvider timeProvider,
  IPageTitleReader titleReader,
  CompanyUpsertService companies,
  VacancyService vacancies,
  IStringLocalizer<VacancyMessages> localizer)
{
  public async Task<VacancyIngestResult> IngestVacancyAsync(VacancyIngestInput input, CancellationToken cancellationToken = default)
  {
    var url = NormalizeUrl(input.Url);
    if (await FindExistingAsync(url, cancellationToken) is { } existing) return existing;

    var warnings = new List<string>();
    Guid? companyId = null;
    if (VacancyService.BlankToNull(input.CompanyName) is { } companyName)
    {
      var company = await companies.UpsertAsync(
        new CompanyUpsertInput(companyName, Website: VacancyService.BlankToNull(input.CompanyWebsite)),
        cancellationToken);
      companyId = company.CompanyId;
      warnings.AddRange(company.Warnings);
      if (company.Outcome == UpsertOutcome.Created)
      {
        warnings.Add(localizer["Warning.CompanyCreated", company.Name]);
      }
    }

    Vacancy vacancy;
    await using (var lookupDb = await dbContextFactory.CreateDbContextAsync(cancellationToken))
    {
      vacancy = new Vacancy(currentUser.UserId, url, VacancySource.AiLink, timeProvider.GetUtcNow().UtcDateTime)
      {
        Title = VacancyService.CleanTitle(input.Title),
        CompanyId = companyId,
        RoleId = await FindCatalogAsync(lookupDb.Roles, input.Role, "Warning.UnknownRole", warnings, cancellationToken),
        LocationId = await FindCatalogAsync(lookupDb.Locations, input.Location, "Warning.UnknownLocation", warnings, cancellationToken),
        LanguageId = await FindLanguageAsync(lookupDb, input.Language, warnings, cancellationToken),
        WorkFormat = input.WorkFormat,
        Salary = await BuildSalaryAsync(lookupDb, input, warnings, cancellationToken),
        Description = VacancyService.BlankToNull(input.Description),
      };
    }

    // Read the page outside any DbContext: the request may take seconds and contexts are short-lived.
    vacancy.Title ??= VacancyService.CleanTitle(await titleReader.ReadTitleAsync(url, cancellationToken));

    await using (var db = await dbContextFactory.CreateDbContextAsync(cancellationToken))
    {
      db.Vacancies.Add(vacancy);
      try
      {
        await db.SaveChangesAsync(cancellationToken);
      }
      catch (DbUpdateException ex)
      {
        // The same link was ingested concurrently and the unique index rejected this insert.
        return await FindExistingAsync(url, cancellationToken)
          ?? throw new InvalidOperationException($"Saving vacancy {url} failed, and no existing vacancy has this URL.", ex);
      }
    }

    if (vacancy is { CompanyId: { } similarCompanyId, RoleId: { } roleId })
    {
      var similar = await vacancies.FindSimilarAsync(similarCompanyId, roleId, vacancy.Id, cancellationToken);
      if (similar.Count > 0)
      {
        warnings.Add(localizer["Warning.Similar", string.Join(", ", similar.Select(s => s.Url))]);
      }
    }

    return new VacancyIngestResult(vacancy.Id, false, vacancy.CompanyId, warnings);
  }

  private async Task<VacancyIngestResult?> FindExistingAsync(string url, CancellationToken cancellationToken)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var existing = await db.Vacancies.AsNoTracking()
      .Where(v => v.Url == url)
      .Select(v => new { v.Id, v.CompanyId })
      .FirstOrDefaultAsync(cancellationToken);
    return existing is null
      ? null
      : new VacancyIngestResult(existing.Id, true, existing.CompanyId, [localizer["Warning.AlreadyExists"]]);
  }

  private async Task<Guid?> FindCatalogAsync<T>(
    IQueryable<T> entries,
    string? value,
    string warningKey,
    List<string> warnings,
    CancellationToken cancellationToken)
    where T : CatalogEntry
  {
    if (VacancyService.BlankToNull(value) is not { } name) return null;

    var normalized = Normalize.Alias(name);
    var id = await entries.Where(e => e.NormalizedName == normalized).Select(e => (Guid?)e.Id).FirstOrDefaultAsync(cancellationToken);
    if (id is null)
    {
      var known = await entries.OrderBy(e => e.Name).Select(e => e.Name).ToListAsync(cancellationToken);
      warnings.Add(localizer[warningKey, name, string.Join(", ", known)]);
    }

    return id;
  }

  private async Task<Guid?> FindLanguageAsync(
    IKarajobDbContext db,
    string? value,
    List<string> warnings,
    CancellationToken cancellationToken)
  {
    if (VacancyService.BlankToNull(value) is not { } language) return null;

    var normalized = Normalize.Alias(language);
    var id = await db.Languages
      .Where(l => l.Code == normalized || l.NormalizedName == normalized)
      .Select(l => (Guid?)l.Id)
      .FirstOrDefaultAsync(cancellationToken);
    if (id is null)
    {
      var known = await db.Languages.OrderBy(l => l.Code).Select(l => l.Code + " (" + l.Name + ")").ToListAsync(cancellationToken);
      warnings.Add(localizer["Warning.UnknownLanguage", language, string.Join(", ", known)]);
    }

    return id;
  }

  private async Task<SalaryRange?> BuildSalaryAsync(
    IKarajobDbContext db,
    VacancyIngestInput input,
    List<string> warnings,
    CancellationToken cancellationToken)
  {
    if (input.SalaryMin is null && input.SalaryMax is null) return null;

    var currency = VacancyService.BlankToNull(input.SalaryCurrency)?.ToUpperInvariant() ?? string.Empty;
    if (!await db.Currencies.AnyAsync(c => c.Code == currency, cancellationToken))
    {
      var known = await db.Currencies.OrderBy(c => c.Code).Select(c => c.Code).ToListAsync(cancellationToken);
      warnings.Add(localizer["Warning.UnknownCurrency", currency, string.Join(", ", known)]);
      return null;
    }

    try
    {
      return new SalaryRange(input.SalaryMin, input.SalaryMax, currency);
    }
    catch (ArgumentException)
    {
      warnings.Add(localizer["Warning.SalaryInvalid"]);
      return null;
    }
  }

  private string NormalizeUrl(string url)
  {
    try
    {
      return Normalize.VacancyUrl(url);
    }
    catch (ArgumentException)
    {
      throw new ValidationFailedException(new Dictionary<string, string>
      {
        [nameof(VacancyIngestInput.Url)] = localizer["Error.UrlInvalid"],
      });
    }
  }
}
