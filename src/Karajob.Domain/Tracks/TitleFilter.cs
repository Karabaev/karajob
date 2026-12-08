using System.Text.RegularExpressions;

namespace Karajob.Domain.Tracks;

public static partial class TitleFilter
{
  private const string PartSeparator = "+";
  private const int MaxWholeWordLength = 3;

  public static bool Matches(string title, IReadOnlyCollection<string> keywords, IReadOnlyCollection<string> stopWords)
  {
    var keywordMatched = keywords.Count == 0 || keywords.Any(k => TermMatches(title, k));
    return keywordMatched && !stopWords.Any(s => TermMatches(title, s));
  }

  public static bool TermMatches(string title, string term)
  {
    if (!IsValidTerm(term)) throw new ArgumentException($"Malformed title filter term '{term}'.", nameof(term));

    return SplitParts(term).All(part => ContainsPhrase(title, part));
  }

  public static bool IsValidTerm(string term)
  {
    return SplitParts(term).All(part => part.Length > 0);
  }

  public static string Normalize(string term)
  {
    return string.Join($" {PartSeparator} ", SplitParts(term).Select(part => Whitespace().Replace(part, " ")));
  }

  private static string[] SplitParts(string term)
  {
    return Separator().Split(term).Select(part => part.Trim()).ToArray();
  }

  // A lone "+" separates parts; a run like "++" belongs to the word, so "C++" stays one part.
  [GeneratedRegex(@"(?<!\+)\+(?!\+)")]
  private static partial Regex Separator();

  [GeneratedRegex(@"\s+")]
  private static partial Regex Whitespace();

  // Short phrases must stand as whole words, so "QA" does not match inside another word.
  public static bool ContainsPhrase(string title, string part)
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
