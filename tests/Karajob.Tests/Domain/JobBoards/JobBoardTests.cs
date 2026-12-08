using Karajob.Domain.Common;
using Karajob.Domain.JobBoards;

namespace Karajob.Tests.Domain.JobBoards;

public class JobBoardTests
{
  [Fact]
  public void Ctor_Valid_SetsFieldsAndGeneratesVersion7Id()
  {
    var board = new JobBoard(" LinkedIn ", "https://www.linkedin.com/jobs");

    Assert.NotEqual(Guid.Empty, board.Id);
    Assert.Equal(7, board.Id.Version);
    Assert.Equal("LinkedIn", board.Name);
    Assert.Null(board.Description);
  }

  [Fact]
  public void Ctor_Always_ComputesNormalizedNameAsAlias()
  {
    var board = new JobBoard("  Head   Hunter ", "https://hh.ru");

    Assert.Equal("head hunter", board.NormalizedName);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Ctor_BlankName_Throws(string name)
  {
    Assert.ThrowsAny<ArgumentException>(() => new JobBoard(name, "https://hh.ru"));
  }

  [Theory]
  [InlineData("")]
  [InlineData("not a url")]
  [InlineData("ftp://hh.ru")]
  public void Ctor_InvalidUrl_Throws(string url)
  {
    Assert.ThrowsAny<ArgumentException>(() => new JobBoard("hh", url));
  }

  [Fact]
  public void Ctor_UrlWithUpperCaseSchemeAndHost_LowercasesThem()
  {
    var board = new JobBoard("hh", "HTTPS://HH.RU/Vacancies");

    Assert.StartsWith("https://hh.ru", board.Url, StringComparison.Ordinal);
  }

  [Fact]
  public void Rename_Valid_UpdatesNameAndNormalizedName()
  {
    var board = new JobBoard("hh", "https://hh.ru");

    board.Rename("  Head Hunter ");

    Assert.Equal("Head Hunter", board.Name);
    Assert.Equal("head hunter", board.NormalizedName);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Rename_Blank_ThrowsAndKeepsName(string name)
  {
    var board = new JobBoard("hh", "https://hh.ru");

    Assert.ThrowsAny<ArgumentException>(() => board.Rename(name));

    Assert.Equal("hh", board.Name);
    Assert.Equal("hh", board.NormalizedName);
  }

  [Fact]
  public void SetUrl_Valid_NormalizesUrl()
  {
    var board = new JobBoard("hh", "https://hh.ru");

    board.SetUrl("HTTPS://Career.HH.ru");

    Assert.StartsWith("https://career.hh.ru", board.Url, StringComparison.Ordinal);
  }

  [Fact]
  public void SetUrl_Invalid_ThrowsAndKeepsUrl()
  {
    var board = new JobBoard("hh", "https://hh.ru");
    var before = board.Url;

    Assert.ThrowsAny<ArgumentException>(() => board.SetUrl("nonsense"));

    Assert.Equal(before, board.Url);
  }

  [Fact]
  public void Ctor_Always_HasNoFeedUrl()
  {
    var board = new JobBoard("hh", "https://hh.ru");

    Assert.Null(board.FeedUrl);
  }

  [Fact]
  public void SetFeedUrl_Valid_LowercasesSchemeAndHostOnly()
  {
    var board = new JobBoard("rgj", "https://remotegamejobs.com");

    board.SetFeedUrl("  HTTPS://RemoteGameJobs.com/Feed/RSS ");

    Assert.Equal("https://remotegamejobs.com/Feed/RSS", board.FeedUrl);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void SetFeedUrl_Blank_ClearsFeedUrl(string? feedUrl)
  {
    var board = new JobBoard("rgj", "https://remotegamejobs.com");
    board.SetFeedUrl("https://remotegamejobs.com/rss");

    board.SetFeedUrl(feedUrl);

    Assert.Null(board.FeedUrl);
  }

  [Theory]
  [InlineData("not a url")]
  [InlineData("/rss")]
  [InlineData("ftp://remotegamejobs.com/rss")]
  public void SetFeedUrl_Invalid_ThrowsAndKeepsFeedUrl(string feedUrl)
  {
    var board = new JobBoard("rgj", "https://remotegamejobs.com");
    board.SetFeedUrl("https://remotegamejobs.com/rss");

    Assert.ThrowsAny<ArgumentException>(() => board.SetFeedUrl(feedUrl));

    Assert.Equal("https://remotegamejobs.com/rss", board.FeedUrl);
  }

  [Fact]
  public void JobBoard_IsSharedReferenceData_NotUserOwned()
  {
    Assert.False(typeof(IUserOwned).IsAssignableFrom(typeof(JobBoard)));
  }
}
