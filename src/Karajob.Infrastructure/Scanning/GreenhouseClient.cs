using System.Net;
using System.Text.Json.Serialization;
using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class GreenhouseClient(HttpClient http, ILogger<GreenhouseClient> logger) : AtsClientBase(http, logger)
{
  public override AtsProvider Provider => AtsProvider.Greenhouse;

  protected override async Task<IReadOnlyList<AtsPosting>> FetchAsync(AtsBoard board, CancellationToken cancellationToken)
  {
    var response = await GetJsonAsync<JobsResponse>(
      $"https://boards-api.greenhouse.io/v1/boards/{Escape(board.Slug)}/jobs?content=true", cancellationToken);

    return (response.Jobs ?? [])
      .Select(ToPosting)
      .OfType<AtsPosting>()
      .ToList();
  }

  private static AtsPosting? ToPosting(Job job)
  {
    var location = job.Location?.Name;
    return Posting(
      job.Id?.ToString(),
      job.Title,
      job.AbsoluteUrl,
      location,
      MentionsRemote(location),
      HtmlToMarkdown.Convert(job.Content is null ? null : WebUtility.HtmlDecode(job.Content)),
      ToUtc(job.FirstPublished ?? job.UpdatedAt));
  }

  private record JobsResponse(List<Job>? Jobs);

  private record Job(
    long? Id,
    string? Title,
    [property: JsonPropertyName("absolute_url")] string? AbsoluteUrl,
    JobLocation? Location,
    string? Content,
    [property: JsonPropertyName("first_published")] DateTimeOffset? FirstPublished,
    [property: JsonPropertyName("updated_at")] DateTimeOffset? UpdatedAt);

  private record JobLocation(string? Name);
}
