using Karajob.Domain.Tracks;

namespace Karajob.Tests.Domain.Tracks;

public class TitleFilterTests
{
  private static readonly string[] None = [];

  [Theory]
  [InlineData("Senior Unity Developer", "unity")]
  [InlineData("SENIOR UNITY DEVELOPER", "Unity")]
  [InlineData("Senior Unity Developer", "UNITY")]
  public void Matches_KeywordInTitleIgnoringCase_ReturnsTrue(string title, string keyword)
  {
    Assert.True(TitleFilter.Matches(title, [keyword], None));
  }

  [Fact]
  public void Matches_KeywordAbsent_ReturnsFalse()
  {
    Assert.False(TitleFilter.Matches("Senior Unreal Developer", ["Unity"], None));
  }

  [Fact]
  public void Matches_AnyOfSeveralKeywords_ReturnsTrue()
  {
    Assert.True(TitleFilter.Matches("Godot Developer", ["Unity", "Godot"], None));
  }

  [Fact]
  public void Matches_NoKeywordMatches_ReturnsFalse()
  {
    Assert.False(TitleFilter.Matches("Cook", ["Unity", "Godot"], None));
  }

  [Fact]
  public void Matches_EmptyKeywordsAndNoStopWords_ReturnsTrue()
  {
    Assert.True(TitleFilter.Matches("Anything at all", None, None));
  }

  [Fact]
  public void Matches_EmptyKeywordsAndStopWordNotInTitle_ReturnsTrue()
  {
    Assert.True(TitleFilter.Matches("Unity Developer", None, ["Manager"]));
  }

  [Fact]
  public void Matches_EmptyKeywordsAndStopWordInTitle_ReturnsFalse()
  {
    Assert.False(TitleFilter.Matches("Unity Manager", None, ["manager"]));
  }

  [Fact]
  public void Matches_StopWordAndMatchingKeyword_StopWordWins()
  {
    Assert.False(TitleFilter.Matches("Unity Manager", ["Unity"], ["Manager"]));
  }

  [Fact]
  public void Matches_AnyStopWordInTitle_ReturnsFalse()
  {
    Assert.False(TitleFilter.Matches("Unity Intern", ["Unity"], ["Manager", "Intern"]));
  }

  [Fact]
  public void Matches_StopWordsNotInTitle_ReturnsTrue()
  {
    Assert.True(TitleFilter.Matches("Unity Developer", ["Unity"], ["Manager", "Intern"]));
  }

  [Fact]
  public void Matches_PlusTermPartsInOrder_ReturnsTrue()
  {
    Assert.True(TitleFilter.Matches("Unity Lead Engineer", ["Unity + Lead"], None));
  }

  [Fact]
  public void Matches_PlusTermPartsInReverseOrder_ReturnsTrue()
  {
    Assert.True(TitleFilter.Matches("Lead Unity Engineer", ["Unity + Lead"], None));
  }

  [Fact]
  public void Matches_PlusTermWithOnePartMissing_ReturnsFalse()
  {
    Assert.False(TitleFilter.Matches("Unity Engineer", ["Unity + Lead"], None));
  }

  [Fact]
  public void Matches_PlusTermIgnoresCaseAndSpacingAroundPlus()
  {
    Assert.True(TitleFilter.Matches("LEAD unity engineer", ["unity+lead"], None));
  }

  [Fact]
  public void Matches_PlusTermWithThreeParts_RequiresAll()
  {
    Assert.True(TitleFilter.Matches("Senior Lead Unity Developer", ["Unity + Lead + Senior"], None));
    Assert.False(TitleFilter.Matches("Lead Unity Developer", ["Unity + Lead + Senior"], None));
  }

  [Fact]
  public void Matches_MultiWordPart_MustBeContiguous()
  {
    Assert.True(TitleFilter.Matches("Senior Unity Developer", ["Unity Developer"], None));
    Assert.False(TitleFilter.Matches("Unity Senior Developer", ["Unity Developer"], None));
  }

  [Fact]
  public void Matches_LongPartAtWordStart_AllowsOpenEnd()
  {
    Assert.True(TitleFilter.Matches("3D Artists", ["Artist"], None));
  }

  [Theory]
  [InlineData("Community Manager")]
  [InlineData("Opportunity Analyst")]
  public void Matches_LongKeywordInsideWord_ReturnsFalse(string title)
  {
    Assert.False(TitleFilter.Matches(title, ["Unity"], None));
  }

