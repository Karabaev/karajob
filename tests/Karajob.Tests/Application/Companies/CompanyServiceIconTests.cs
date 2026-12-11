using Karajob.Application.Companies;
using Karajob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.Companies;

public class CompanyServiceIconTests : CompanyServiceFixture
{
  private const string Website = "https://pixelforge.example/about";
  private const string Favicon = "https://pixelforge.example/favicon.ico";
  private const string DeclaredIcon = "https://cdn.pixelforge.example/theme/icon.png";
  private const string NewWebsite = "https://new-forge.example";
  private const string NewFavicon = "https://new-forge.example/favicon.ico";
  private const string NewIcon = "https://new-forge.example/static/icon.svg";

  [Fact]
  public async Task CreateAsync_WebsiteSet_ReadsIconFromWebsite()
  {
    await Service.CreateAsync(Input(website: Website, domains: ["alpha.com"]));

    Assert.Equal([Website], IconReader.RequestedUrls);
  }

  [Fact]
  public async Task CreateAsync_NoWebsite_ReadsIconFromFirstDomainInOrdinalOrder()
  {
    await Service.CreateAsync(Input(domains: ["zeta.com", "alpha.com"]));

    Assert.Equal(["https://alpha.com"], IconReader.RequestedUrls);
  }

  [Fact]
  public async Task CreateAsync_NoWebsiteAndNoDomains_DoesNotReadAndStoresNoIcon()
  {
    IconReader.Icon = new SiteIcon(DeclaredIcon);

    var created = await Service.CreateAsync(Input());

    Assert.Empty(IconReader.RequestedUrls);
    Assert.Null(created.IconUrl);
    Assert.Null(await StoredIconUrlAsync(created.Id));
  }

  [Fact]
  public async Task CreateAsync_PageDeclaresIcon_StoresIt()
  {
    IconReader.Icon = new SiteIcon(DeclaredIcon);

    var created = await Service.CreateAsync(Input(website: Website));

    Assert.Equal(DeclaredIcon, await StoredIconUrlAsync(created.Id));
  }

  [Fact]
  public async Task CreateAsync_PageDeclaresIcon_ReturnsItInDetails()
  {
    IconReader.Icon = new SiteIcon(DeclaredIcon);

    var created = await Service.CreateAsync(Input(website: Website));

    Assert.Equal(DeclaredIcon, created.IconUrl);
  }

  [Fact]
  public async Task CreateAsync_FirstDomainPageDeclaresIcon_ReturnsItInDetails()
  {
    IconReader.Icon = new SiteIcon(DeclaredIcon);

    var created = await Service.CreateAsync(Input(domains: ["pixelforge.example"]));

    Assert.Equal(DeclaredIcon, created.IconUrl);
  }

  [Fact]
  public async Task CreateAsync_PageDeclaresNoIcon_StoresNullAndShowsFavicon()
  {
    IconReader.Icon = new SiteIcon(null);

    var created = await Service.CreateAsync(Input(website: Website));

    Assert.Equal([Website], IconReader.RequestedUrls);
    Assert.Null(await StoredIconUrlAsync(created.Id));
    Assert.Equal(Favicon, created.IconUrl);
  }

  [Fact]
  public async Task CreateAsync_PageCannotBeRead_SavesCompanyAndShowsFavicon()
  {
    IconReader.Icon = null;

    var created = await Service.CreateAsync(Input(website: Website));

    Assert.Equal([Website], IconReader.RequestedUrls);
    Assert.Null(await StoredIconUrlAsync(created.Id));
    Assert.Equal(Favicon, (await Service.FindBySlugAsync("pixel-forge"))!.IconUrl);
  }

  [Fact]
  public async Task SearchAsync_StoredIcon_ListItemShowsIt()
  {
    IconReader.Icon = new SiteIcon(DeclaredIcon);
    await Service.CreateAsync(Input(website: Website));

    var item = Assert.Single(await Service.SearchAsync(null));

    Assert.Equal(DeclaredIcon, item.IconUrl);
  }

  [Fact]
  public async Task UpdateAsync_WebsiteChanged_ReturnsIconOfNewWebsite()
  {
    var companyId = await CreateWithDeclaredIconAsync();
    IconReader.Icon = new SiteIcon(NewIcon);

    var updated = await Service.UpdateAsync(companyId, Input(website: NewWebsite));

    Assert.Equal(NewWebsite, IconReader.RequestedUrls[^1]);
    Assert.Equal(NewIcon, updated.IconUrl);
  }

