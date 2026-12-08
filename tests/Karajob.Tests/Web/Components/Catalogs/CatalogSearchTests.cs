using Karajob.Application.Catalogs;
using Karajob.Web.Components.Catalogs;

namespace Karajob.Tests.Web.Components.Catalogs;

public class CatalogSearchTests
{
  private static readonly IReadOnlyList<CatalogListItem> Items =
  [
    new(Guid.NewGuid(), "Unity Developer", null),
    new(Guid.NewGuid(), "QA", null),
    new(Guid.NewGuid(), "Unreal Developer", null),
    new(Guid.NewGuid(), "Technical Artist", null),
  ];

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void Filter_BlankText_ReturnsAllItems(string? text)
  {
    Assert.Equal(Items, CatalogSearch.Filter(Items, text));
  }

  [Fact]
  public void Filter_TextEqualToAnItemName_ReturnsAllItems()
  {
    Assert.Equal(Items, CatalogSearch.Filter(Items, "QA"));
  }

  [Fact]
  public void Filter_NameDifferingOnlyByCase_Filters()
  {
    Assert.Equal(["QA"], Filtered("qa"));
  }

  [Theory]
  [InlineData("developer")]
  [InlineData("DEVEL")]
  [InlineData("  Developer  ")]
  public void Filter_PartOfNameInAnyCaseWithSpaces_ReturnsMatchesInInputOrder(string text)
  {
    Assert.Equal(["Unity Developer", "Unreal Developer"], Filtered(text));
  }

  [Fact]
  public void Filter_NoNameContainsText_ReturnsEmpty()
  {
    Assert.Empty(Filtered("producer"));
  }

  private static IEnumerable<string> Filtered(string text)
  {
    return CatalogSearch.Filter(Items, text).Select(i => i.Name);
  }
}
