using Karajob.Domain.Companies;

namespace Karajob.Tests.Infrastructure.Scanning;

public class WorkableClientTests
{
  private static readonly AtsBoard Board = new(AtsProvider.Workable, "blueground");

  [Fact]
  public async Task FetchPostingsAsync_Board_RequestsWidgetApiWithDetails()
  {
    var handler = FakeAtsHandler.Json(AtsFixtures.Read(AtsFixtures.WorkableFile));

    await AtsFixtures.Workable(handler).FetchPostingsAsync(Board);

    Assert.Equal(["https://apply.workable.com/api/v1/widget/accounts/blueground?details=true"], handler.Requests);
  }

  [Fact]
  public async Task FetchPostingsAsync_Fixture_MapsShortcodeTitleAndUrl()
  {
    var result = await AtsFixtures.Workable(AtsFixtures.HandlerFor(AtsProvider.Workable)).FetchPostingsAsync(Board);

    Assert.Equal(["F31313C213", "6C6B4B42F5", "DF694D45CA"], result.Postings.Select(p => p.ExternalId));
    Assert.Equal("PitStop Leader (Maintenance Technician)", result.Postings[0].Title);
    Assert.Equal("https://apply.workable.com/j/F31313C213", result.Postings[0].Url);
  }

  [Fact]
  public async Task FetchPostingsAsync_Fixture_JoinsDistinctLocationParts()
  {
    var result = await AtsFixtures.Workable(AtsFixtures.HandlerFor(AtsProvider.Workable)).FetchPostingsAsync(Board);

    Assert.Equal(
      ["Athens, Attica, Greece", "Vienna, Austria", "New York, United States"],
      result.Postings.Select(p => p.Location));
  }

  [Fact]
  public async Task FetchPostingsAsync_Telecommuting_MapsToIsRemote()
  {
    var result = await AtsFixtures.Workable(AtsFixtures.HandlerFor(AtsProvider.Workable)).FetchPostingsAsync(Board);

    Assert.Equal("6C6B4B42F5", Assert.Single(result.Postings, p => p.IsRemote).ExternalId);
  }

  [Fact]
  public async Task FetchPostingsAsync_Description_IsConvertedToMarkdown()
  {
    var result = await AtsFixtures.Workable(AtsFixtures.HandlerFor(AtsProvider.Workable)).FetchPostingsAsync(Board);

    Assert.Contains("Redefining how people live.", result.Postings[0].Description);
  }

  [Fact]
  public async Task FetchPostingsAsync_PublishedOn_IsUtcMidnight()
  {
    var result = await AtsFixtures.Workable(AtsFixtures.HandlerFor(AtsProvider.Workable)).FetchPostingsAsync(Board);

    Assert.Equal(new DateTime(2025, 4, 23, 0, 0, 0, DateTimeKind.Utc), result.Postings[0].PublishedAt);
  }
}
