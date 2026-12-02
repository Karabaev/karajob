using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class AshbyClient(HttpClient http, ILogger<AshbyClient> logger) : AtsClientBase(http, logger)
{
  public override AtsProvider Provider => AtsProvider.Ashby;

  protected override async Task<IReadOnlyList<AtsPosting>> FetchAsync(AtsBoard board, CancellationToken cancellationToken)
  {
    var url = $"https://api.ashbyhq.com/posting-api/job-board/{Escape(board.Slug)}?includeCompensation=true";
    var response = await GetJsonAsync<BoardResponse>(url, cancellationToken);

    return (response.Jobs ?? [])
      .Where(j => j.IsListed != false)
      .Select(j => Posting(
        j.Id,
        j.Title,
        j.JobUrl,
        j.Location,
        j.IsRemote == true || string.Equals(j.WorkplaceType, "Remote", StringComparison.OrdinalIgnoreCase),
        HtmlToMarkdown.Convert(j.DescriptionHtml),
        ToUtc(j.PublishedAt)))
      .OfType<AtsPosting>()
      .ToList();
  }

  private record BoardResponse(List<Job>? Jobs);

  private record Job(
    string? Id,
    string? Title,
    string? JobUrl,
    string? Location,
    bool? IsListed,
    bool? IsRemote,
    string? WorkplaceType,
    string? DescriptionHtml,
    DateTimeOffset? PublishedAt);
}
