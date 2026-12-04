using Karajob.Application.Scanning;

namespace Karajob.Tests.Application.Scanning;

public class ScanServiceDescriptionTests : ScanFixture
{
  [Fact]
  public async Task RunAsync_MatchedPostingWithoutDescription_ReadsItAndStoresIt()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer", description: null)]));
    Reader.Returns("gh-1", "Read separately");

    await RunAsync();

    Assert.Equal([("acme", "gh-1")], Reader.Calls);
    Assert.Equal("Read separately", Assert.Single(await LoadVacanciesAsync(OwnerId)).Description);
  }

  [Fact]
  public async Task RunAsync_ReaderReturnsNull_StillCreatesCardWithoutDescription()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer", description: null)]));
    Reader.Returns("gh-1", null);

    await RunAsync();

    Assert.Null(Assert.Single(await LoadVacanciesAsync(OwnerId)).Description);
  }

  [Fact]
  public async Task RunAsync_UnmatchedPostingWithoutDescription_IsNeverRead()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Accountant", description: null)]));

    await RunAsync();

    Assert.Empty(Reader.Calls);
  }

  [Fact]
  public async Task RunAsync_MatchedPostingWithDescription_IsNotRead()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer", description: "Inline")]));

    await RunAsync();

    Assert.Empty(Reader.Calls);
  }

  [Fact]
  public async Task RunAsync_AlreadyKnownPostingWithoutDescription_IsNotRead()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));
    await RunAsync();
    Clock.UtcNow = Now.AddHours(1);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer", description: null)]));

    await RunAsync();

    Assert.Empty(Reader.Calls);
  }
}
