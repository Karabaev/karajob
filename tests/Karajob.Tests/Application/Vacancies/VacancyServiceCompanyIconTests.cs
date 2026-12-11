using Karajob.Application.Companies;
using Karajob.Domain.Vacancies;

namespace Karajob.Tests.Application.Vacancies;

public class VacancyServiceCompanyIconTests : VacancyServiceFixture
{
  private const string IconUrl = "https://pixel-forge.example/favicon.ico";
  private const string DeclaredIconUrl = "https://cdn.pixel-forge.example/theme/icon.png";

  [Fact]
  public async Task FindAsync_CompanyWithWebsite_ReturnsSlugAndIconUrlFromWebsiteHost()
  {
    var company = await CreateCompanyWithAsync("pixel-forge", "https://pixel-forge.example/about", ["other.example"]);
    var created = await Service.CreateAsync(Input(companyId: company.Id));

    var found = await Service.FindAsync(created.Id);

    Assert.Equal("pixel-forge", found!.CompanySlug);
    Assert.Equal(IconUrl, found.CompanyIconUrl);
    Assert.Equal(company.IconUrl, found.CompanyIconUrl);
  }

  [Fact]
  public async Task FindAsync_CompanyWithDomainsOnly_ReturnsIconUrlFromFirstDomain()
  {
    var company = await CreateCompanyWithAsync("pixel-forge", null, ["zeta.example", "alpha.example"]);
    var created = await Service.CreateAsync(Input(companyId: company.Id));

    var found = await Service.FindAsync(created.Id);

    Assert.Equal("https://alpha.example/favicon.ico", found!.CompanyIconUrl);
  }

  [Fact]
  public async Task FindAsync_CompanyWithoutWebsiteAndDomains_ReturnsSlugAndNullIconUrl()
  {
    var company = await CreateCompanyWithAsync("pixel-forge", null, []);
    var created = await Service.CreateAsync(Input(companyId: company.Id));

    var found = await Service.FindAsync(created.Id);

    Assert.Equal("pixel-forge", found!.CompanySlug);
    Assert.Null(found.CompanyIconUrl);
  }

  [Fact]
  public async Task FindAsync_NoCompany_ReturnsNullSlugAndIconUrl()
  {
    var created = await Service.CreateAsync(Input());

    var found = await Service.FindAsync(created.Id);

    Assert.Null(found!.CompanySlug);
    Assert.Null(found.CompanyIconUrl);
  }

  [Fact]
  public async Task CreateAsync_WithCompany_ResultCarriesSlugAndIconUrl()
  {
    var company = await CreateCompanyWithAsync("pixel-forge", "https://pixel-forge.example", []);

    var created = await Service.CreateAsync(Input(companyId: company.Id));

    Assert.Equal("pixel-forge", created.CompanySlug);
    Assert.Equal(IconUrl, created.CompanyIconUrl);
  }

  [Fact]
  public async Task UpdateAsync_CompanyChanged_ResultCarriesNewSlugAndIconUrl()
  {
    var first = await CreateCompanyWithAsync("pixel-forge", "https://pixel-forge.example", []);
    var second = await CreateCompanyWithAsync("acme", "https://acme.example", []);
    var created = await Service.CreateAsync(Input(companyId: first.Id));

    var updated = await Service.UpdateAsync(created.Id, Input(companyId: second.Id));

    Assert.Equal("acme", updated.CompanySlug);
    Assert.Equal("https://acme.example/favicon.ico", updated.CompanyIconUrl);
  }

  [Fact]
  public async Task ListAsync_CompanyWithWebsite_FillsCompanyIconUrl()
  {
    var company = await CreateCompanyWithAsync("pixel-forge", "https://pixel-forge.example", []);
    await Service.CreateAsync(Input(companyId: company.Id));

    var item = Assert.Single(await Service.ListAsync(VacancyStage.Inbox));

    Assert.Equal(IconUrl, item.CompanyIconUrl);
  }

  [Fact]
  public async Task ListAsync_CompanyWithDomainOnly_FillsCompanyIconUrlFromDomain()
  {
    var company = await CreateCompanyWithAsync("pixel-forge", null, ["pixel-forge.example"]);
    await Service.CreateAsync(Input(companyId: company.Id));

    var item = Assert.Single(await Service.ListAsync(VacancyStage.Inbox));

    Assert.Equal(IconUrl, item.CompanyIconUrl);
  }

