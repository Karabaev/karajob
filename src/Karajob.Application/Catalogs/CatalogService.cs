using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;
using Karajob.Application.Common;
using Karajob.Application.Persistence;
using Karajob.Domain.Catalogs;
using Karajob.Domain.Common;
using Karajob.Domain.Normalization;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Application.Catalogs;

public class CatalogService(IKarajobDbContextFactory dbContextFactory, IStringLocalizer<CatalogMessages> localizer)
{
  public async Task<IReadOnlyList<CatalogListItem>> ListAsync(CatalogKind kind, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var entries = await Entries(db, kind).AsNoTracking().ToListAsync(cancellationToken);
    return entries
      .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
      .Select(ToItem)
      .ToList();
  }

  public async Task<CatalogListItem> CreateAsync(CatalogKind kind, CatalogInput input, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var errors = new Dictionary<string, string>();
    await ValidateNameAsync(db, kind, input.Name, Guid.Empty, errors, cancellationToken);

    string? code = null;
    if (kind is CatalogKind.Language or CatalogKind.Currency)
    {
      code = await ValidateCodeAsync(db, kind, input.Code, errors, cancellationToken);
    }
    else if (kind == CatalogKind.Location)
    {
      code = ValidateCountryCode(input.Code, errors);
    }

    string? iconUrl = null;
    if (kind is CatalogKind.Engine or CatalogKind.Platform)
    {
      iconUrl = ValidateIconUrl(input.IconUrl, errors);
    }

    if (errors.Count > 0)
    {
      throw new ValidationFailedException(errors);
    }

    CatalogEntry entry;
    switch (kind)
    {
      case CatalogKind.Role:
        var role = new Role(input.Name);
        db.Roles.Add(role);
        entry = role;
        break;
      case CatalogKind.Location:
        var location = new Location(input.Name);
        location.SetCountryCode(code);
        db.Locations.Add(location);
        entry = location;
        break;
      case CatalogKind.Language:
        var language = new Language(code!, input.Name);
        db.Languages.Add(language);
        entry = language;
        break;
      case CatalogKind.Platform:
        var platform = new Platform(input.Name);
        platform.SetIconUrl(iconUrl);
        db.Platforms.Add(platform);
        entry = platform;
        break;
      case CatalogKind.Currency:
        var currency = new Currency(code!, input.Name);
        db.Currencies.Add(currency);
        entry = currency;
        break;
      case CatalogKind.Engine:
        var engine = new Engine(input.Name);
        engine.SetIconUrl(iconUrl);
        db.Engines.Add(engine);
        entry = engine;
        break;
      default:
        throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
    }

    await db.SaveChangesAsync(cancellationToken);
    return ToItem(entry);
  }

  public async Task<CatalogListItem> RenameAsync(CatalogKind kind, Guid id, string name, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var entry = await FindAsync(db, kind, id, cancellationToken);

    var errors = new Dictionary<string, string>();
    await ValidateNameAsync(db, kind, name, id, errors, cancellationToken);
    if (errors.Count > 0)
    {
      throw new ValidationFailedException(errors);
    }

    entry.Rename(name);
    await db.SaveChangesAsync(cancellationToken);
    return ToItem(entry);
  }

  public async Task<CatalogListItem> UpdateIconAsync(CatalogKind kind, Guid id, string? iconUrl, CancellationToken cancellationToken = default)
  {
    if (kind is not (CatalogKind.Engine or CatalogKind.Platform))
    {
      throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
    }

    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var entry = await FindAsync(db, kind, id, cancellationToken);

    var errors = new Dictionary<string, string>();
    var normalized = ValidateIconUrl(iconUrl, errors);
    if (errors.Count > 0)
    {
      throw new ValidationFailedException(errors);
    }

    SetIcon(entry, normalized);
    await db.SaveChangesAsync(cancellationToken);
    return ToItem(entry);
  }