  [Fact]
  public async Task UpdateAsync_WebsiteChanged_FindBySlugReturnsIconOfNewWebsite()
  {
    var companyId = await CreateWithDeclaredIconAsync();
    IconReader.Icon = new SiteIcon(NewIcon);

    await Service.UpdateAsync(companyId, Input(website: NewWebsite));

    Assert.Equal(NewIcon, (await Service.FindBySlugAsync("pixel-forge"))!.IconUrl);
  }

  [Fact]
  public async Task UpdateAsync_SameWebsiteWithNewDeclaredIcon_ReplacesStoredIcon()
  {
    var companyId = await CreateWithDeclaredIconAsync();
    IconReader.Icon = new SiteIcon("https://pixelforge.example/new-icon.png");

    var updated = await Service.UpdateAsync(companyId, Input(website: Website));

    Assert.Equal("https://pixelforge.example/new-icon.png", updated.IconUrl);
    Assert.Equal("https://pixelforge.example/new-icon.png", await StoredIconUrlAsync(companyId));
  }

  [Fact]
  public async Task UpdateAsync_PageNoLongerDeclaresIcon_ClearsStoredIcon()
  {
    var companyId = await CreateWithDeclaredIconAsync();
    IconReader.Icon = new SiteIcon(null);

    var updated = await Service.UpdateAsync(companyId, Input(website: Website));

    Assert.Null(await StoredIconUrlAsync(companyId));
    Assert.Equal(Favicon, updated.IconUrl);
  }

  [Fact]
  public async Task UpdateAsync_ReadFailsForSameWebsite_KeepsStoredIcon()
  {
    var companyId = await CreateWithDeclaredIconAsync();
    IconReader.Icon = null;

    var updated = await Service.UpdateAsync(companyId, Input(website: Website, description: "Updated"));

    Assert.Equal("Updated", updated.Description);
    Assert.Equal(DeclaredIcon, updated.IconUrl);
    Assert.Equal(DeclaredIcon, await StoredIconUrlAsync(companyId));
  }

  [Fact]
  public async Task UpdateAsync_ReadFailsForChangedWebsite_ClearsStoredIcon()
  {
    var companyId = await CreateWithDeclaredIconAsync();
    IconReader.Icon = null;

    var updated = await Service.UpdateAsync(companyId, Input(website: NewWebsite));

    Assert.Null(await StoredIconUrlAsync(companyId));
    Assert.Equal(NewFavicon, updated.IconUrl);
    Assert.Equal(NewFavicon, (await Service.FindBySlugAsync("pixel-forge"))!.IconUrl);
  }

  [Fact]
  public async Task UpdateAsync_ReadFailsAndFirstDomainUnchanged_KeepsStoredIcon()
  {
    IconReader.Icon = new SiteIcon(DeclaredIcon);
    var created = await Service.CreateAsync(Input(domains: ["alpha.com"]));
    IconReader.Icon = null;

    var updated = await Service.UpdateAsync(created.Id, Input(domains: ["alpha.com", "zeta.com"]));

    Assert.Equal(DeclaredIcon, updated.IconUrl);
  }

  [Fact]
  public async Task UpdateAsync_ReadFailsAndFirstDomainChanged_ClearsStoredIcon()
  {
    IconReader.Icon = new SiteIcon(DeclaredIcon);
    var created = await Service.CreateAsync(Input(domains: ["zeta.com"]));
    IconReader.Icon = null;

    var updated = await Service.UpdateAsync(created.Id, Input(domains: ["zeta.com", "alpha.com"]));

    Assert.Null(await StoredIconUrlAsync(created.Id));
    Assert.Equal("https://alpha.com/favicon.ico", updated.IconUrl);
  }

  [Fact]
  public async Task UpdateAsync_WebsiteAndDomainsRemoved_ClearsIconWithoutReading()
  {
    var companyId = await CreateWithDeclaredIconAsync();
    IconReader.RequestedUrls.Clear();

    var updated = await Service.UpdateAsync(companyId, Input());

    Assert.Empty(IconReader.RequestedUrls);
    Assert.Null(updated.IconUrl);
    Assert.Null(await StoredIconUrlAsync(companyId));
  }

  private async Task<Guid> CreateWithDeclaredIconAsync()
  {
    IconReader.Icon = new SiteIcon(DeclaredIcon);
    var created = await Service.CreateAsync(Input(website: Website));
    return created.Id;
  }

  private async Task<string?> StoredIconUrlAsync(Guid companyId)
  {
    await using var context = Database.CreateContext(SeedData.OwnerId);
    return (await context.Companies.AsNoTracking().SingleAsync(c => c.Id == companyId)).IconUrl;
  }
}
