using Karajob.Application.Scanning;

namespace Karajob.Tests.Application.Scanning;

public abstract class ScanFeedFixture : ScanFixture
{
  protected const string BoardName = "Remote Game Jobs";
  protected const string BoardUrl = "https://remotegamejobs.com";
  protected const string FeedUrl = "https://remotegamejobs.com/rss";
  protected const string JobUrl = "https://remotegamejobs.com/jobs/gardens-gameplay-engineer-remote-job";
  protected const string FeedTitle = "Gardens is hiring Gameplay Engineer (Remote Job)";

  protected static JobFeedEntry Entry(
    string title = FeedTitle,
    string url = JobUrl,
    string? description = "Feed description",
    DateTime? publishedAt = null)
  {
    return new JobFeedEntry(title, url, description, publishedAt);
  }

  protected static JobPostingPage Page(
    string? title = "Gameplay Engineer",
    string? companyName = "Gardens",
    string? companyWebsite = "https://gardens.dev",
    string? description = "Page description",
    bool isRemote = false)
  {
    return new JobPostingPage(title, companyName, companyWebsite, description, isRemote);
  }

  protected Task<Guid> AddFeedBoardAsync()
  {
    return AddJobBoardAsync(BoardName, BoardUrl, FeedUrl);
  }

  protected void FeedReturns(params JobFeedEntry[] entries)
  {
    Feeds.Returns(FeedUrl, JobFeedResult.Ok(entries));
  }
}
