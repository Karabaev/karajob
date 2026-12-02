using System.Globalization;
using System.Text.Json.Serialization;
using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class WorkableClient(HttpClient http, ILogger<WorkableClient> logger) : AtsClientBase(http, logger)
{
  public override AtsProvider Provider => AtsProvider.Workable;

  protected override async Task<IReadOnlyList<AtsPosting>> FetchAsync(AtsBoard board, CancellationToken cancellationToken)
  {
    var url = $"https://apply.workable.com/api/v1/widget/accounts/{Escape(board.Slug)}?details=true";
    var response = await GetJsonAsync<AccountResponse>(url, cancellationToken);

    return (response.Jobs ?? [])
      .Select(j => Posting(
        j.Shortcode,
        j.Title,
        j.Url,
        JoinLocation(j.City, j.State, j.Country),
        j.Telecommuting == true,
        HtmlToMarkdown.Convert(j.Description),
        ParseDate(j.PublishedOn)))
      .OfType<AtsPosting>()
      .ToList();
  }

  private static DateTime? ParseDate(string? value)
  {
    if (!DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return null;

    return DateTime.SpecifyKind(date, DateTimeKind.Utc);
  }

  private record AccountResponse(List<Job>? Jobs);

  private record Job(
    string? Shortcode,
    string? Title,
    string? Url,
    string? City,
    string? State,
    string? Country,
    bool? Telecommuting,
    string? Description,
    [property: JsonPropertyName("published_on")] string? PublishedOn);
}
