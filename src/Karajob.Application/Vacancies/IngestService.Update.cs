using Karajob.Application.Common;
using Karajob.Application.Persistence;
using Karajob.Domain.Catalogs;
using Karajob.Domain.Normalization;
using Karajob.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Application.Vacancies;

public partial class IngestService
{
  public async Task<VacancyUpdateResult> UpdateVacancyAsync(
    Guid vacancyId,
    VacancyUpdateInput input,
    CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var vacancy = await db.Vacancies
      .Include(v => v.Matches)
      .Include(v => v.Application)
      .FirstOrDefaultAsync(v => v.Id == vacancyId, cancellationToken)
      ?? throw new KeyNotFoundException($"Vacancy {vacancyId} was not found.");

    var cleared = CheckClearFields(input);
    var url = await CheckNewUrlAsync(db, vacancyId, input.Url, cancellationToken);

    var warnings = new List<string>();
    var roleId = await FindCatalogAsync(db.Roles, input.Role, "Warning.UnknownRole", warnings, cancellationToken);
    await CheckNewRoleAsync(db, vacancy, roleId, cancellationToken);

    var locationId = await FindCatalogAsync(db.Locations, input.Location, "Warning.UnknownLocation", warnings, cancellationToken);
    var languageId = await FindLanguageAsync(db, input.Language, warnings, cancellationToken);
    var workFormat = CheckWorkFormat(input.WorkFormat, warnings);
    var salary = await BuildSalaryAsync(db, input.SalaryMin, input.SalaryMax, input.SalaryCurrency, warnings, cancellationToken);
    if (input.SalaryMin is null && input.SalaryMax is null && VacancyService.BlankToNull(input.SalaryCurrency) is { } currency)
    {
      warnings.Add(localizer["Warning.CurrencyWithoutSalary", currency]);
    }

    var jobBoardId = await FindJobBoardAsync(db, input.JobBoard, warnings, cancellationToken);
    var platformIds = await FindCatalogListAsync(db.Platforms, input.Platforms, "Warning.UnknownPlatform", warnings, cancellationToken);
    var engineIds = await FindCatalogListAsync(db.Engines, input.Engines, "Warning.UnknownEngine", warnings, cancellationToken);

    var before = await SnapshotAsync(db, vacancy, cancellationToken);

    // After every check that can reject the update, so a rejected call never creates a shared company.
    var companyId = await MatchCompanyAsync(input.CompanyName, input.CompanyWebsite, warnings, cancellationToken);

    if (url is not null)
    {
      vacancy.ChangeUrl(url);
    }

    vacancy.Title = VacancyService.CleanTitle(input.Title) ?? vacancy.Title;
    vacancy.CompanyId = companyId ?? vacancy.CompanyId;
    vacancy.RoleId = roleId ?? vacancy.RoleId;
    vacancy.LocationId = locationId ?? vacancy.LocationId;
    vacancy.LanguageId = languageId ?? vacancy.LanguageId;
    vacancy.WorkFormat = workFormat ?? vacancy.WorkFormat;
    vacancy.Salary = salary ?? vacancy.Salary;
    vacancy.Description = VacancyService.BlankToNull(input.Description) ?? vacancy.Description;
    vacancy.JobBoardId = jobBoardId ?? vacancy.JobBoardId;
    if (platformIds is not null)
    {
      vacancy.SetPlatforms(platformIds);
    }

    if (engineIds is not null)
    {
      vacancy.SetEngines(engineIds);
    }

    foreach (var field in cleared)
    {
      Clear(vacancy, field);
    }

    var after = await SnapshotAsync(db, vacancy, cancellationToken);
    await db.SaveChangesAsync(cancellationToken);

    var changes = Enum.GetValues<VacancyField>()
      .Where(field => before[field] != after[field])
      .Select(field => new VacancyFieldChange(field, before[field].Text, after[field].Text))
      .ToList();
    return new VacancyUpdateResult(vacancy.Id, changes, warnings);
  }

