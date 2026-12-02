using Karajob.Domain.Companies;

namespace Karajob.Tests.Domain.Companies;

public class CompanyAtsRegionTests
{
  private static Company Create() => new("ubisoft", "Ubisoft");

  [Fact]
  public void SetAtsBoard_LeverEu_StoresRegion()
  {
    var company = Create();

    company.SetAtsBoard(new AtsBoard(AtsProvider.Lever, "x", AtsRegion.Eu));

    Assert.Equal(AtsRegion.Eu, company.AtsRegion);
  }

  [Fact]
  public void SetAtsBoard_Null_ClearsProviderSlugAndResetsRegion()
  {
    var company = Create();
    company.SetAtsBoard(new AtsBoard(AtsProvider.Lever, "x", AtsRegion.Eu));

    company.SetAtsBoard(null);

    Assert.Null(company.AtsProvider);
    Assert.Null(company.AtsBoardSlug);
    Assert.Equal(AtsRegion.Global, company.AtsRegion);
  }

  [Fact]
  public void SetAtsBoard_GlobalBoardAfterEu_ResetsRegionToGlobal()
  {
    var company = Create();
    company.SetAtsBoard(new AtsBoard(AtsProvider.Lever, "x", AtsRegion.Eu));

    company.SetAtsBoard(new AtsBoard(AtsProvider.Ashby, "x"));

    Assert.Equal(AtsRegion.Global, company.AtsRegion);
  }

  [Fact]
  public void AtsBoard_BoardSet_EqualsIncludingRegion()
  {
    var company = Create();
    var board = new AtsBoard(AtsProvider.Lever, "x", AtsRegion.Eu);

    company.SetAtsBoard(board);

    Assert.Equal(board, company.AtsBoard);
  }

  [Fact]
  public void AtsBoard_NoProvider_IsNull()
  {
    Assert.Null(Create().AtsBoard);
  }
}
