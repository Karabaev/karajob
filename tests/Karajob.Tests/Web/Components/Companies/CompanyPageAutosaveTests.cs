using Bunit;
using Karajob.Application.Companies;
using Karajob.Web.Components.Companies;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Companies;

public class CompanyPageAutosaveTests : CompanyWebFixture
{
  [Fact]
  public async Task CommitName_PersistsNameAndShowsSavedCaption()
  {
    await CreateAsync();
    var cut = RenderCompanyPage();
    Assert.Empty(cut.FindAll(".company-saved"));

    CommitName(cut, "Pixel Forge Studio");

    await WaitForCompanyAsync(c => c.Name == "Pixel Forge Studio");
    cut.WaitForAssertion(() => Assert.NotNull(cut.Find(".company-header .company-saved")));
  }

  [Fact]
  public async Task CommitName_Blank_ShowsErrorAndStoresNothing()
  {
    await CreateAsync();
    var cut = RenderCompanyPage();

    CommitName(cut, "  ");

    cut.WaitForElement(".company-name .mud-input-error");
    Assert.Equal("Pixel Forge", (await Service.FindBySlugAsync("pixel-forge"))!.Name);
    Assert.Empty(cut.FindAll(".company-saved"));
  }

  [Theory]
  [InlineData(".company-website input", "https://pixelforge.example/about")]
  [InlineData(".company-linkedin input", "https://www.linkedin.com/company/pixel-forge")]
  [InlineData(".company-careers input", "https://pixelforge.example/careers")]
  [InlineData(".company-domains textarea", "pixelforge.example")]
  [InlineData(".company-aliases textarea", "forge studio")]
  public async Task Change_TextField_PersistsWithoutSave(string selector, string value)
  {
    await CreateAsync();
    var cut = RenderCompanyPage();

    cut.Find(selector).Change(value);

    await WaitForCompanyAsync(c => selector switch
    {
      ".company-website input" => c.Website == value,
      ".company-linkedin input" => c.LinkedInUrl == value,
      ".company-careers input" => c.CareersUrl == value,
      ".company-domains textarea" => c.Domains.SequenceEqual([value]),
      _ => c.Aliases.SequenceEqual([value]),
    });
  }

  [Fact]
  public async Task SaveDescription_PersistsWithoutSave()
  {
    await CreateAsync();
    var cut = RenderCompanyPage();

    CommitMarkdown(cut, ".company-description", "We make games");

    await WaitForCompanyAsync(c => c.Description == "We make games");
  }

  [Fact]
  public async Task Change_InvalidWebsite_KeepsItsErrorAndTypedTextWhileLinkedInStillSaves()
  {
    await CreateAsync();
    var cut = RenderCompanyPage();
    cut.Find(".company-website input").Change("not a url");
    cut.WaitForElement(".company-website .mud-input-error");

    cut.Find(".company-linkedin input").Change("https://www.linkedin.com/company/pixel-forge");

    var found = await WaitForCompanyAsync(c => c.LinkedInUrl is not null);
    Assert.Null(found.Website);
    Assert.NotEmpty(cut.FindAll(".company-website .mud-input-error"));
    Assert.Equal("not a url", cut.Find(".company-website input").GetAttribute("value"));
  }

  [Fact]
  public async Task Change_Slug_PersistsNavigatesAndKeepsUnsavedNote()
  {
    await CreateAsync();
    var cut = RenderCompanyPage();
    var navigation = Context.Services.GetRequiredService<NavigationManager>();
    cut.Find(".company-note textarea").Input("unsaved note");

    cut.Find(".company-slug input").Change("forge-studio");

    await WaitForCompanyAsync(c => c.Slug == "forge-studio", "forge-studio");
    cut.WaitForAssertion(() => Assert.EndsWith("/companies/forge-studio", navigation.Uri));
    cut.Render(p => p.Add(c => c.Slug, "forge-studio"));
    cut.WaitForAssertion(() => Assert.Contains("unsaved note", cut.Find(".company-note .markdown-field-preview").TextContent));
    Assert.NotEmpty(cut.FindAll(".company-note .commit-field-save"));
  }

  [Fact]
  public async Task Change_SlugTakenByAnotherCompany_ShowsOtherName()
  {
    await CreateAsync();
    await Service.CreateAsync(Input("taken", "Taken Studio"));
    var cut = RenderCompanyPage();

    cut.Find(".company-slug input").Change("taken");

    cut.WaitForAssertion(() => Assert.Contains("Taken Studio", cut.Markup));
    Assert.NotNull(await Service.FindBySlugAsync("pixel-forge"));
  }

  [Fact]
  public async Task Render_ShowsStoredSlug()
  {
    await CreateAsync();

    var cut = RenderCompanyPage();

    Assert.Equal("pixel-forge", cut.Find(".company-slug input").GetAttribute("value"));
  }