  [Theory]
  [InlineData("Senior Unity Developer")]
  [InlineData("Unity3D Engineer")]
  [InlineData("(Unity) Developer")]
  public void Matches_LongKeywordAtWordStart_ReturnsTrue(string title)
  {
    Assert.True(TitleFilter.Matches(title, ["Unity"], None));
  }

  [Fact]
  public void Matches_LongKeywordWithFailingFirstOccurrence_ChecksEveryOccurrence()
  {
    Assert.True(TitleFilter.Matches("Community Unity Developer", ["Unity"], None));
  }

  [Fact]
  public void Matches_FourPlusCharPrefixOfWord_ReturnsTrue()
  {
    Assert.True(TitleFilter.Matches("Developer", ["Devel"], None));
  }

  [Fact]
  public void Matches_ShortPrefixOfWord_ReturnsFalse()
  {
    Assert.False(TitleFilter.Matches("Developer", ["Dev"], None));
  }

  [Fact]
  public void Matches_SymbolLedKeywordAtTitleStart_ReturnsTrue()
  {
    Assert.True(TitleFilter.Matches(".NET Developer", [".NET"], None));
  }

  [Fact]
  public void Matches_SymbolLedKeywordAfterLetter_ReturnsFalse()
  {
    Assert.False(TitleFilter.Matches("ASP.NET Developer", [".NET"], None));
  }

  [Fact]
  public void Matches_StopWordInsideWord_DoesNotExclude()
  {
    Assert.True(TitleFilter.Matches("Community Manager", ["Manager"], ["Unity"]));
  }

  [Theory]
  [InlineData("QA Engineer", true)]
  [InlineData("Senior QA", true)]
  [InlineData("(QA)", true)]
  [InlineData("Senior QA/Automation", true)]
  [InlineData("qa engineer", true)]
  [InlineData("AQA Lead", false)]
  [InlineData("Qantas Pilot", false)]
  [InlineData("QAnalyst", false)]
  public void Matches_ShortKeyword_MatchesOnlyOnWordBoundaries(string title, bool expected)
  {
    Assert.Equal(expected, TitleFilter.Matches(title, ["QA"], None));
  }

  [Theory]
  [InlineData("Go Developer", true)]
  [InlineData("Backend Engineer (Go)", true)]
  [InlineData("Google Engineer", false)]
  [InlineData("Django Developer", false)]
  public void Matches_GoKeyword_DoesNotMatchInsideWords(string title, bool expected)
  {
    Assert.Equal(expected, TitleFilter.Matches(title, ["Go"], None));
  }

  [Fact]
  public void Matches_ShortKeywordWithFailingFirstOccurrence_ChecksEveryOccurrence()
  {
    Assert.True(TitleFilter.Matches("Golang Go Developer", ["Go"], None));
  }

  [Fact]
  public void Matches_ShortKeywordOnlyInsideWords_ReturnsFalse()
  {
    Assert.False(TitleFilter.Matches("Golang Google Developer", ["Go"], None));
  }

  [Theory]
  [InlineData("C# Developer", true)]
  [InlineData("Senior C#", true)]
  [InlineData("ABC# Developer", false)]
  public void Matches_CSharpKeyword_MatchesWithSymbol(string title, bool expected)
  {
    Assert.Equal(expected, TitleFilter.Matches(title, ["C#"], None));
  }

  [Theory]
  [InlineData("iOS Developer")]
  [InlineData("IOS developer")]
  [InlineData("Senior iOS")]
  public void Matches_IosKeyword_IsCaseInsensitive(string title)
  {
    Assert.True(TitleFilter.Matches(title, ["iOS"], None));
  }

  [Fact]
  public void Matches_ShortPartInsidePlusTerm_UsesWordBoundaries()
  {
    Assert.True(TitleFilter.Matches("Senior QA Lead", ["QA + Lead"], None));
    Assert.False(TitleFilter.Matches("AQA Lead", ["QA + Lead"], None));
  }

  [Fact]
  public void Matches_ShortKeywordWithPadding_IsTrimmedBeforeBoundaryCheck()
  {
    Assert.False(TitleFilter.Matches("AQA Lead", ["  QA  "], None));
    Assert.True(TitleFilter.Matches("QA Lead", ["  QA  "], None));
  }

  [Fact]
  public void Matches_StopWordWithPlus_ExcludesOnlyWhenAllPartsPresent()
  {
    string[] stop = ["Senior + Manager"];

    Assert.False(TitleFilter.Matches("Senior Product Manager", ["Product"], stop));
    Assert.True(TitleFilter.Matches("Junior Product Manager", ["Product"], stop));
    Assert.True(TitleFilter.Matches("Senior Product Owner", ["Product"], stop));
  }

