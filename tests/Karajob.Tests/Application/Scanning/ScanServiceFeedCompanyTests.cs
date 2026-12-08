using Karajob.Domain.Companies;

namespace Karajob.Tests.Application.Scanning;

public class ScanServiceFeedCompanyTests : ScanFeedFixture
{
  [Fact]
  public async Task RunAsync_UnknownCompanyOnPage_IsCreatedForReviewAndLinked()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page(companyName: "Gardens", companyWebsite: "https://gardens.dev"));

    await RunAsync();

    var company = Assert.Single(await LoadCompaniesAsync());
    Assert.Equal("Gardens", company.Name);
    Assert.Equal("https://gardens.dev", company.Website);
    Assert.True(company.NeedsReview);
    Assert.Equal(company.Id, Assert.Single(await LoadVacanciesAsync(OwnerId)).CompanyId);
  }

  [Fact]
  public async Task RunAsync_ExistingCompany_IsLinkedAndNotModified()
  {
    var companyId = await AddCompanyAsync("gardens", "Gardens");
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page(companyName: "GARDENS", companyWebsite: "https://gardens.dev"));

    await RunAsync();

    var company = Assert.Single(await LoadCompaniesAsync());
    Assert.Equal("Gardens", company.Name);
    Assert.Null(company.Website);
    Assert.False(company.NeedsReview);
    Assert.Equal(companyId, Assert.Single(await LoadVacanciesAsync(OwnerId)).CompanyId);
  }

  [Fact]
  public async Task RunAsync_NamesakeWithDifferentDomain_CreatesCardsWithoutCompany()
  {
    await AddCompanyWithDomainAsync("gardens", "Gardens", "gardens.com");
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry(), Entry(url: JobUrl + "-2"));
    Pages.Returns(JobUrl, Page(companyName: "Gardens", companyWebsite: "https://gardens.dev"));

    await RunAsync();

    var vacancies = await LoadVacanciesAsync(OwnerId);
    Assert.Equal(2, vacancies.Count);
    Assert.All(vacancies, v => Assert.Null(v.CompanyId));
    Assert.Single(await LoadCompaniesAsync());
  }

  [Fact]
  public async Task RunAsync_InvalidCompanyWebsite_StillCreatesCard()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page(companyWebsite: "not a url"));

    await RunAsync();

    Assert.Single(await LoadVacanciesAsync(OwnerId));
  }

  [Fact]
  public async Task RunAsync_PageWithoutCompanyName_CreatesCardWithoutCompany()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page(companyName: null));

    await RunAsync();

    Assert.Null(Assert.Single(await LoadVacanciesAsync(OwnerId)).CompanyId);
    Assert.Empty(await LoadCompaniesAsync());
  }

  [Fact]
  public async Task RunAsync_TwoProfilesMatchingSameEntry_ShareOneCompany()
  {
    await AddFeedBoardAsync();
    await AddTrackAsync(OwnerId, ["Gameplay"]);
    await AddTrackAsync(SecondUserId, ["Gameplay"]);
    FeedReturns(Entry());
    Pages.Returns(JobUrl, Page());

    await RunAsync();

    var company = Assert.Single(await LoadCompaniesAsync());
    Assert.Equal(company.Id, Assert.Single(await LoadVacanciesAsync(OwnerId)).CompanyId);
    Assert.Equal(company.Id, Assert.Single(await LoadVacanciesAsync(SecondUserId)).CompanyId);
  }

  private async Task AddCompanyWithDomainAsync(string slug, string name, string domain)
  {
    await using var context = Database.CreateContext(OwnerId);
    var company = new Company(slug, name);
    company.AddDomain(domain);
    context.Companies.Add(company);
    await context.SaveChangesAsync();
  }
}
