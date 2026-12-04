using Karajob.Application.Common;
using Karajob.Application.Resources;
using Karajob.Domain.Normalization;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Companies;

public class CompanyImportService(CompanyService companies, IStringLocalizer<CompanyMessages> localizer)
{
  public async Task<CompanyImportResult> ImportAsync(IReadOnlyList<CompanyImportRow> rows, CancellationToken cancellationToken = default)
  {
    var results = new List<CompanyImportRowResult>(rows.Count);
    for (var i = 0; i < rows.Count; i++)
    {
      results.Add(await ImportRowAsync(i + 1, rows[i], cancellationToken));
    }

    return new CompanyImportResult(results);
  }

  private async Task<CompanyImportRowResult> ImportRowAsync(int rowNumber, CompanyImportRow row, CancellationToken cancellationToken)
  {
    var name = string.IsNullOrWhiteSpace(row.Name) ? null : row.Name.Trim();
    try
    {
      var (outcome, message) = await ImportAsync(row, name, cancellationToken);
      return new CompanyImportRowResult(rowNumber, name, outcome, message);
    }
    catch (ValidationFailedException e)
    {
      return new CompanyImportRowResult(rowNumber, name, CompanyImportOutcome.Failed, e.Message);
    }
  }

  private async Task<(CompanyImportOutcome, string?)> ImportAsync(CompanyImportRow row, string? name, CancellationToken cancellationToken)
  {
    if (name is null)
    {
      throw Failure(nameof(CompanyImportRow.Name), localizer["Error.NameRequired"]);
    }

    var website = Normalized(row.Website, Normalize.WebUrl, nameof(CompanyImportRow.Website), localizer["Error.WebsiteInvalid"]);
    var careersUrl = Normalized(row.CareersUrl, Normalize.WebUrl, nameof(CompanyImportRow.CareersUrl), localizer["Error.CareersUrlInvalid"]);
    var domain = Normalized(website, (w, _) => Normalize.Domain(new Uri(w).Host), nameof(CompanyImportRow.Website), localizer["Error.WebsiteInvalid"]);
    var slug = Normalize.Slugify(name);
    if (slug.Length == 0)
    {
      throw Failure(nameof(CompanyImportRow.Name), localizer["Error.SlugInvalid"]);
    }

    var matchId = await companies.FindMatchAsync(domain, slug, Normalize.Alias(name), cancellationToken);
    if (matchId is not { } id)
    {
      var input = new CompanyInput(slug, name, website, null, domain is null ? [] : [domain], [], [], careersUrl);
      await companies.CreateAsync(input, true, cancellationToken);
      return (CompanyImportOutcome.Created, null);
    }

    if (careersUrl is null) return (CompanyImportOutcome.Unchanged, null);

    var changed = await companies.FillCareersAsync(id, careersUrl, cancellationToken);
    return (changed ? CompanyImportOutcome.Updated : CompanyImportOutcome.Unchanged, null);
  }

  private static string? Normalized(string? value, Func<string, string?, string> normalize, string field, string error)
  {
    if (string.IsNullOrWhiteSpace(value)) return null;

    try
    {
      return normalize(value, null);
    }
    catch (ArgumentException)
    {
      throw Failure(field, error);
    }
  }

  private static ValidationFailedException Failure(string field, string message)
  {
    return new ValidationFailedException(new Dictionary<string, string> { [field] = message });
  }
}
