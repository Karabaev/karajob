namespace Karajob.Tests.Application.Scanning;

public class ScanFeedDigestNotificationTests : ScanFeedFixture
{
  private const long OwnerChat = 1001;

  [Fact]
  public async Task RunAsync_FeedCardWithCompany_DigestNamesThePageCompany()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    await LinkTelegramAsync(OwnerId, OwnerChat);
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page(companyName: "Gardens Interactive"));

    await RunAsync();

    var message = Assert.Single(Notifier.Sent);
    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Contains("Gardens Interactive", message.Text);
    Assert.DoesNotContain(BoardName, message.Text);
    Assert.Contains("Gameplay Engineer", message.Text);
    Assert.Contains($"https://karajob.example.com/vacancies/{vacancy.Id}", message.Text);
  }

  [Fact]
  public async Task RunAsync_FeedCardWithoutCompany_DigestNamesTheJobBoard()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    await LinkTelegramAsync(OwnerId, OwnerChat);
    FeedReturns(Entry());

    await RunAsync();

    var message = Assert.Single(Notifier.Sent);
    var vacancy = Assert.Single(await LoadVacanciesAsync(OwnerId));
    Assert.Contains(BoardName, message.Text);
    Assert.Contains($"https://karajob.example.com/vacancies/{vacancy.Id}", message.Text);
  }
}
