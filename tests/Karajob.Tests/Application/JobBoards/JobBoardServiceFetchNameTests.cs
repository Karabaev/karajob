using Karajob.Application.Common;
using Karajob.Application.JobBoards;

namespace Karajob.Tests.Application.JobBoards;

public class JobBoardServiceFetchNameTests : JobBoardServiceFixture
{
  [Fact]
  public async Task FetchNameAsync_TitleWithWhitespace_ReturnsTrimmedTitle()
  {
    TitleReader.Title = "  LinkedIn Jobs \n";

    var name = await Service.FetchNameAsync("https://www.linkedin.com/jobs");

    Assert.Equal("LinkedIn Jobs", name);
  }

  [Fact]
  public async Task FetchNameAsync_LongTitle_ReturnsItWithoutTruncation()
  {
    var title = new string('a', 500);
    TitleReader.Title = title;

    var name = await Service.FetchNameAsync("https://www.linkedin.com/jobs");

    Assert.Equal(title, name);
  }

  [Fact]
  public async Task FetchNameAsync_ReaderReturnsNull_ReturnsNull()
  {
    TitleReader.Title = null;

    var name = await Service.FetchNameAsync("https://www.linkedin.com/jobs");

    Assert.Null(name);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task FetchNameAsync_BlankTitle_ReturnsNull(string title)
  {
    TitleReader.Title = title;

    var name = await Service.FetchNameAsync("https://www.linkedin.com/jobs");

    Assert.Null(name);
  }

  [Theory]
  [InlineData("")]
  [InlineData("not a url")]
  [InlineData("ftp://example.com")]
  public async Task FetchNameAsync_InvalidUrl_ThrowsValidationErrorOnUrlAndSkipsReader(string url)
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.FetchNameAsync(url));

    Assert.Contains(nameof(JobBoardInput.Url), exception.Errors.Keys);
    Assert.Empty(TitleReader.RequestedUrls);
  }

  [Fact]
  public async Task FetchNameAsync_UrlNeedsNormalization_ReadsTitleOfNormalizedUrl()
  {
    TitleReader.Title = "HH";

    await Service.FetchNameAsync("HTTPS://HH.RU/");

    var requested = Assert.Single(TitleReader.RequestedUrls);
    Assert.Equal("https://hh.ru/", requested);
  }
}