  [Fact]
  public async Task ListAsync_SeveralCompanies_EachItemGetsItsOwnIconUrl()
  {
    var first = await CreateCompanyWithAsync("pixel-forge", "https://pixel-forge.example", []);
    var second = await CreateCompanyWithAsync("acme", null, ["acme.example"]);
    var firstVacancy = await Service.CreateAsync(Input("https://example.com/jobs/1", companyId: first.Id));
    var secondVacancy = await Service.CreateAsync(Input("https://example.com/jobs/2", companyId: second.Id));

    var items = await Service.ListAsync(VacancyStage.Inbox);

    Assert.Equal(IconUrl, items.Single(i => i.Id == firstVacancy.Id).CompanyIconUrl);
    Assert.Equal("https://acme.example/favicon.ico", items.Single(i => i.Id == secondVacancy.Id).CompanyIconUrl);
  }

  [Fact]
  public async Task ListAsync_NoCompany_HasNullCompanyIconUrl()
  {
    await Service.CreateAsync(Input());

    var item = Assert.Single(await Service.ListAsync(VacancyStage.Inbox));

    Assert.Null(item.CompanyIconUrl);
  }

  [Fact]
  public async Task ListAsync_CompanyWithoutWebsiteAndDomains_HasNullCompanyIconUrl()
  {
    var company = await CreateCompanyWithAsync("pixel-forge", null, []);
    await Service.CreateAsync(Input(companyId: company.Id));

    var item = Assert.Single(await Service.ListAsync(VacancyStage.Inbox));

    Assert.Null(item.CompanyIconUrl);
  }

  [Fact]
  public async Task GetBoardAsync_CompanyWithWebsite_FillsCompanyIconUrl()
  {
    var company = await CreateCompanyWithAsync("pixel-forge", "https://pixel-forge.example", []);
    await CreateBoardVacancyAsync(company.Id);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Equal(IconUrl, card.CompanyIconUrl);
  }

  [Fact]
  public async Task GetBoardAsync_NoCompany_HasNullCompanyIconUrl()
  {
    await CreateBoardVacancyAsync(null);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Null(card.CompanyIconUrl);
  }

  [Fact]
  public async Task GetBoardAsync_CompanyWithoutWebsiteAndDomains_HasNullCompanyIconUrl()
  {
    var company = await CreateCompanyWithAsync("pixel-forge", null, []);
    await CreateBoardVacancyAsync(company.Id);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Null(card.CompanyIconUrl);
  }

  [Fact]
  public async Task FindAsync_CompanyWithDeclaredIcon_ReturnsDeclaredIconUrl()
  {
    IconReader.Icon = new SiteIcon(DeclaredIconUrl);
    var company = await CreateCompanyWithAsync("pixel-forge", "https://pixel-forge.example", []);
    var created = await Service.CreateAsync(Input(companyId: company.Id));

    var found = await Service.FindAsync(created.Id);

    Assert.Equal(DeclaredIconUrl, found!.CompanyIconUrl);
  }

  [Fact]
  public async Task ListAsync_CompanyWithDeclaredIcon_FillsDeclaredIconUrl()
  {
    IconReader.Icon = new SiteIcon(DeclaredIconUrl);
    var company = await CreateCompanyWithAsync("pixel-forge", "https://pixel-forge.example", []);
    await Service.CreateAsync(Input(companyId: company.Id));

    var item = Assert.Single(await Service.ListAsync(VacancyStage.Inbox));

    Assert.Equal(DeclaredIconUrl, item.CompanyIconUrl);
  }

  [Fact]
  public async Task GetBoardAsync_CompanyWithDeclaredIcon_FillsDeclaredIconUrl()
  {
    IconReader.Icon = new SiteIcon(DeclaredIconUrl);
    var company = await CreateCompanyWithAsync("pixel-forge", "https://pixel-forge.example", []);
    await CreateBoardVacancyAsync(company.Id);

    var card = Assert.Single((await Service.GetBoardAsync(null)).Cards);

    Assert.Equal(DeclaredIconUrl, card.CompanyIconUrl);
  }

  private Task<CompanyDetails> CreateCompanyWithAsync(string slug, string? website, IReadOnlyList<string> domains)
  {
    return Companies.CreateAsync(new CompanyInput(slug, slug, website, null, domains, [], []));
  }

  private async Task CreateBoardVacancyAsync(Guid? companyId)
  {
    var trackId = await CreateTrackAsync();
    var vacancy = await Service.CreateAsync(Input(companyId: companyId, trackIds: [trackId]));
    await Service.MoveToBoardAsync(vacancy.Id, [trackId]);
  }
}
