namespace Karajob.Application.Scanning;

// A failed board is a result, not an exception, so a scan over many boards keeps going.
public record AtsBoardResult(IReadOnlyList<AtsPosting> Postings, AtsFetchError? Error, string? ErrorDetail)
{
  public bool IsSuccess => Error is null;

  public static AtsBoardResult Ok(IReadOnlyList<AtsPosting> postings)
  {
    return new AtsBoardResult(postings, null, null);
  }

  public static AtsBoardResult Failed(AtsFetchError error, string detail)
  {
    return new AtsBoardResult([], error, detail);
  }
}
