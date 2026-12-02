namespace Karajob.Domain.Tracks;

public static class TitleFilter
{
  public static bool Matches(string title, IReadOnlyCollection<string> keywords, IReadOnlyCollection<string> stopWords)
  {
    throw new NotImplementedException();
  }

  public static bool TermMatches(string title, string term)
  {
    throw new NotImplementedException();
  }

  public static bool IsValidTerm(string term)
  {
    throw new NotImplementedException();
  }
}