  private List<VacancyField> CheckClearFields(VacancyUpdateInput input)
  {
    var cleared = (input.ClearFields ?? []).Distinct().ToList();
    var errors = new Dictionary<string, string>();
    foreach (var field in cleared)
    {
      if (!Enum.IsDefined(field))
      {
        errors[nameof(VacancyUpdateInput.ClearFields)] = localizer["Error.ValueInvalid"];
      }
      else if (field == VacancyField.Url)
      {
        errors[nameof(VacancyUpdateInput.Url)] = localizer["Error.UrlCannotBeCleared"];
      }
      else if (IsSet(input, field))
      {
        errors[field.ToString()] = localizer["Error.SetAndCleared", field];
      }
    }

    if (errors.Count > 0)
    {
      throw new ValidationFailedException(errors);
    }

    return cleared;
  }

  private static bool IsSet(VacancyUpdateInput input, VacancyField field)
  {
    return field switch
    {
      VacancyField.Title => HasText(input.Title),
      VacancyField.Company => HasText(input.CompanyName) || HasText(input.CompanyWebsite),
      VacancyField.Role => HasText(input.Role),
      VacancyField.Location => HasText(input.Location),
      VacancyField.WorkFormat => input.WorkFormat is not (null or Domain.Tracks.WorkFormat.None),
      VacancyField.Language => HasText(input.Language),
      VacancyField.Salary => input.SalaryMin is not null || input.SalaryMax is not null || HasText(input.SalaryCurrency),
      VacancyField.Description => HasText(input.Description),
      VacancyField.JobBoard => HasText(input.JobBoard),
      VacancyField.Platforms => input.Platforms?.Any(HasText) == true,
      VacancyField.Engines => input.Engines?.Any(HasText) == true,
      _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };
  }

  private static bool HasText(string? value)
  {
    return !string.IsNullOrWhiteSpace(value);
  }

  private async Task<string?> CheckNewUrlAsync(
    IKarajobDbContext db,
    Guid vacancyId,
    string? value,
    CancellationToken cancellationToken)
  {
    if (VacancyService.BlankToNull(value) is not { } raw) return null;

    var url = NormalizeUrl(raw);
    if (await db.Vacancies.AnyAsync(v => v.Id != vacancyId && v.Url == url, cancellationToken))
    {
      throw new ValidationFailedException(new Dictionary<string, string>
      {
        [nameof(VacancyUpdateInput.Url)] = localizer["Error.UrlExists"],
      });
    }

    return url;
  }

  private async Task CheckNewRoleAsync(IKarajobDbContext db, Vacancy vacancy, Guid? roleId, CancellationToken cancellationToken)
  {
    if (roleId is null || roleId == vacancy.RoleId) return;

    var trackIds = vacancy.Matches.Select(m => m.TrackId).ToList();
    if (await vacancies.FindTracksErrorAsync(db, trackIds, vacancy, roleId, cancellationToken) is { } error)
    {
      throw new ValidationFailedException(new Dictionary<string, string> { [nameof(VacancyUpdateInput.Role)] = error });
    }
  }

  private async Task<Guid?> FindJobBoardAsync(
    IKarajobDbContext db,
    string? value,
    List<string> warnings,
    CancellationToken cancellationToken)
  {
    if (VacancyService.BlankToNull(value) is not { } name) return null;

    var normalized = Normalize.Alias(name);
    var id = await db.JobBoards.Where(b => b.NormalizedName == normalized).Select(b => (Guid?)b.Id).FirstOrDefaultAsync(cancellationToken);
    if (id is null)
    {
      var known = await db.JobBoards.OrderBy(b => b.Name).Select(b => b.Name).ToListAsync(cancellationToken);
      warnings.Add(localizer["Warning.UnknownJobBoard", name, string.Join(", ", known)]);
    }

    return id;
  }

  private async Task<List<Guid>?> FindCatalogListAsync<T>(
    IQueryable<T> entries,
    IReadOnlyList<string>? values,
    string warningKey,
    List<string> warnings,
    CancellationToken cancellationToken)
    where T : CatalogEntry
  {
    var names = (values ?? []).Where(HasText).Select(v => v.Trim()).ToList();
    if (names.Count == 0) return null;

    var known = await entries.AsNoTracking().OrderBy(e => e.Name).ToListAsync(cancellationToken);
    var ids = new List<Guid>();
    var unknown = new List<string>();
    foreach (var name in names)
    {
      var normalized = Normalize.Alias(name);
      if (known.FirstOrDefault(e => e.NormalizedName == normalized) is { } entry)
      {
        ids.Add(entry.Id);
      }
      else
      {
        unknown.Add(name);
      }
    }

    if (unknown.Count == 0) return ids;

    warnings.Add(localizer[warningKey, string.Join(", ", unknown), string.Join(", ", known.Select(e => e.Name))]);
    return null;
  }

