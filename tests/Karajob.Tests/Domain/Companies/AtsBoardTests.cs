using Karajob.Domain.Companies;

namespace Karajob.Tests.Domain.Companies;

public class AtsBoardTests
{
  [Theory]
  [InlineData("https://boards.greenhouse.io/remedy", AtsProvider.Greenhouse, "remedy")]
  [InlineData("https://boards.eu.greenhouse.io/remedy", AtsProvider.Greenhouse, "remedy")]
  [InlineData("https://job-boards.greenhouse.io/remedy", AtsProvider.Greenhouse, "remedy")]
  [InlineData("https://job-boards.eu.greenhouse.io/remedy", AtsProvider.Greenhouse, "remedy")]
  [InlineData("https://jobs.lever.co/remedy", AtsProvider.Lever, "remedy")]
  [InlineData("https://jobs.eu.lever.co/remedy", AtsProvider.Lever, "remedy")]
  [InlineData("https://jobs.ashbyhq.com/remedy", AtsProvider.Ashby, "remedy")]
  [InlineData("https://apply.workable.com/remedy", AtsProvider.Workable, "remedy")]
  [InlineData("https://careers.smartrecruiters.com/remedy", AtsProvider.SmartRecruiters, "remedy")]
  [InlineData("https://jobs.smartrecruiters.com/remedy", AtsProvider.SmartRecruiters, "remedy")]
  public void Detect_KnownHost_ReturnsProviderAndSlug(string url, AtsProvider provider, string slug)
  {
    var board = AtsBoard.Detect(url);

    Assert.Equal(new AtsBoard(provider, slug), board);
  }

  [Fact]
  public void Detect_GreenhouseEmbedUrl_TakesSlugFromForQuery()
  {
    var board = AtsBoard.Detect("https://boards.greenhouse.io/embed/job_board?for=Remedy");

    Assert.Equal(new AtsBoard(AtsProvider.Greenhouse, "remedy"), board);
  }

  [Theory]
  [InlineData("https://jobs.lever.co/remedy/abc-123")]
  [InlineData("https://jobs.lever.co/remedy/jobs/123")]
  [InlineData("https://jobs.lever.co/remedy/")]
  [InlineData("https://jobs.lever.co/remedy?lever-source=x")]
  [InlineData("https://jobs.lever.co/remedy#openings")]
  public void Detect_ExtraPathQueryFragmentOrTrailingSlash_IgnoresThem(string url)
  {
    var board = AtsBoard.Detect(url);

    Assert.Equal(new AtsBoard(AtsProvider.Lever, "remedy"), board);
  }

  [Theory]
  [InlineData("http://jobs.lever.co/remedy")]
  [InlineData("jobs.lever.co/remedy")]
  [InlineData("https://JOBS.Lever.CO/remedy")]
  [InlineData("https://www.jobs.lever.co/remedy")]
  [InlineData("  https://jobs.lever.co/remedy  ")]
  public void Detect_SchemeHostCaseOrWww_StillDetects(string url)
  {
    var board = AtsBoard.Detect(url);

    Assert.Equal(new AtsBoard(AtsProvider.Lever, "remedy"), board);
  }

  [Theory]
  [InlineData("https://jobs.lever.co/Remedy")]
  [InlineData("https://jobs.lever.co/REMEDY")]
  public void Detect_UppercaseSlug_IsLowercased(string url)
  {
    Assert.Equal("remedy", AtsBoard.Detect(url)!.Slug);
  }

  [Fact]
  public void Detect_EncodedSlug_IsUrlDecoded()
  {
    var board = AtsBoard.Detect("https://jobs.lever.co/remedy%2Egames");

    Assert.Equal(new AtsBoard(AtsProvider.Lever, "remedy.games"), board);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("not a url")]
  [InlineData("https://remedygames.com/careers")]
  [InlineData("https://boards.greenhouse.io/embed/job_app?token=123")]
  [InlineData("https://apply.workable.com/j/ABC123")]
  [InlineData("https://jobs.smartrecruiters.com/oneclick-ui/company/remedy/publication/123")]
  [InlineData("https://greenhouse.io/remedy")]
  [InlineData("https://www.linkedin.com/company/remedy/jobs")]
  [InlineData("https://jobs.lever.co/")]
  [InlineData("https://jobs.lever.co")]
  [InlineData("https://boards.greenhouse.io/")]
  [InlineData("https://boards.greenhouse.io/embed/job_board")]
  [InlineData("https://jobs.lever.co/re%20medy")]
  [InlineData("https://jobs.lever.co/-remedy")]
  public void Detect_NotRecognizable_ReturnsNull(string? url)
  {
    Assert.Null(AtsBoard.Detect(url));
  }

  [Fact]
  public void Ctor_Valid_SetsProviderAndNormalizedSlug()
  {
    var board = new AtsBoard(AtsProvider.Ashby, "  Remedy-Games ");

    Assert.Equal(AtsProvider.Ashby, board.Provider);
    Assert.Equal("remedy-games", board.Slug);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("a b")]
  [InlineData("-a")]
  [InlineData("a/b")]
  public void Ctor_InvalidSlug_Throws(string slug)
  {
    Assert.ThrowsAny<ArgumentException>(() => new AtsBoard(AtsProvider.Lever, slug));
  }

  [Fact]
  public void Ctor_UndefinedProvider_Throws()
  {
    Assert.Throws<ArgumentOutOfRangeException>(() => new AtsBoard((AtsProvider)99, "remedy"));
  }

  [Fact]
  public void Equals_SameProviderAndNormalizedSlug_AreEqual()
  {
    Assert.Equal(new AtsBoard(AtsProvider.Lever, "Remedy"), new AtsBoard(AtsProvider.Lever, "remedy"));
  }

  [Fact]
  public void Equals_DifferentProvider_AreNotEqual()
  {
    Assert.NotEqual(new AtsBoard(AtsProvider.Lever, "remedy"), new AtsBoard(AtsProvider.Ashby, "remedy"));
  }
}
