using Karajob.Application.Common;
using Karajob.Application.Companies;

namespace Karajob.Tests.Application.Companies;

public class CompanyServiceLinkedInTests : CompanyServiceFixture
{
  private const string Link = "https://www.linkedin.com/company/pixel-forge";

  private static CompanyInput LinkedInInput(string? linkedInUrl)
  {
    return Input() with { LinkedInUrl = linkedInUrl };
  }

  [Fact]
  public async Task CreateAsync_LinkedInUrl_PersistsAndReturnsIt()
  {
    var created = await Service.CreateAsync(LinkedInInput("https://WWW.LinkedIn.com/company/PixelForge"));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal("https://www.linkedin.com/company/PixelForge", created.LinkedInUrl);
    Assert.Equal("https://www.linkedin.com/company/PixelForge", found!.LinkedInUrl);
  }

  [Fact]
  public async Task UpdateAsync_LinkedInUrl_PersistsAndReturnsIt()
  {
    var created = await Service.CreateAsync(LinkedInInput(null));

    var updated = await Service.UpdateAsync(created.Id, LinkedInInput(Link));

    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal(Link, updated.LinkedInUrl);
    Assert.Equal(Link, found!.LinkedInUrl);
  }

  [Fact]
  public async Task GetProfileAsync_CompanyWithLinkedInUrl_ReturnsIt()
  {
    await Service.CreateAsync(LinkedInInput(Link));

    var profile = await Service.GetProfileAsync("pixel-forge");

    Assert.Equal(Link, profile.LinkedInUrl);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task UpdateAsync_NullOrBlankLinkedInUrl_ClearsIt(string? linkedInUrl)
  {
    var created = await Service.CreateAsync(LinkedInInput(Link));
    Assert.Equal(Link, created.LinkedInUrl);

    await Service.UpdateAsync(created.Id, LinkedInInput(linkedInUrl));

    Assert.Null((await Service.FindBySlugAsync("pixel-forge"))!.LinkedInUrl);
  }

  [Theory]
  [InlineData("https://example.com/company/acme")]
  [InlineData("linkedin.com/company/acme")]
  public async Task CreateAsync_InvalidLinkedInUrl_ReportsLinkedInUrlErrorAndSavesNothing(string linkedInUrl)
  {
    var exception = await Assert.ThrowsAsync<ValidationFailedException>(() => Service.CreateAsync(LinkedInInput(linkedInUrl)));

    Assert.Equal([nameof(CompanyInput.LinkedInUrl)], exception.Errors.Keys);
    Assert.Empty(await Service.SearchAsync(null));
  }

  [Fact]
  public async Task UpdateAsync_InvalidLinkedInUrl_ReportsLinkedInUrlErrorAndSavesNothing()
  {
    var created = await Service.CreateAsync(LinkedInInput(Link));

    var exception = await Assert.ThrowsAsync<ValidationFailedException>(
      () => Service.UpdateAsync(created.Id, LinkedInInput("https://example.com") with { Name = "Renamed" }));

    Assert.Equal([nameof(CompanyInput.LinkedInUrl)], exception.Errors.Keys);
    var found = await Service.FindBySlugAsync("pixel-forge");
    Assert.Equal("Pixel Forge", found!.Name);
    Assert.Equal(Link, found.LinkedInUrl);
  }
}