  private string? ValidateIconUrl(string? iconUrl, Dictionary<string, string> errors)
  {
    if (string.IsNullOrWhiteSpace(iconUrl)) return null;

    try
    {
      return Normalize.WebUrl(iconUrl);
    }
    catch (ArgumentException)
    {
      errors[nameof(CatalogListItem.IconUrl)] = localizer["Error.IconUrlInvalid"];
      return null;
    }
  }

  private static void SetIcon(CatalogEntry entry, string? iconUrl)
  {
    switch (entry)
    {
      case Engine engine:
        engine.SetIconUrl(iconUrl);
        break;
      case Platform platform:
        platform.SetIconUrl(iconUrl);
        break;
    }
  }

  public async Task<CatalogListItem> UpdateLocationAsync(
    Guid id, string name, string? timeZoneId, string? countryCode, IReadOnlyList<Guid>? parentIds = null, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var location = await db.Locations.FirstOrDefaultAsync(l => l.Id == id, cancellationToken)
      ?? throw new KeyNotFoundException($"{CatalogKind.Location} {id} was not found.");

    var errors = new Dictionary<string, string>();
    await ValidateNameAsync(db, CatalogKind.Location, name, id, errors, cancellationToken);
    if (!IsValidTimeZone(timeZoneId))
    {
      errors[nameof(CatalogListItem.TimeZoneId)] = localizer["Error.TimeZoneInvalid"];
    }

    if (parentIds is not null)
    {
      await ValidateParentsAsync(db, id, parentIds, errors, cancellationToken);
    }

    var code = ValidateCountryCode(countryCode, errors);

    if (errors.Count > 0)
    {
      throw new ValidationFailedException(errors);
    }

    location.Rename(name);
    location.SetTimeZone(timeZoneId);
    location.SetCountryCode(code);
    if (parentIds is not null)
    {
      location.SetParents(parentIds);
    }

    await db.SaveChangesAsync(cancellationToken);
    return ToItem(location);
  }

  public async Task<CatalogListItem> UpdateRoleAsync(Guid id, string name, string? group, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
      ?? throw new KeyNotFoundException($"{CatalogKind.Role} {id} was not found.");

    var errors = new Dictionary<string, string>();
    await ValidateNameAsync(db, CatalogKind.Role, name, id, errors, cancellationToken);
    if (group?.Trim().Length > Role.GroupMaxLength)
    {
      errors[nameof(CatalogListItem.Group)] = localizer["Error.GroupTooLong", Role.GroupMaxLength];
    }

    if (errors.Count > 0)
    {
      throw new ValidationFailedException(errors);
    }

    role.Rename(name);
    role.SetGroup(group);
    await db.SaveChangesAsync(cancellationToken);
    return ToItem(role);
  }

  private static bool IsValidTimeZone(string? timeZoneId)
  {
    if (string.IsNullOrWhiteSpace(timeZoneId)) return true;

    try
    {
      UserTime.NormalizeId(timeZoneId);
      return true;
    }
    catch (ArgumentException)
    {
      return false;
    }
  }

  private string? ValidateCountryCode(string? countryCode, Dictionary<string, string> errors)
  {
    if (string.IsNullOrWhiteSpace(countryCode)) return null;

    try
    {
      return Normalize.CountryCode(countryCode);
    }
    catch (ArgumentException)
    {
      errors[nameof(CatalogInput.Code)] = localizer["Error.CountryCodeInvalid"];
      return null;
    }
  }

