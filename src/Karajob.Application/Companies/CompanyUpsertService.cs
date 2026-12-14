using Karajob.Application.Common;
using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Karajob.Domain.Companies;
using Karajob.Domain.Normalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Companies;

public class CompanyUpsertService(
  CompanyService companies,
  IKarajobDbContextFactory dbContextFactory,
  IStringLocalizer<CompanyMessages> localizer)
{
  public Task<CompanyUpsertResult> UpsertAsync(CompanyUpsertInput input, CancellationToken cancellationToken = default)
  {
    return UpsertAsync(input, true, cancellationToken);
  }

  public Task<CompanyUpsertResult> MatchOrCreateAsync(CompanyUpsertInput input, CancellationToken cancellationToken = default)
  {
    return UpsertAsync(input, false, cancellationToken);
  }

  public async Task<CompanyLookupResult> LookupAsync(CompanyLookupInput input, CancellationToken cancellationToken = default)
  {
    var name = RequireName(input.Name);
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

    var website = NormalizeUrl(input.Website, nameof(CompanyLookupInput.Website), "Error.WebsiteInvalid");
    var websiteDomain = website is null ? null : NormalizeDomain(website, nameof(CompanyLookupInput.Website));
    var boardHosts = await GetBoardHostsAsync(db, cancellationToken);
    if (websiteDomain is not null && JobBoardHosts.Contains(websiteDomain, boardHosts))
    {
      websiteDomain = null;
    }

    var domains = Provided(input.Domains)
      .Select(d => NormalizeDomain(d, nameof(CompanyLookupInput.Domains)))
      .Where(d => !JobBoardHosts.Contains(d, boardHosts))
      .ToList();
    var aliases = Provided(input.Aliases).Select(a => Normalize.Alias(a)).Distinct().ToList();
    var slug = BlankToNull(input.Slug) is { } rawSlug ? NormalizeSlug(rawSlug) : null;
    var existing = await FindAsync(db, slug, name, DistinctWith(domains, websiteDomain), aliases, cancellationToken);
    return existing is null
      ? new CompanyLookupResult(false, null)
      : new CompanyLookupResult(true, await companies.GetProfileAsync(existing.Slug, cancellationToken));
  }

  private async Task<CompanyUpsertResult> UpsertAsync(CompanyUpsertInput input, bool updateExisting, CancellationToken cancellationToken)
  {
    var name = RequireName(input.Name);
    var warnings = new List<string>();
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

    var boardHosts = await GetBoardHostsAsync(db, cancellationToken);

    var website = NormalizeUrl(input.Website, nameof(CompanyUpsertInput.Website), "Error.WebsiteInvalid");
    string? websiteDomain = null;
    if (website is not null)
    {
      websiteDomain = NormalizeDomain(website, nameof(CompanyUpsertInput.Website));
      if (JobBoardHosts.Contains(websiteDomain, boardHosts))
      {
        warnings.Add(localizer["Warning.JobBoardHost", websiteDomain]);
        website = null;
        websiteDomain = null;
      }
    }

    var domains = new List<string>();
    foreach (var raw in Provided(input.Domains))
    {
      var domain = NormalizeDomain(raw, nameof(CompanyUpsertInput.Domains));
      if (JobBoardHosts.Contains(domain, boardHosts))
      {
        warnings.Add(localizer["Warning.JobBoardHost", domain]);
        continue;
      }

      domains.Add(domain);
    }

    var aliases = Provided(input.Aliases).Select(a => Normalize.Alias(a)).Distinct().ToList();
    var slug = BlankToNull(input.Slug) is { } rawSlug ? NormalizeSlug(rawSlug) : null;
    var existing = await FindAsync(db, slug, name, DistinctWith(domains, websiteDomain), aliases, cancellationToken);
    var current = existing is null ? null : await companies.FindBySlugAsync(existing.Slug, cancellationToken);
    var targetId = current?.Id ?? Guid.Empty;
    if (current is not null && slug is not null && current.Slug != slug)
    {
      warnings.Add(localizer["Warning.SlugNotUsed", slug, current.Name, current.Slug]);
    }

    if (current is not null && !updateExisting) return ToResult(current, UpsertOutcome.Unchanged, warnings);

    var takenDomains = await (
        from d in db.CompanyDomains
        join c in db.Companies on d.CompanyId equals c.Id
        where c.Id != targetId
        select new { d.Value, c.Name })
      .ToDictionaryAsync(d => d.Value, d => d.Name, cancellationToken);
    var takenAliases = await (
        from a in db.CompanyAliases
        join c in db.Companies on a.CompanyId equals c.Id
        where c.Id != targetId
        select new { a.Value, c.Name })
      .ToListAsync(cancellationToken);

    foreach (var domain in DistinctWith(domains, websiteDomain).Where(takenDomains.ContainsKey))
    {
      warnings.Add(localizer["Error.DomainTaken", domain, takenDomains[domain]]);
    }

    foreach (var alias in aliases)
    {
      if (takenAliases.FirstOrDefault(a => a.Value == alias) is { } taken)
      {
        warnings.Add(localizer["Error.AliasTaken", alias, taken.Name]);
      }
    }

    domains = domains.Where(d => !takenDomains.ContainsKey(d)).ToList();
    aliases = aliases.Where(a => takenAliases.All(t => t.Value != a)).ToList();
    if (websiteDomain is not null && takenDomains.ContainsKey(websiteDomain))
    {
      website = null;
      websiteDomain = null;
    }

    var locationIds = await ResolveLocationsAsync(db, input.Locations, warnings, cancellationToken);

    var careersUrl = NormalizeUrl(input.CareersUrl, nameof(CompanyUpsertInput.CareersUrl), "Error.CareersUrlInvalid");
    var linkedInUrl = NormalizeUrl(input.LinkedInUrl, Normalize.LinkedInUrl, nameof(CompanyUpsertInput.LinkedInUrl), "Error.LinkedInUrlInvalid");
    var board = AtsBoard.Detect(careersUrl);
    if (board is not null)
    {
      var owner = await db.Companies
        .Where(c => c.Id != targetId && c.AtsProvider == board.Provider && c.AtsBoardSlug == board.Slug)
        .Select(c => c.Name)
        .FirstOrDefaultAsync(cancellationToken);
      if (owner is not null)
      {
        warnings.Add(localizer["Error.AtsBoardTaken", board.Provider, board.Slug, owner]);
        careersUrl = null;
        board = null;
      }
    }

    var isKnownAlias = current is not null && current.Aliases.Contains(Normalize.Alias(name));
    var merged = new CompanyInput(
      current?.Slug ?? slug ?? NormalizeSlug(Normalize.Slugify(name)),
      isKnownAlias ? current!.Name : name,
      website ?? current?.Website,
      BlankToNull(input.Description) ?? current?.Description,
      DistinctWith(domains.Count > 0 ? domains : current?.Domains ?? [], websiteDomain),
      aliases.Count > 0 ? aliases : current?.Aliases ?? [],
      locationIds.Count > 0 ? locationIds : current?.LocationIds ?? [],
      careersUrl ?? current?.CareersUrl,
      board?.Provider ?? current?.AtsProvider,
      board?.Slug ?? current?.AtsBoardSlug,
      board?.Region ?? current?.AtsRegion ?? AtsRegion.Global,
      linkedInUrl ?? current?.LinkedInUrl);

    if (current is null)
    {
      var created = await companies.CreateAsync(merged, true, cancellationToken);
      return ToResult(created, UpsertOutcome.Created, warnings);
    }

    if (IsSame(current, merged)) return ToResult(current, UpsertOutcome.Unchanged, warnings);

    var updated = await companies.UpdateAsync(current.Id, merged, true, cancellationToken);
    return ToResult(updated, UpsertOutcome.Updated, warnings);
  }

  public async Task<CompanyProjectResult> AddProjectAsync(CompanyProjectInput input, CancellationToken cancellationToken = default)
  {
    var company = await companies.FindBySlugAsync(input.CompanySlug, cancellationToken)
      ?? throw Failure(nameof(CompanyProjectInput.CompanySlug), localizer["Error.CompanyNotFound", input.CompanySlug]);
    var name = RequireName(input.Name);
    if (input.Status is { } status && !Enum.IsDefined(status))
    {
      throw Failure(nameof(CompanyProjectInput.Status), localizer["Error.ProjectStatusRequired"]);
    }

    var warnings = new List<string>();
    var engineId = await ResolveEngineAsync(input.Engine, warnings, cancellationToken);
    var url = NormalizeUrl(input.Url, nameof(CompanyProjectInput.Url), "Error.UrlInvalid");
    var genre = BlankToNull(input.Genre);

    var existing = company.Projects.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
    if (existing is null)
    {
      var newStatus = input.Status
        ?? throw Failure(nameof(CompanyProjectInput.Status), localizer["Error.ProjectStatusRequired"]);
      var added = await companies.AddProjectAsync(company.Id, new ProjectInput(name, genre, engineId, newStatus, url), true, cancellationToken);
      return new CompanyProjectResult(added.Id, company.Slug, added.Name, UpsertOutcome.Created, warnings);
    }

    var current = new ProjectInput(existing.Name, existing.Genre, existing.EngineId, existing.Status, existing.Url);
    var merged = new ProjectInput(
      existing.Name,
      genre ?? existing.Genre,
      engineId ?? existing.EngineId,
      input.Status ?? existing.Status,
      url ?? existing.Url);
    if (merged == current)
    {
      return new CompanyProjectResult(existing.Id, company.Slug, existing.Name, UpsertOutcome.Unchanged, warnings);
    }

    await companies.UpdateProjectAsync(existing.Id, merged, true, cancellationToken);
    return new CompanyProjectResult(existing.Id, company.Slug, existing.Name, UpsertOutcome.Updated, warnings);
  }

  private static async Task<List<string>> GetBoardHostsAsync(IKarajobDbContext db, CancellationToken cancellationToken)
  {
    // A board URL may point at an IP or a single-label host, which no company domain can equal.
    return (await db.JobBoards.AsNoTracking().Select(b => b.Url).ToListAsync(cancellationToken))
      .Select(url => new Uri(url))
      .Where(url => url.HostNameType == UriHostNameType.Dns && url.Host.Contains('.'))
      .Select(url => Normalize.Domain(url.Host))
      .ToList();
  }

  private async Task<Company?> FindAsync(
    IKarajobDbContext db,
    string? slug,
    string name,
    IReadOnlyList<string> domains,
    IReadOnlyList<string> aliases,
    CancellationToken cancellationToken)
  {
    // SQLite does not fold case for Cyrillic, so names are compared in memory.
    var all = await db.Companies.AsNoTracking().ToListAsync(cancellationToken);

    if (all.FirstOrDefault(c => c.Slug == slug) is { } bySlug) return bySlug;

    foreach (var domain in domains)
    {
      if (all.FirstOrDefault(c => c.Domains.Any(d => d.Value == domain)) is { } byDomain) return byDomain;
    }

    var nameSlug = Normalize.Slugify(name);
    var names = aliases.Append(Normalize.Alias(name)).ToHashSet();
    var namesakes = all
      .Where(c => c.Slug == nameSlug
        || string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)
        || c.Aliases.Any(a => names.Contains(a.Value)))
      .ToList();

    // No domain matched above, so a namesake with its own domains is a different site.
    var match = namesakes.FirstOrDefault(c => domains.Count == 0 || c.Domains.Count == 0);
    if (match is not null) return match;

    // Only here does a new explicit slug mean "another company": the namesake cannot be told apart by its site.
    if (namesakes.Count == 0 || slug is not null) return null;

    throw Failure(nameof(CompanyUpsertInput.Name), localizer["Error.NamesakeCompany", namesakes[0].Name, namesakes[0].Slug]);
  }

  private string NormalizeSlug(string slug)
  {
    try
    {
      return Normalize.Slug(slug);
    }
    catch (ArgumentException)
    {
      throw Failure(nameof(CompanyUpsertInput.Slug), localizer["Error.SlugInvalid"]);
    }
  }

  private async Task<List<Guid>> ResolveLocationsAsync(
    IKarajobDbContext db,
    IReadOnlyList<string>? names,
    List<string> warnings,
    CancellationToken cancellationToken)
  {
    var locations = await db.Locations.AsNoTracking().ToListAsync(cancellationToken);
    var ids = new List<Guid>();
    foreach (var name in Provided(names))
    {
      var location = locations.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
      if (location is null)
      {
        warnings.Add(localizer["Warning.UnknownLocation", name, string.Join(", ", locations.Select(l => l.Name).Order())]);
        continue;
      }

      ids.Add(location.Id);
    }

    return ids.Distinct().ToList();
  }

  private async Task<Guid?> ResolveEngineAsync(string? name, List<string> warnings, CancellationToken cancellationToken)
  {
    var requested = BlankToNull(name);
    if (requested is null) return null;

    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var engines = await db.Engines.AsNoTracking().ToListAsync(cancellationToken);
    var engine = engines.FirstOrDefault(e => string.Equals(e.Name, requested, StringComparison.OrdinalIgnoreCase));
    if (engine is null)
    {
      warnings.Add(localizer["Warning.UnknownEngine", requested, string.Join(", ", engines.Select(e => e.Name).Order())]);
    }

    return engine?.Id;
  }

  private string RequireName(string name)
  {
    return BlankToNull(name) ?? throw Failure(nameof(CompanyUpsertInput.Name), localizer["Error.NameRequired"]);
  }

  private string? NormalizeUrl(string? value, string field, string errorKey)
  {
    return NormalizeUrl(value, Normalize.WebUrl, field, errorKey);
  }

  private string? NormalizeUrl(string? value, Func<string, string?, string> normalize, string field, string errorKey)
  {
    if (string.IsNullOrWhiteSpace(value)) return null;

    try
    {
      return normalize(value, field);
    }
    catch (ArgumentException)
    {
      throw Failure(field, localizer[errorKey]);
    }
  }

  private string NormalizeDomain(string value, string field)
  {
    try
    {
      return Normalize.Domain(value);
    }
    catch (ArgumentException)
    {
      throw Failure(field, localizer["Error.DomainInvalid", value]);
    }
  }

  private static bool IsSame(CompanyDetails current, CompanyInput merged)
  {
    return current.Name == merged.Name
      && current.Website == merged.Website
      && current.Description == merged.Description
      && current.CareersUrl == merged.CareersUrl
      && current.LinkedInUrl == merged.LinkedInUrl
      && current.AtsProvider == merged.AtsProvider
      && current.AtsBoardSlug == merged.AtsBoardSlug
      && current.AtsRegion == merged.AtsRegion
      && current.Domains.ToHashSet().SetEquals(merged.Domains)
      && current.Aliases.ToHashSet().SetEquals(merged.Aliases)
      && current.LocationIds.ToHashSet().SetEquals(merged.LocationIds);
  }

  private static CompanyUpsertResult ToResult(CompanyDetails company, UpsertOutcome outcome, IReadOnlyList<string> warnings)
  {
    return new CompanyUpsertResult(company.Id, company.Slug, company.Name, outcome, company.NeedsReview, warnings);
  }

  private static IEnumerable<string> Provided(IReadOnlyList<string>? values)
  {
    return (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim());
  }

  private static List<string> DistinctWith(IEnumerable<string> values, string? extra)
  {
    return (extra is null ? values : values.Prepend(extra)).Distinct().ToList();
  }

  private static ValidationFailedException Failure(string field, string message)
  {
    return new ValidationFailedException(new Dictionary<string, string> { [field] = message });
  }

  private static string? BlankToNull(string? value)
  {
    return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
  }
}
