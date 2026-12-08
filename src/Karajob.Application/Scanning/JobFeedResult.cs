namespace Karajob.Application.Scanning;

// Url is the link exactly as the feed gives it; Description is Markdown; PublishedAt is UTC.
public record JobFeedEntry(string Title, string Url, string? Description, DateTime? PublishedAt);

public record JobFeedResult(IReadOnlyList<JobFeedEntry> Entries, AtsFetchError? Error, string? ErrorDetail)
{
  public bool IsSuccess => Error is null;

  public static JobFeedResult Ok(IReadOnlyList<JobFeedEntry> entries)
  {
    return new JobFeedResult(entries, null, null);
  }

  public static JobFeedResult Failed(AtsFetchError error, string detail)
  {
    return new JobFeedResult([], error, detail);
  }
}