  [Fact]
  public async Task Blur_SlugTakenByAnotherCompany_KeepsErrorAndTypedText()
  {
    await CreateAsync();
    await Service.CreateAsync(Input("taken", "Taken Studio"));
    var cut = RenderCompanyPage();

    cut.Find(".company-slug input").Change("taken");
    cut.WaitForAssertion(() => Assert.Contains("Taken Studio", cut.Find(".company-slug").TextContent));
    cut.Find(".company-slug input").Blur();

    Assert.Contains("Taken Studio", cut.Find(".company-slug").TextContent);
    Assert.NotEmpty(cut.FindAll(".company-slug .mud-input-error"));
    Assert.Equal("taken", cut.Find(".company-slug input").GetAttribute("value"));
    Assert.NotNull(await Service.FindBySlugAsync("pixel-forge"));
  }

  [Theory]
  [InlineData("")]
  [InlineData("!!!")]
  public async Task Blur_InvalidSlug_KeepsErrorUntilCorrected(string slug)
  {
    await CreateAsync();
    var cut = RenderCompanyPage();
    cut.Find(".company-slug input").Change(slug);
    cut.Find(".company-slug input").Blur();
    cut.WaitForElement(".company-slug .mud-input-error");

    cut.Find(".company-slug input").Change("forge-studio");
    cut.Find(".company-slug input").Blur();

    await WaitForCompanyAsync(c => c.Slug == "forge-studio", "forge-studio");
    cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".company-slug .mud-input-error")));
  }

  [Fact]
  public async Task Render_ReviewedCompany_HasNoReviewChipOrButton()
  {
    await CreateAsync();

    var cut = RenderCompanyPage();

    Assert.Empty(cut.FindAll(".company-needs-review"));
    Assert.Empty(cut.FindAll(".company-mark-reviewed"));
  }

  [Fact]
  public async Task MarkReviewed_ClearsChipAndStoredFlag()
  {
    await CreateAsync(needsReview: true);
    var cut = RenderCompanyPage();
    Assert.NotEmpty(cut.FindAll(".company-needs-review"));

    cut.Find(".company-mark-reviewed").Click();

    await WaitForCompanyAsync(c => !c.NeedsReview);
    cut.WaitForAssertion(() =>
    {
      Assert.Empty(cut.FindAll(".company-needs-review"));
      Assert.Empty(cut.FindAll(".company-mark-reviewed"));
    });
  }

  [Fact]
  public async Task CommitName_FlaggedCompany_KeepsNeedsReview()
  {
    await CreateAsync(needsReview: true);
    var cut = RenderCompanyPage();

    CommitName(cut, "Pixel Forge Studio");

    var found = await WaitForCompanyAsync(c => c.Name == "Pixel Forge Studio");
    Assert.True(found.NeedsReview);
    cut.WaitForElement(".company-saved");
    Assert.NotEmpty(cut.FindAll(".company-needs-review"));
  }

  [Fact]
  public async Task Switch_Blacklist_SavesAtOnceAndKeepsStoredNote()
  {
    var company = await CreateAsync();
    await Service.SaveNoteAsync(company.Id, "keep me", false);
    var cut = RenderCompanyPage();
    var toggle = cut.FindComponents<MudSwitch<bool>>().Single(s => s.Instance.Class?.Contains("company-blacklist") == true);

    await cut.InvokeAsync(() => toggle.Instance.ValueChanged.InvokeAsync(true));

    var found = await WaitForCompanyAsync(c => c.IsBlacklisted);
    Assert.Equal("keep me", found.Note);
  }

  [Fact]
  public async Task SaveNote_BlacklistedCompany_PersistsNoteAndKeepsFlag()
  {
    var company = await CreateAsync();
    await Service.SaveNoteAsync(company.Id, "old", true);
    var cut = RenderCompanyPage();

    CommitMarkdown(cut, ".company-note", "new note");

    var found = await WaitForCompanyAsync(c => c.Note == "new note");
    Assert.True(found.IsBlacklisted);
  }

  [Fact]
  public async Task RefreshIcon_Clicked_ReadsWebsiteAndStoresIcon()
  {
    await Service.CreateAsync(Input("pixel-forge", "Pixel Forge") with { Website = "https://pixelforge.example/about" });
    var cut = RenderCompanyPage();
    IconReader.RequestedUrls.Clear();
    IconReader.Icon = new SiteIcon("https://pixelforge.example/new-icon.png");

    cut.Find(".company-refresh-icon").Click();

    await WaitForCompanyAsync(c => c.IconUrl == "https://pixelforge.example/new-icon.png");
    Assert.Equal(["https://pixelforge.example/about"], IconReader.RequestedUrls);
  }

  private Task<CompanyDetails> CreateAsync(bool needsReview = false)
  {
    return Service.CreateAsync(Input("pixel-forge", "Pixel Forge"), needsReview);
  }
}
