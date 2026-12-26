using Bunit;
using Karajob.Application.Companies;
using Karajob.Web.Components.Companies;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Karajob.Tests.Web.Components.Companies;

// A website change holds the save queue until the icon is read, so the gate keeps later saves pending.
public class CompanyPageConcurrencyTests : CompanyWebFixture
{
  private const string BoardUrl = "https://boards.greenhouse.io/shared";

  private readonly TaskCompletionSource _icon = new();

  [Fact]
  public async Task Edit_CompanyChangedElsewhereMeanwhile_KeepsThatChange()
  {
    var id = await CreateAsync();
    var cut = RenderCompanyPage();
    await Service.UpdateAsync(id, Input("pixel-forge", "Pixel Forge") with { Description = "Filled elsewhere", Domains = ["pixelforge.example"] });

    CommitName(cut, "Pixel Forge Studio");

    var saved = await WaitForCompanyAsync(c => c.Name == "Pixel Forge Studio");
    Assert.Equal("Filled elsewhere", saved.Description);
    Assert.Equal(["pixelforge.example"], saved.Domains);
  }

  [Fact]
  public async Task Change_CareersUrlWithTakenBoard_IsSavedWithTheCorrectedBoard()
  {
    await Service.CreateAsync(Input("owner", "Owner") with { CareersUrl = BoardUrl });
    await CreateAsync();
    var cut = RenderCompanyPage();
    cut.Find(".company-careers input").Change(BoardUrl);
    cut.WaitForAssertion(() => Assert.Contains("Owner", cut.Markup));
    Assert.Null((await Service.FindBySlugAsync("pixel-forge"))!.CareersUrl);

    cut.Find(".company-ats-slug input").Change("pixelforge");

    var saved = await WaitForCompanyAsync(c => c.AtsBoardSlug == "pixelforge");
    Assert.Equal(BoardUrl, saved.CareersUrl);
  }

  [Fact]
  public async Task Delete_WhileASaveIsPending_DeletesAfterItAndOpensTheList()
  {
    Context.Render<MudPopoverProvider>();
    var dialogs = Context.Render<MudDialogProvider>();
    var id = await CreateAsync();
    var cut = RenderCompanyPage();
    HoldQueue(cut);

    cut.Find(".company-delete").Click();
    dialogs.WaitForElement(".mud-message-box__yes-button").Click();
    await Task.Delay(100);
    Assert.NotNull(await Service.FindAsync(id));
    _icon.SetResult();

    cut.WaitForAssertion(() => Assert.EndsWith("/companies", Navigation.Uri));
    Assert.Null(await Service.FindAsync(id));
  }

  [Fact]
  public async Task Change_SlugSavedAfterThePageIsLeft_DoesNotNavigateBack()
  {
    await CreateAsync();
    var cut = RenderCompanyPage();
    HoldQueue(cut);
    cut.Find(".company-slug input").Change("forge-studio");
    await Context.DisposeComponentsAsync();
    Navigation.NavigateTo("/inbox");

    _icon.SetResult();

    await WaitForCompanyAsync(c => c.Slug == "forge-studio", "forge-studio");
    await Task.Delay(100);
    Assert.EndsWith("/inbox", Navigation.Uri);
  }

  [Fact]
  public async Task Description_TypedAgainWhileItsSaveIsPending_KeepsTheNewText()
  {
    await CreateAsync();
    var cut = RenderCompanyPage();
    HoldQueue(cut);
    CommitMarkdown(cut, ".company-description", "First");
    cut.Find(".company-description textarea").Input("First and more");

    _icon.SetResult();

    await WaitForCompanyAsync(c => c.Description == "First");
    cut.WaitForElement(".company-saved");
    Assert.Equal("First and more", cut.Find(".company-description textarea").GetAttribute("value"));
  }

  [Fact]
  public async Task BoardSlug_EditedWhileTheCareersUrlIsPending_StaysAsEdited()
  {
    await CreateAsync();
    var cut = RenderCompanyPage();
    HoldQueue(cut);
    cut.Find(".company-careers input").Change("https://boards.greenhouse.io/detected");
    cut.Find(".company-ats-slug input").Change("corrected");

    _icon.SetResult();

    await WaitForCompanyAsync(c => c.AtsBoardSlug == "corrected");
    cut.WaitForElement(".company-saved");
    Assert.Equal("corrected", cut.Find(".company-ats-slug input").GetAttribute("value"));
  }

  [Fact]
  public async Task IncompleteBoard_AfterAnEarlierSave_HidesTheSavedCaption()
  {
    await CreateAsync();
    var cut = RenderCompanyPage();
    CommitName(cut, "Pixel Forge Studio");
    cut.WaitForElement(".company-saved");

    cut.Find(".company-ats-slug input").Change("pixelforge");

    cut.WaitForElement(".company-ats-hint");
    Assert.Empty(cut.FindAll(".company-saved"));
  }

  private NavigationManager Navigation => Context.Services.GetRequiredService<NavigationManager>();

  private async Task<Guid> CreateAsync()
  {
    return (await Service.CreateAsync(Input("pixel-forge", "Pixel Forge"))).Id;
  }

  private void HoldQueue(IRenderedComponent<CompanyPage> cut)
  {
    IconReader.Gate = _icon.Task;
    cut.Find(".company-website input").Change("https://pixelforge.example/");
    cut.WaitForAssertion(() => Assert.NotEmpty(IconReader.RequestedUrls));
  }
}
