using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class SmartRecruitersClient(HttpClient http, ILogger<SmartRecruitersClient> logger) : AtsClientBase(http, logger), IAtsDescriptionReader
{
  private const int PageSize = 100;

  public override AtsProvider Provider => AtsProvider.SmartRecruiters;

  protected override async Task<IReadOnlyList<AtsPosting>> FetchAsync(AtsBoard board, CancellationToken cancellationToken)
  {
    var postings = new List<AtsPosting>();
    var offset = 0;

    for (var page = 0; page < MaxPages; page++)
    {
      var url = $"https://api.smartrecruiters.com/v1/companies/{Escape(board.Slug)}/postings?limit={PageSize}&offset={offset}&status=PUBLIC";
      var response = await GetJsonAsync<ListResponse>(url, cancellationToken);
      var content = response.Content ?? [];
      if (content.Count == 0) return postings;

      postings.AddRange(content.Select(p => Map(p, board.Slug)).OfType<AtsPosting>());
      offset += content.Count;
      if (offset >= response.TotalFound) return postings;
    }

    LogPageCapReached(board, postings.Count);
    return postings;
  }

  public async Task<string?> FetchDescriptionAsync(AtsBoard board, string externalId, CancellationToken cancellationToken = default)
  {
    var url = $"https://api.smartrecruiters.com/v1/companies/{Escape(board.Slug)}/postings/{Escape(externalId)}";

    PostingDetail detail;
    try
    {
      detail = await GetJsonAsync<PostingDetail>(url, cancellationToken);
    }
    catch (AtsFetchException ex)
    {
      logger.LogWarning("{Provider} posting {ExternalId} of {Slug} has no description: {Error} {Detail}", board.Provider, externalId, board.Slug, ex.Error, ex.Message);
      return null;
    }

    var sections = detail.JobAd?.Sections;
    var parts = new[] { sections?.JobDescription, sections?.Qualifications, sections?.AdditionalInformation }
      .Select(ToMarkdown)
      .OfType<string>()
      .ToList();

    return parts.Count == 0 ? null : string.Join("\n\n", parts);
  }

  private static string? ToMarkdown(Section? section)
  {
    var body = HtmlToMarkdown.Convert(section?.Text);
    if (string.IsNullOrWhiteSpace(body)) return null;

    return string.IsNullOrWhiteSpace(section!.Title) ? body : $"## {section.Title.Trim()}\n\n{body}";
  }

  private static AtsPosting? Map(ListItem item, string slug)
  {
    var location = item.Location;
    var fullLocation = location?.FullLocation is { } full
      ? string.Join(", ", full.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0))
      : JoinLocation(location?.City, location?.Region, location?.Country);

    return Posting(
      item.Id,
      item.Name,
      $"https://jobs.smartrecruiters.com/{Escape(item.Company?.Identifier ?? slug)}/{Escape(item.Id ?? "")}",
      fullLocation,
      location?.Remote == true,
      null,
      ToUtc(item.ReleasedDate));
  }

  private record ListResponse(int TotalFound, List<ListItem>? Content);

  private record ListItem(string? Id, string? Name, CompanyRef? Company, ItemLocation? Location, DateTimeOffset? ReleasedDate);

  private record CompanyRef(string? Identifier);

  private record ItemLocation(string? City, string? Region, string? Country, bool? Remote, string? FullLocation);

  private record PostingDetail(JobAd? JobAd);

  private record JobAd(Sections? Sections);

  private record Sections(Section? JobDescription, Section? Qualifications, Section? AdditionalInformation);

  private record Section(string? Title, string? Text);
}
