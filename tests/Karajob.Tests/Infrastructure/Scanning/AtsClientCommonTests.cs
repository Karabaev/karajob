using System.Net;
using Karajob.Application.Scanning;
using Karajob.Domain.Companies;

namespace Karajob.Tests.Infrastructure.Scanning;

public class AtsClientCommonTests
{
  private static AtsBoard BoardFor(AtsProvider provider) => new(provider, "acme");

  [Theory]
  [InlineData(AtsProvider.Greenhouse)]
  [InlineData(AtsProvider.Lever)]
  [InlineData(AtsProvider.Ashby)]
  [InlineData(AtsProvider.Workable)]
  [InlineData(AtsProvider.SmartRecruiters)]
  public async Task FetchPostingsAsync_NotFound_ReturnsNotFoundFailure(AtsProvider provider)
  {
    var client = AtsFixtures.ClientFor(provider, FakeAtsHandler.Status(HttpStatusCode.NotFound));

    var result = await client.FetchPostingsAsync(BoardFor(provider));

    Assert.False(result.IsSuccess);
    Assert.Equal(AtsFetchError.NotFound, result.Error);
    Assert.Empty(result.Postings);
    Assert.False(string.IsNullOrWhiteSpace(result.ErrorDetail));
  }

  [Theory]
  [InlineData(AtsProvider.Greenhouse)]
  [InlineData(AtsProvider.Lever)]
  [InlineData(AtsProvider.Ashby)]
  [InlineData(AtsProvider.Workable)]
  [InlineData(AtsProvider.SmartRecruiters)]
  public async Task FetchPostingsAsync_ServerError_ReturnsHttpErrorFailure(AtsProvider provider)
  {
    var client = AtsFixtures.ClientFor(provider, FakeAtsHandler.Status(HttpStatusCode.InternalServerError));

    var result = await client.FetchPostingsAsync(BoardFor(provider));

    Assert.False(result.IsSuccess);
    Assert.Equal(AtsFetchError.HttpError, result.Error);
    Assert.Empty(result.Postings);
  }

  [Theory]
  [InlineData(AtsProvider.Greenhouse)]
  [InlineData(AtsProvider.Lever)]
  [InlineData(AtsProvider.Ashby)]
  [InlineData(AtsProvider.Workable)]
  [InlineData(AtsProvider.SmartRecruiters)]
  public async Task FetchPostingsAsync_NotJson_ReturnsInvalidResponseFailure(AtsProvider provider)
  {
    var client = AtsFixtures.ClientFor(provider, FakeAtsHandler.Json("not json"));

    var result = await client.FetchPostingsAsync(BoardFor(provider));

    Assert.False(result.IsSuccess);
    Assert.Equal(AtsFetchError.InvalidResponse, result.Error);
    Assert.Empty(result.Postings);
  }

  [Theory]
  [InlineData(AtsProvider.Greenhouse)]
  [InlineData(AtsProvider.Lever)]
  [InlineData(AtsProvider.Ashby)]
  [InlineData(AtsProvider.Workable)]
  [InlineData(AtsProvider.SmartRecruiters)]
  public async Task FetchPostingsAsync_HandlerThrowsHttpRequestException_ReturnsHttpErrorFailure(AtsProvider provider)
  {
    var client = AtsFixtures.ClientFor(provider, FakeAtsHandler.Throws(new HttpRequestException("boom")));

    var result = await client.FetchPostingsAsync(BoardFor(provider));

    Assert.False(result.IsSuccess);
    Assert.Equal(AtsFetchError.HttpError, result.Error);
  }

  [Theory]
  [InlineData(AtsProvider.Greenhouse)]
  [InlineData(AtsProvider.Lever)]
  [InlineData(AtsProvider.Ashby)]
  [InlineData(AtsProvider.Workable)]
  [InlineData(AtsProvider.SmartRecruiters)]
  public async Task FetchPostingsAsync_TimeoutWithoutCallerCancellation_ReturnsTimeoutFailure(AtsProvider provider)
  {
    var client = AtsFixtures.ClientFor(provider, FakeAtsHandler.Throws(new TaskCanceledException("timeout")));

    var result = await client.FetchPostingsAsync(BoardFor(provider), CancellationToken.None);

    Assert.False(result.IsSuccess);
    Assert.Equal(AtsFetchError.Timeout, result.Error);
  }

  [Theory]
  [InlineData(AtsProvider.Greenhouse)]
  [InlineData(AtsProvider.Lever)]
  [InlineData(AtsProvider.Ashby)]
  [InlineData(AtsProvider.Workable)]
  [InlineData(AtsProvider.SmartRecruiters)]
  public async Task FetchPostingsAsync_CallerTokenCancelled_ThrowsOperationCanceled(AtsProvider provider)
  {
    var client = AtsFixtures.ClientFor(provider, AtsFixtures.HandlerFor(provider));
    using var cts = new CancellationTokenSource();
    await cts.CancelAsync();

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.FetchPostingsAsync(BoardFor(provider), cts.Token));
  }

  [Theory]
  [InlineData(AtsProvider.Greenhouse)]
  [InlineData(AtsProvider.Lever)]
  [InlineData(AtsProvider.Ashby)]
  [InlineData(AtsProvider.Workable)]
  [InlineData(AtsProvider.SmartRecruiters)]
  public async Task FetchPostingsAsync_Fixture_ReportsClientProviderAndUtcPublishedDates(AtsProvider provider)
  {
    var client = AtsFixtures.ClientFor(provider, AtsFixtures.HandlerFor(provider));

    var result = await client.FetchPostingsAsync(BoardFor(provider));

    Assert.Equal(provider, client.Provider);
    Assert.True(result.IsSuccess);
    Assert.NotEmpty(result.Postings);
    Assert.All(result.Postings, p =>
    {
      Assert.NotNull(p.PublishedAt);
      Assert.Equal(DateTimeKind.Utc, p.PublishedAt!.Value.Kind);
    });
  }

  [Theory]
  [InlineData(AtsProvider.Greenhouse)]
  [InlineData(AtsProvider.Lever)]
  [InlineData(AtsProvider.Ashby)]
  [InlineData(AtsProvider.Workable)]
  public async Task FetchPostingsAsync_Fixture_DescriptionsAreMarkdownWithoutRawHtml(AtsProvider provider)
  {
    var client = AtsFixtures.ClientFor(provider, AtsFixtures.HandlerFor(provider));

    var result = await client.FetchPostingsAsync(BoardFor(provider));

    Assert.NotEmpty(result.Postings);
    Assert.All(result.Postings, p =>
    {
      Assert.False(string.IsNullOrWhiteSpace(p.Description));
      Assert.DoesNotContain("<p", p.Description!);
      Assert.DoesNotContain("<div", p.Description!);
      Assert.DoesNotContain("<li", p.Description!);
      Assert.DoesNotContain("&lt;", p.Description!);
    });
  }

  [Fact]
  public async Task FetchPostingsAsync_SmartRecruitersFixture_HasNoDescriptions()
  {
    var client = AtsFixtures.ClientFor(AtsProvider.SmartRecruiters, AtsFixtures.HandlerFor(AtsProvider.SmartRecruiters));

    var result = await client.FetchPostingsAsync(BoardFor(AtsProvider.SmartRecruiters));

    Assert.NotEmpty(result.Postings);
    Assert.All(result.Postings, p => Assert.Null(p.Description));
  }
}
