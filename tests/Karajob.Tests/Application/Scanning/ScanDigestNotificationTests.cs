using Karajob.Application.Scanning;

namespace Karajob.Tests.Application.Scanning;

// DB-backed: linking a profile needs the Telegram columns from a migration that is added after these tests.
public class ScanDigestNotificationTests : ScanFixture
{
  private const long OwnerChat = 1001;
  private const long SecondChat = 2002;

  [Fact]
  public async Task RunAsync_LinkedProfileWithAddedCards_SendsOneDigestToItsChat()
  {
    await AddCompanyAsync("acme", "Acme Games", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await LinkTelegramAsync(OwnerId, OwnerChat);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer"), Posting("gh-2", "Unity Engineer")]));

    await RunAsync();

    var message = Assert.Single(Notifier.Sent);
    Assert.Equal(OwnerChat, message.ChatId);
    Assert.Contains("Acme Games", message.Text);
    foreach (var vacancy in await LoadVacanciesAsync(OwnerId))
    {
      Assert.Contains(vacancy.Title!, message.Text);
      Assert.Contains($"https://karajob.example.com/vacancies/{vacancy.Id}", message.Text);
    }
  }

  [Fact]
  public async Task RunAsync_LinkedProfileWithoutAddedCards_SendsNothing()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await LinkTelegramAsync(OwnerId, OwnerChat);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Accountant")]));

    await RunAsync();

    Assert.Empty(Notifier.Sent);
  }

  [Fact]
  public async Task RunAsync_SecondScanWithOnlyKnownPostings_SendsNothingAgain()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await LinkTelegramAsync(OwnerId, OwnerChat);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));
    await RunAsync();

    await RunAsync();

    Assert.Single(Notifier.Sent);
  }

  [Fact]
  public async Task RunAsync_TwoLinkedProfiles_EachGetsOnlyItsOwnCards()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await AddTrackAsync(SecondUserId, ["Unreal"]);
    await LinkTelegramAsync(OwnerId, OwnerChat);
    await LinkTelegramAsync(SecondUserId, SecondChat);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer"), Posting("gh-2", "Unreal Engineer")]));

    await RunAsync();

    Assert.Equal(2, Notifier.Sent.Count);
    var owner = Assert.Single(Notifier.Sent, m => m.ChatId == OwnerChat);
    var second = Assert.Single(Notifier.Sent, m => m.ChatId == SecondChat);
    Assert.Contains("Unity Developer", owner.Text);
    Assert.DoesNotContain("Unreal Engineer", owner.Text);
    Assert.Contains("Unreal Engineer", second.Text);
    Assert.DoesNotContain("Unity Developer", second.Text);
  }

  [Fact]
  public async Task RunAsync_UnlinkedProfile_SendsNothing()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    Assert.Empty(Notifier.Sent);
    Assert.Single(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_NotifierDisabled_SendsNothingButStillAddsCards()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await LinkTelegramAsync(OwnerId, OwnerChat);
    Notifier.IsEnabled = false;
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    Assert.Empty(Notifier.Sent);
    Assert.Single(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_NotifierThrows_ScanDoesNotFail()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await LinkTelegramAsync(OwnerId, OwnerChat);
    Notifier.ThrowOnSend = new InvalidOperationException("telegram is down");
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    var exception = await Record.ExceptionAsync(() => RunAsync());

    Assert.Null(exception);
  }

  [Fact]
  public async Task RunAsync_NotifierThrows_CardsAreSavedAndRunIsLogged()
  {
    await AddCompanyAsync("acme", "Acme", "acme");
    await AddTrackAsync(OwnerId, ["Unity"]);
    await LinkTelegramAsync(OwnerId, OwnerChat);
    Notifier.ThrowOnSend = new InvalidOperationException("telegram is down");
    Greenhouse.Returns("acme", AtsBoardResult.Ok([Posting("gh-1", "Unity Developer")]));

    await RunAsync();

    Assert.Single(await LoadVacanciesAsync(OwnerId));
    var run = Assert.Single(await LogFor(OwnerId).ListRecentAsync(10));
    Assert.Equal(1, run.CardsAdded);
  }
}
