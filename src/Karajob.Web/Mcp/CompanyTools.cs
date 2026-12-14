using System.ComponentModel;
using Karajob.Application.Companies;
using Karajob.Domain.Companies;
using ModelContextProtocol.Server;

namespace Karajob.Web.Mcp;

[McpServerToolType]
public class CompanyTools
{
  [McpServerTool(Name = "get_company", ReadOnly = true, UseStructuredContent = true)]
  [Description(
    "Looks up a company in the shared directory without changing anything, matching it the same way upsert_company does (by slug, domain, name or alias). "
    + "exists is false when there is no such company. Otherwise it returns the stored values and projects: "
    + "call it before upsert_company or add_company_project to see what they would replace. "
    + "If the call fails because another company has this name, ask the user whether it is the same one.")]
  public static Task<CompanyLookupResult> GetCompanyAsync(
    CompanyUpsertService service,
    [Description("Company name.")] string name,
    [Description("Slug of the company, if known.")] string? slug = null,
    [Description("The company's own website. Its domain identifies the company.")] string? website = null,
    [Description("The company's other domains, matched like in upsert_company.")] string[]? domains = null,
    [Description("Other names of the company, matched like in upsert_company.")] string[]? aliases = null,
    CancellationToken cancellationToken = default)
  {
    var input = new CompanyLookupInput(name, slug, website, domains, aliases);
    return McpValidation.ReportingValidationAsync(() => service.LookupAsync(input, cancellationToken));
  }

  [McpServerTool(Name = "upsert_company", Destructive = true, Idempotent = true, UseStructuredContent = true)]
  [Description(
    "Finds a company in the shared directory (by slug, domain, name or alias) or creates it. "
    + "Every provided value replaces the stored one, and a provided list replaces the whole list; omitted or empty values stay as they are. "
    + "A company created or changed this way is marked \"needs review\". Read the warnings: they name the values that were not saved. "
    + "If the call fails because another company has this name, ask the user whether it is the same one before retrying.")]
  public static Task<CompanyUpsertResult> UpsertCompanyAsync(
    CompanyUpsertService service,
    [Description("Company name.")] string name,
    [Description("Slug of an existing company to update, or the slug for a new one.")] string? slug = null,
    [Description("The company's own website, never a job board or ATS page. Its domain identifies the company.")] string? website = null,
    string? description = null,
    [Description("The company's own domains.")] string[]? domains = null,
    [Description("Other names of the company.")] string[]? aliases = null,
    [Description("Location names from the directory, for example \"EU\" or \"Serbia\".")] string[]? locations = null,
    [Description("The careers page URL. The scanned ATS board changes only if this URL is an ATS page, otherwise the stored board is kept.")] string? careersUrl = null,
    [Description("The company's LinkedIn page, a linkedin.com URL.")] string? linkedInUrl = null,
    CancellationToken cancellationToken = default)
  {
    var input = new CompanyUpsertInput(name, slug, website, description, domains, aliases, locations, careersUrl, linkedInUrl);
    return McpValidation.ReportingValidationAsync(() => service.UpsertAsync(input, cancellationToken));
  }

  [McpServerTool(Name = "add_company_project", Destructive = true, Idempotent = true, UseStructuredContent = true)]
  [Description(
    "Adds a project (a game or product) to a company. A project with the same name is not duplicated: the provided values replace its own. "
    + "The company is marked \"needs review\". Read the warnings: they name the values that were not saved.")]
  public static Task<CompanyProjectResult> AddCompanyProjectAsync(
    CompanyUpsertService service,
    [Description("Slug of the company, as returned by upsert_company.")] string companySlug,
    [Description("Project name.")] string name,
    [Description("Required for a new project.")] ProjectStatus? status = null,
    [Description("Engine name from the directory, for example \"Unity\".")] string? engine = null,
    string? genre = null,
    [Description("The project's page.")] string? url = null,
    CancellationToken cancellationToken = default)
  {
    var input = new CompanyProjectInput(companySlug, name, status, engine, genre, url);
    return McpValidation.ReportingValidationAsync(() => service.AddProjectAsync(input, cancellationToken));
  }
}
