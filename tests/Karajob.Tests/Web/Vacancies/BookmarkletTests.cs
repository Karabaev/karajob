using Karajob.Web.Vacancies;

namespace Karajob.Tests.Web.Vacancies;

public class BookmarkletTests
{
  private const string Scheme = "javascript:";

  [Fact]
  public void Build_BaseUri_StartsWithJavascriptScheme()
  {
    var bookmarklet = Bookmarklet.Build("https://karajob.example/");

    Assert.StartsWith(Scheme, bookmarklet);
  }

  [Fact]
  public void Build_BaseUri_PercentEncodesTheWholeScript()
  {
    var body = Bookmarklet.Build("https://karajob.example/")[Scheme.Length..];

    Assert.NotEmpty(body);
    Assert.Equal(Uri.EscapeDataString(Uri.UnescapeDataString(body)), body);
  }

  [Theory]
  [InlineData("https://karajob.example/", "https://karajob.example/quick-add?from=bookmarklet")]
  [InlineData("https://karajob.example", "https://karajob.example/quick-add?from=bookmarklet")]
  [InlineData("http://localhost:5000/", "http://localhost:5000/quick-add?from=bookmarklet")]
  [InlineData("https://host/karajob/", "https://host/karajob/quick-add?from=bookmarklet")]
  [InlineData("https://host/karajob", "https://host/karajob/quick-add?from=bookmarklet")]
  public void Build_BaseUri_ScriptOpensQuickAddUnderThatAddress(string baseUri, string expected)
  {
    var script = Script(baseUri);

    Assert.Contains(expected, script);
    Assert.DoesNotContain("//quick-add", script);
  }

  [Theory]
  [InlineData("karajob:ready")]
  [InlineData("karajob:page")]
  [InlineData("50000")]
  [InlineData("slice(0, 50000).toWellFormed()")]
  public void Build_BaseUri_ScriptContainsProtocolValue(string value)
  {
    Assert.Contains(value, Script("https://karajob.example/"));
  }

  [Theory]
  [InlineData("kj_")]
  [InlineData("Authorization")]
  [InlineData("Bearer")]
  public void Build_BaseUri_ScriptCarriesNoToken(string marker)
  {
    Assert.DoesNotContain(marker, Script("https://karajob.example/"), StringComparison.OrdinalIgnoreCase);
  }

  private static string Script(string baseUri)
  {
    return Uri.UnescapeDataString(Bookmarklet.Build(baseUri)[Scheme.Length..]);
  }
}
