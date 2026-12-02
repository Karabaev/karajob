using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Scanning;

public class LeverClient(HttpClient http, ILogger<LeverClient> logger) : AtsClientBase(http, logger)
{
  private const int PageSize = 100;

  public override AtsProvider Provider => AtsProvider.Lever;

  protected override async Task<IReadOnlyList<AtsPosting>> FetchAsync(AtsBoard board, CancellationToken cancellationToken)
  {
    var host = board.Region == AtsRegion.Eu ? "api.eu.lever.co" : "api.lever.co";
    var postings = new List<AtsPosting>();

    for (var page = 0; page < MaxPages; page++)
    {
      var items = await GetJsonAsync<List<LeverPosting>>(
        $"https://{host}/v0/postings/{Escape(board.Slug)}?mode=json&limit={PageSize}&skip={page * PageSize}", cancellationToken);

      postings.AddRange(items.Select(ToPosting).OfType<AtsPosting>());
      if (items.Count < PageSize) return postings;
    }

    LogPageCapReached(board, postings.Count);
    return postings;
  }

  private static AtsPosting? ToPosting(LeverPosting item)
  {
    var location = item.Categories?.Location;
    return Posting(
      item.Id,
      item.Text,
      item.HostedUrl,
      location,
      string.Equals(item.WorkplaceType, "remote", StringComparison.OrdinalIgnoreCase) || MentionsRemote(location),
      BuildDescription(item),
      item.CreatedAt is { } createdAt ? DateTimeOffset.FromUnixTimeMilliseconds(createdAt).UtcDateTime : null);
  }

  private static string? BuildDescription(LeverPosting item)
  {
    var parts = new List<string?> { HtmlToMarkdown.Convert(item.Description) };
    foreach (var list in item.Lists ?? [])
    {
      if (!string.IsNullOrWhiteSpace(list.Text))
      {
        parts.Add($"### {list.Text.Trim()}");
      }

      parts.Add(HtmlToMarkdown.Convert($"<ul>{list.Content}</ul>"));
    }

    parts.Add(HtmlToMarkdown.Convert(item.Additional));

    var text = string.Join("\n\n", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    return text.Length == 0 ? null : text;
  }

  private record LeverPosting(
    string? Id,
    string? Text,
    string? HostedUrl,
    LeverCategories? Categories,
    string? WorkplaceType,
    long? CreatedAt,
    string? Description,
    List<LeverList>? Lists,
    string? Additional);

  private record LeverCategories(string? Location);

  private record LeverList(string? Text, string? Content);
}