  public async Task DeleteAsync(CatalogKind kind, Guid id, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var entry = await FindAsync(db, kind, id, cancellationToken);

    if (await IsReferencedAsync(db, kind, entry, cancellationToken))
    {
      throw new ValidationFailedException(new Dictionary<string, string>
      {
        [string.Empty] = localizer["Error.InUse"],
      });
    }

    switch (entry)
    {
      case Role role:
        db.Roles.Remove(role);
        break;
      case Location location:
        db.Locations.Remove(location);
        break;
      case Language language:
        db.Languages.Remove(language);
        break;
      case Platform platform:
        db.Platforms.Remove(platform);
        break;
      case Currency currency:
        db.Currencies.Remove(currency);
        break;
      case Engine engine:
        db.Engines.Remove(engine);
        break;
      default:
        throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
    }

    await db.SaveChangesAsync(cancellationToken);
  }

  private static IQueryable<CatalogEntry> Entries(IKarajobDbContext db, CatalogKind kind)
  {
    return kind switch
    {
      CatalogKind.Role => db.Roles,
      CatalogKind.Location => db.Locations,
      CatalogKind.Language => db.Languages,
      CatalogKind.Platform => db.Platforms,
      CatalogKind.Currency => db.Currencies,
      CatalogKind.Engine => db.Engines,
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
  }

  private static async Task<CatalogEntry> FindAsync(IKarajobDbContext db, CatalogKind kind, Guid id, CancellationToken cancellationToken)
  {
    return await Entries(db, kind).FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
      ?? throw new KeyNotFoundException($"{kind} {id} was not found.");
  }

  private async Task ValidateNameAsync(
    IKarajobDbContext db,
    CatalogKind kind,
    string name,
    Guid excludedId,
    Dictionary<string, string> errors,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(name))
    {
      errors[nameof(CatalogInput.Name)] = localizer["Error.NameRequired"];
      return;
    }

    var normalized = Normalize.Alias(name);
    if (await Entries(db, kind).AnyAsync(e => e.Id != excludedId && e.NormalizedName == normalized, cancellationToken))
    {
      errors[nameof(CatalogInput.Name)] = localizer["Error.NameExists"];
    }
  }

  private async Task ValidateParentsAsync(
    IKarajobDbContext db,
    Guid id,
    IReadOnlyList<Guid> parentIds,
    Dictionary<string, string> errors,
    CancellationToken cancellationToken)
  {
    var wanted = parentIds.Distinct().ToList();
    if (await db.Locations.CountAsync(l => wanted.Contains(l.Id), cancellationToken) != wanted.Count)
    {
      errors[nameof(CatalogListItem.ParentIds)] = localizer["Error.ParentNotFound"];
      return;
    }

    var hierarchy = new LocationHierarchy(await db.LocationParents.AsNoTracking().ToListAsync(cancellationToken));
    var descendants = hierarchy.DescendantsOf(id);
    if (wanted.Any(parentId => parentId == id || descendants.Contains(parentId)))
    {
      errors[nameof(CatalogListItem.ParentIds)] = localizer["Error.LocationCycle"];
    }
  }

  private async Task<string?> ValidateCodeAsync(
    IKarajobDbContext db,
    CatalogKind kind,
    string? code,
    Dictionary<string, string> errors,
    CancellationToken cancellationToken)
  {
    var isCurrency = kind == CatalogKind.Currency;
    string normalized;
    try
    {
      normalized = isCurrency ? Normalize.CurrencyCode(code!) : Normalize.LanguageCode(code!);
    }
    catch (ArgumentException)
    {
      errors[nameof(CatalogInput.Code)] = isCurrency ? localizer["Error.CurrencyCodeInvalid"] : localizer["Error.LanguageCodeInvalid"];
      return null;
    }

    var exists = isCurrency
      ? await db.Currencies.AnyAsync(c => c.Code == normalized, cancellationToken)
      : await db.Languages.AnyAsync(l => l.Code == normalized, cancellationToken);
    if (exists)
    {
      errors[nameof(CatalogInput.Code)] = localizer["Error.CodeExists"];
    }

    return normalized;
  }