  private static void Clear(Vacancy vacancy, VacancyField field)
  {
    switch (field)
    {
      case VacancyField.Title:
        vacancy.Title = null;
        break;
      case VacancyField.Company:
        vacancy.CompanyId = null;
        break;
      case VacancyField.Role:
        vacancy.RoleId = null;
        break;
      case VacancyField.Location:
        vacancy.LocationId = null;
        break;
      case VacancyField.WorkFormat:
        vacancy.WorkFormat = null;
        break;
      case VacancyField.Language:
        vacancy.LanguageId = null;
        break;
      case VacancyField.Salary:
        vacancy.Salary = null;
        break;
      case VacancyField.Description:
        vacancy.Description = null;
        break;
      case VacancyField.JobBoard:
        vacancy.JobBoardId = null;
        break;
      case VacancyField.Platforms:
        vacancy.SetPlatforms([]);
        break;
      case VacancyField.Engines:
        vacancy.SetEngines([]);
        break;
      default:
        throw new ArgumentOutOfRangeException(nameof(field), field, null);
    }
  }

  private static async Task<Dictionary<VacancyField, FieldSnapshot>> SnapshotAsync(
    IKarajobDbContext db,
    Vacancy vacancy,
    CancellationToken cancellationToken)
  {
    var company = await db.Companies.Where(c => c.Id == vacancy.CompanyId).Select(c => c.Name).FirstOrDefaultAsync(cancellationToken);
    var role = await db.Roles.Where(r => r.Id == vacancy.RoleId).Select(r => r.Name).FirstOrDefaultAsync(cancellationToken);
    var location = await db.Locations.Where(l => l.Id == vacancy.LocationId).Select(l => l.Name).FirstOrDefaultAsync(cancellationToken);
    var language = await db.Languages.Where(l => l.Id == vacancy.LanguageId).Select(l => l.Name).FirstOrDefaultAsync(cancellationToken);
    var jobBoard = await db.JobBoards.Where(b => b.Id == vacancy.JobBoardId).Select(b => b.Name).FirstOrDefaultAsync(cancellationToken);
    var platformIds = vacancy.Platforms.Select(p => p.PlatformId).ToList();
    var platforms = await db.Platforms.Where(p => platformIds.Contains(p.Id)).OrderBy(p => p.Name).Select(p => p.Name)
      .ToListAsync(cancellationToken);
    var engineIds = vacancy.Engines.Select(e => e.EngineId).ToList();
    var engines = await db.Engines.Where(e => engineIds.Contains(e.Id)).OrderBy(e => e.Name).Select(e => e.Name)
      .ToListAsync(cancellationToken);

    return new Dictionary<VacancyField, FieldSnapshot>
    {
      [VacancyField.Url] = new(vacancy.Url),
      [VacancyField.Title] = new(vacancy.Title),
      // Company names are not unique, so the id tells two namesakes apart.
      [VacancyField.Company] = new(company, vacancy.CompanyId),
      [VacancyField.Role] = new(role),
      [VacancyField.Location] = new(location),
      [VacancyField.WorkFormat] = new(vacancy.WorkFormat?.ToString()),
      [VacancyField.Language] = new(language),
      [VacancyField.Salary] = new(FormatSalary(vacancy.Salary)),
      [VacancyField.Description] = new(vacancy.Description),
      [VacancyField.JobBoard] = new(jobBoard),
      [VacancyField.Platforms] = new(JoinNames(platforms)),
      [VacancyField.Engines] = new(JoinNames(engines)),
    };
  }

  private static string? FormatSalary(SalaryRange? salary)
  {
    return salary switch
    {
      null => null,
      { Min: null } => $"≤{salary.Max} {salary.Currency}",
      { Max: null } => $"≥{salary.Min} {salary.Currency}",
      _ => $"{salary.Min}–{salary.Max} {salary.Currency}",
    };
  }

  private static string? JoinNames(List<string> names)
  {
    return names.Count == 0 ? null : string.Join(", ", names);
  }

  private record FieldSnapshot(string? Text, Guid? Id = null);
}
