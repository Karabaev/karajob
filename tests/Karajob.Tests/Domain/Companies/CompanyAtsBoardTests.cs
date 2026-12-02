using Karajob.Domain.Companies;

namespace Karajob.Tests.Domain.Companies;

public class CompanyAtsBoardTests
{
  private static Company Create() => new("ubisoft", "Ubisoft");

  [Fact]
  public void Ctor_Default_HasNoCareersUrlAndNoBoard()
  {
    var company = Create();

    Assert.Null(company.CareersUrl);
    Assert.Null(company.AtsProvider);
    Assert.Null(company.AtsBoardSlug);
  }

  [Fact]
  public void CareersUrl_Set_IsNormalized()
  {
    var company = Create();

    company.CareersUrl = "https://WWW.Ubisoft.com/Careers/";

    Assert.Equal("https://www.ubisoft.com/careers/", company.CareersUrl);
  }

  [Fact]
  public void CareersUrl_SetBlank_StoresNull()
  {
    var company = Create();
    company.CareersUrl = "https://ubisoft.com/careers";

    company.CareersUrl = "  ";

    Assert.Null(company.CareersUrl);
  }

  [Fact]
  public void CareersUrl_SetInvalid_Throws()
  {
    var company = Create();

    Assert.ThrowsAny<ArgumentException>(() => company.CareersUrl = "not a url");
  }

  [Fact]
  public void SetAtsBoard_Board_SetsProviderAndSlug()
  {
    var company = Create();

    company.SetAtsBoard(new AtsBoard(AtsProvider.Lever, "Ubisoft"));

    Assert.Equal(AtsProvider.Lever, company.AtsProvider);
    Assert.Equal("ubisoft", company.AtsBoardSlug);
  }

  [Fact]
  public void SetAtsBoard_Null_ClearsProviderAndSlug()
  {
    var company = Create();
    company.SetAtsBoard(new AtsBoard(AtsProvider.Lever, "ubisoft"));

    company.SetAtsBoard(null);

    Assert.Null(company.AtsProvider);
    Assert.Null(company.AtsBoardSlug);
  }

  [Fact]
  public void SetAtsBoard_AnotherBoard_ReplacesBoth()
  {
    var company = Create();
    company.SetAtsBoard(new AtsBoard(AtsProvider.Lever, "ubisoft"));

    company.SetAtsBoard(new AtsBoard(AtsProvider.Greenhouse, "ubisoft-games"));

    Assert.Equal(AtsProvider.Greenhouse, company.AtsProvider);
    Assert.Equal("ubisoft-games", company.AtsBoardSlug);
  }
}