  [Fact]
  public void Matches_ShortStopWord_ExcludesOnlyOnWordBoundaries()
  {
    Assert.False(TitleFilter.Matches("QA Unity Developer", ["Unity"], ["QA"]));
    Assert.True(TitleFilter.Matches("AQA Unity Developer", ["Unity"], ["QA"]));
  }

  [Theory]
  [InlineData("C++ Developer", true)]
  [InlineData("Senior Unreal Engineer (C++)", true)]
  [InlineData("C# Developer", false)]
  [InlineData("ABC++ Tools", false)]
  public void Matches_CppKeyword_KeepsPlusesInsideTheWord(string title, bool expected)
  {
    Assert.Equal(expected, TitleFilter.Matches(title, ["C++"], None));
  }

  [Fact]
  public void Matches_CppPlusOtherPart_RequiresBoth()
  {
    Assert.True(TitleFilter.Matches("Unreal C++ Programmer", ["C++ + Unreal"], None));
    Assert.False(TitleFilter.Matches("C++ Programmer", ["C++ + Unreal"], None));
  }

  [Theory]
  [InlineData("Разработчик Go", true)]
  [InlineData("QA-инженер", true)]
  [InlineData("Ведущий QAинженер", false)]
  public void Matches_ShortKeywordInCyrillicTitle_UsesLetterBoundaries(string title, bool expected)
  {
    Assert.Equal(expected, TitleFilter.Matches(title, ["Go", "QA"], None));
  }

  [Theory]
  [InlineData("C++", "C++")]
  [InlineData("C++ +unreal", "C++ + unreal")]
  [InlineData("Game   Designer", "Game Designer")]
  [InlineData(" unity+lead ", "unity + lead")]
  public void Normalize_Term_CollapsesSpacingAndKeepsCpp(string term, string expected)
  {
    Assert.Equal(expected, TitleFilter.Normalize(term));
  }

  [Fact]
  public void Matches_MalformedKeyword_Throws()
  {
    Assert.Throws<ArgumentException>(() => TitleFilter.Matches("Unity Developer", ["Unity +"], None));
  }

  [Theory]
  [InlineData("Unity Developer", "Unity", true)]
  [InlineData("Unity Developer", "Unreal", false)]
  [InlineData("Lead Unity Engineer", "Unity + Lead", true)]
  [InlineData("Unity Engineer", "Unity + Lead", false)]
  [InlineData("AQA Lead", "QA", false)]
  [InlineData("QA Lead", "QA", true)]
  public void TermMatches_Term_ReturnsExpected(string title, string term, bool expected)
  {
    Assert.Equal(expected, TitleFilter.TermMatches(title, term));
  }

  [Theory]
  [InlineData("Unity +")]
  [InlineData("+ Lead")]
  [InlineData("Unity + + Lead")]
  [InlineData("+")]
  [InlineData("")]
  [InlineData("   ")]
  public void TermMatches_MalformedTerm_Throws(string term)
  {
    Assert.Throws<ArgumentException>(() => TitleFilter.TermMatches("Unity Lead", term));
  }

  [Theory]
  [InlineData("Unity", true)]
  [InlineData("Unity + Lead", true)]
  [InlineData("unity+lead", true)]
  [InlineData("C#", true)]
  [InlineData("C++", true)]
  [InlineData("C++ + Unreal", true)]
  [InlineData("QA", true)]
  [InlineData("Unity Developer", true)]
  [InlineData("", false)]
  [InlineData("   ", false)]
  [InlineData("+", false)]
  [InlineData("Unity +", false)]
  [InlineData("+ Lead", false)]
  [InlineData("Unity + + Lead", false)]
  [InlineData("Unity +   ", false)]
  public void IsValidTerm_Term_ReturnsExpected(string term, bool expected)
  {
    Assert.Equal(expected, TitleFilter.IsValidTerm(term));
  }

  [Fact]
  public void TrackMatchesTitle_UsesTrackKeywordsAndStopWords()
  {
    var track = new Track(Guid.NewGuid(), "Gamedev", Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);
    track.TitleKeywords.Add("Unity + Lead");
    track.TitleStopWords.Add("Manager");

    Assert.True(track.MatchesTitle("Lead Unity Engineer"));
    Assert.False(track.MatchesTitle("Unity Engineer"));
    Assert.False(track.MatchesTitle("Lead Unity Manager"));
  }

  [Fact]
  public void TrackMatchesTitle_NewTrackWithoutLists_MatchesEverything()
  {
    var track = new Track(Guid.NewGuid(), "Gamedev", Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);

    Assert.True(track.MatchesTitle("Whatever"));
  }
}
