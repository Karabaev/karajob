namespace Karajob.Domain.Tracks;

public static class TitleFilter
{
  private const char PartSeparator = '+';
  private const int MaxWholeWordLength = 3;

  public static bool Matches(string title, IReadOnlyCollection<string> keywords, IReadOnlyCollection<string> stopWords)
  {
    var keywordMatched = keywords.Count == 0 || keywords.Any(k => TermMatches(title, k));
    return keywordMatched && !stopWords.Any(s => TermMatches(title, s));
  }

  public static bool TermMatches(string title, string term)
  {
    if (!IsValidTerm(term)) throw new ArgumentException($"Malformed title filter term '{term}'.", nameof(term));

    return SplitParts(term).All(part => PartMatches(title, part));
  }

  public static bool IsValidTerm(string term)
  {
    return SplitParts(term).All(part => part.Length > 0);
  }

  public static string Normalize(string term)
  {
    return string.Join($" {PartSeparator} ", SplitParts(term));
  }

  private static string[] SplitParts(string term)
  {
    return term.Split(PartSeparator, StringSplitOptions.TrimEntries);
  }

  private static bool PartMatches(string title, string part)
  {
    if (part.Length > MaxWholeWordLength)
    {
      return title.Contains(part, StringComparison.OrdinalIgnoreCase);
    }

    var index = title.IndexOf(part, StringComparison.OrdinalIgnoreCase);
    while (index >= 0)
    {
      var end = index + part.Length;
      if (IsBoundary(title, index - 1) && IsBoundary(title, end))
      {
        return true;
      }

      index = title.IndexOf(part, index + 1, StringComparison.OrdinalIgnoreCase);
    }

    return false;
  }

  private static bool IsBoundary(string title, int index)
  {
    return index < 0 || index >= title.Length || !char.IsLetterOrDigit(title[index]);
  }
}
