using Karajob.Domain.Companies;

namespace Karajob.Tests.Domain.Companies;

public class AtsBoardRegionTests
{
  [Theory]
  [InlineData(AtsProvider.Lever, true)]
  [InlineData(AtsProvider.Greenhouse, false)]
  [InlineData(AtsProvider.Ashby, false)]
  [InlineData(AtsProvider.Workable, false)]
  [InlineData(AtsProvider.SmartRecruiters, false)]
  public void SupportsEu_Provider_IsTrueOnlyForLever(AtsProvider provider, bool expected)
  {
    Assert.Equal(expected, AtsBoard.SupportsEu(provider));
  }

  [Fact]
  public void Detect_EuLeverUrl_ReturnsEuRegion()
  {
    var board = AtsBoard.Detect("https://jobs.eu.lever.co/acme");

    Assert.Equal(new AtsBoard(AtsProvider.Lever, "acme", AtsRegion.Eu), board);
  }

  [Fact]
  public void Detect_GlobalLeverUrl_ReturnsGlobalRegion()
  {
    var board = AtsBoard.Detect("https://jobs.lever.co/acme");

    Assert.Equal(AtsRegion.Global, board!.Region);
  }

  [Theory]
  [InlineData("https://job-boards.eu.greenhouse.io/acme")]
  [InlineData("https://boards.eu.greenhouse.io/acme")]
  public void Detect_EuGreenhouseUrl_ReturnsGlobalRegion(string url)
  {
    var board = AtsBoard.Detect(url);

    Assert.Equal(new AtsBoard(AtsProvider.Greenhouse, "acme", AtsRegion.Global), board);
  }

  [Theory]
  [InlineData("https://jobs.ashbyhq.com/acme", AtsProvider.Ashby)]
  [InlineData("https://apply.workable.com/acme", AtsProvider.Workable)]
  [InlineData("https://jobs.smartrecruiters.com/acme", AtsProvider.SmartRecruiters)]
  public void Detect_OtherProviders_ReturnGlobalRegion(string url, AtsProvider provider)
  {
    var board = AtsBoard.Detect(url);

    Assert.Equal(provider, board!.Provider);
    Assert.Equal(AtsRegion.Global, board.Region);
  }

  [Fact]
  public void Ctor_NoRegion_DefaultsToGlobal()
  {
    var board = new AtsBoard(AtsProvider.Lever, "acme");

    Assert.Equal(AtsRegion.Global, board.Region);
  }

  [Fact]
  public void Ctor_LeverEu_KeepsRegion()
  {
    var board = new AtsBoard(AtsProvider.Lever, "acme", AtsRegion.Eu);

    Assert.Equal(AtsRegion.Eu, board.Region);
  }

  [Theory]
  [InlineData(AtsProvider.Greenhouse)]
  [InlineData(AtsProvider.Ashby)]
  [InlineData(AtsProvider.Workable)]
  [InlineData(AtsProvider.SmartRecruiters)]
  public void Ctor_EuWithProviderWithoutEu_Throws(AtsProvider provider)
  {
    Assert.ThrowsAny<ArgumentException>(() => new AtsBoard(provider, "acme", AtsRegion.Eu));
  }

  [Fact]
  public void Equality_SameBoardDifferentRegion_AreNotEqual()
  {
    Assert.NotEqual(new AtsBoard(AtsProvider.Lever, "acme"), new AtsBoard(AtsProvider.Lever, "acme", AtsRegion.Eu));
  }
}