  private static async Task<bool> IsReferencedAsync(IKarajobDbContext db, CatalogKind kind, CatalogEntry entry, CancellationToken cancellationToken)
  {
    var id = entry.Id;
    switch (kind)
    {
      case CatalogKind.Role:
        return await db.Tracks.IgnoreQueryFilters().AnyAsync(h => h.RoleId == id, cancellationToken)
          || await db.TrackRoles.IgnoreQueryFilters().AnyAsync(r => r.RoleId == id, cancellationToken)
          || await db.SearchGoals.IgnoreQueryFilters().AnyAsync(g => g.RoleId == id, cancellationToken)
          || await db.Vacancies.IgnoreQueryFilters().AnyAsync(v => v.RoleId == id, cancellationToken);
      case CatalogKind.Location:
        return await db.TrackLocations.IgnoreQueryFilters().AnyAsync(l => l.LocationId == id, cancellationToken)
          || await db.SearchGoalLocations.IgnoreQueryFilters().AnyAsync(l => l.LocationId == id, cancellationToken)
          || await db.CompanyLocations.AnyAsync(l => l.LocationId == id, cancellationToken)
          || await db.LocationParents.AnyAsync(p => p.ParentId == id, cancellationToken)
          || await db.Vacancies.IgnoreQueryFilters().AnyAsync(v => v.LocationId == id, cancellationToken);
      case CatalogKind.Language:
        return await db.Tracks.IgnoreQueryFilters().AnyAsync(h => h.LanguageId == id, cancellationToken)
          || await db.Vacancies.IgnoreQueryFilters().AnyAsync(v => v.LanguageId == id, cancellationToken)
          || await db.CvDocuments.IgnoreQueryFilters().AnyAsync(d => d.LanguageId == id, cancellationToken);
      case CatalogKind.Platform:
        return await db.TrackPlatforms.IgnoreQueryFilters().AnyAsync(p => p.PlatformId == id, cancellationToken)
          || await db.SearchGoalPlatforms.IgnoreQueryFilters().AnyAsync(p => p.PlatformId == id, cancellationToken)
          || await db.VacancyPlatforms.IgnoreQueryFilters().AnyAsync(p => p.PlatformId == id, cancellationToken);
      case CatalogKind.Currency:
        var code = ((Currency)entry).Code;
        return await db.SearchGoals.IgnoreQueryFilters().AnyAsync(g => g.IncomeCurrency == code, cancellationToken)
          || await db.Vacancies.IgnoreQueryFilters().AnyAsync(v => v.Salary != null && v.Salary.Currency == code, cancellationToken);
      case CatalogKind.Engine:
        return await db.Projects.IgnoreQueryFilters().AnyAsync(p => p.EngineId == id, cancellationToken)
          || await db.TrackEngines.IgnoreQueryFilters().AnyAsync(e => e.EngineId == id, cancellationToken)
          || await db.SearchGoalEngines.IgnoreQueryFilters().AnyAsync(e => e.EngineId == id, cancellationToken)
          || await db.VacancyEngines.IgnoreQueryFilters().AnyAsync(e => e.EngineId == id, cancellationToken);
      default:
        throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
    }
  }

  private static CatalogListItem ToItem(CatalogEntry entry)
  {
    return new CatalogListItem(
      entry.Id,
      entry.Name,
      entry switch
      {
        Language language => language.Code,
        Currency currency => currency.Code,
        Location location => location.CountryCode,
        _ => null,
      },
      (entry as Location)?.TimeZoneId,
      (entry as Location)?.Parents.Select(p => p.ParentId).ToList(),
      entry switch
      {
        Location location => CatalogIcons.CountryFlag(location.CountryCode),
        Language language => CatalogIcons.LanguageFlag(language.Code),
        Engine engine => engine.IconUrl ?? CatalogIcons.Default(CatalogKind.Engine, engine.Name),
        Platform platform => platform.IconUrl ?? CatalogIcons.Default(CatalogKind.Platform, platform.Name),
        _ => null,
      },
      (entry as Role)?.Group);
  }
}
