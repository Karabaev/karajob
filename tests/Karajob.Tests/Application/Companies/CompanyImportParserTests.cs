using Karajob.Application.Common;
using Karajob.Application.Companies;
using Karajob.Application.Resources;

namespace Karajob.Tests.Application.Companies;

public class CompanyImportParserTests
{
  private readonly CompanyImportParser _parser = new(TestLocalizer.For<CompanyMessages>());

  [Fact]
  public void Parse_Json_ReturnsRows()
  {
    const string json = """[{"name":"Acme","website":"https://acme.com","careersUrl":"https://acme.com/careers"},{"name":"Beta"}]""";

    var rows = _parser.Parse(json, CompanyImportFormat.Json);

    Assert.Equal(2, rows.Count);
    Assert.Equal(new CompanyImportRow("Acme", "https://acme.com", "https://acme.com/careers"), rows[0]);
    Assert.Equal(new CompanyImportRow("Beta", null, null), rows[1]);
  }

  [Fact]
  public void Parse_JsonPropertyNames_AreCaseInsensitive()
  {
    const string json = """[{"NAME":"Acme","Website":"https://acme.com","CAREERSURL":"https://acme.com/c"}]""";

    var rows = _parser.Parse(json, CompanyImportFormat.Json);

    Assert.Equal(new CompanyImportRow("Acme", "https://acme.com", "https://acme.com/c"), Assert.Single(rows));
  }

  [Fact]
  public void Parse_JsonBlankAndNullValues_BecomeNull()
  {
    const string json = """[{"name":"Acme","website":"  ","careersUrl":null}]""";

    var rows = _parser.Parse(json, CompanyImportFormat.Json);

    Assert.Equal(new CompanyImportRow("Acme", null, null), Assert.Single(rows));
  }

  [Fact]
  public void Parse_JsonEmptyArray_ReturnsNoRows()
  {
    Assert.Empty(_parser.Parse("[]", CompanyImportFormat.Json));
  }

  [Fact]
  public void Parse_MalformedJson_Throws()
  {
    Assert.Throws<ValidationFailedException>(() => _parser.Parse("[{\"name\":", CompanyImportFormat.Json));
  }

  [Fact]
  public void Parse_JsonObjectInsteadOfArray_Throws()
  {
    Assert.Throws<ValidationFailedException>(() => _parser.Parse("""{"name":"Acme"}""", CompanyImportFormat.Json));
  }

  [Fact]
  public void Parse_Csv_ReturnsRows()
  {
    const string csv = "name,website,careersUrl\nAcme,https://acme.com,https://acme.com/careers\nBeta,,\n";

    var rows = _parser.Parse(csv, CompanyImportFormat.Csv);

    Assert.Equal(2, rows.Count);
    Assert.Equal(new CompanyImportRow("Acme", "https://acme.com", "https://acme.com/careers"), rows[0]);
    Assert.Equal(new CompanyImportRow("Beta", null, null), rows[1]);
  }

  [Fact]
  public void Parse_CsvQuotedFieldWithCommaAndEscapedQuote_IsUnescaped()
  {
    const string csv = "name,website\n\"Acme, \"\"The\"\" Studio\",https://acme.com\n";

    var rows = _parser.Parse(csv, CompanyImportFormat.Csv);

    Assert.Equal("Acme, \"The\" Studio", Assert.Single(rows).Name);
  }

  [Fact]
  public void Parse_CsvHeaderCaseAndOrder_AreIgnored()
  {
    const string csv = "CareersURL,NAME,Website\nhttps://acme.com/c,Acme,https://acme.com\n";

    var rows = _parser.Parse(csv, CompanyImportFormat.Csv);

    Assert.Equal(new CompanyImportRow("Acme", "https://acme.com", "https://acme.com/c"), Assert.Single(rows));
  }

  [Fact]
  public void Parse_CsvUnknownColumns_AreIgnored()
  {
    const string csv = "name,industry,website\nAcme,Games,https://acme.com\n";

    var rows = _parser.Parse(csv, CompanyImportFormat.Csv);

    Assert.Equal(new CompanyImportRow("Acme", "https://acme.com", null), Assert.Single(rows));
  }

  [Fact]
  public void Parse_CsvBlankLines_AreSkipped()
  {
    const string csv = "name,website\n\nAcme,https://acme.com\n\n\nBeta,\n";

    var rows = _parser.Parse(csv, CompanyImportFormat.Csv);

    Assert.Equal(["Acme", "Beta"], rows.Select(r => r.Name));
  }

  [Fact]
  public void Parse_CsvWindowsLineEndings_AreSupported()
  {
    var rows = _parser.Parse("name,website\r\nAcme,https://acme.com\r\nBeta,\r\n", CompanyImportFormat.Csv);

    Assert.Equal(["Acme", "Beta"], rows.Select(r => r.Name));
  }

  [Fact]
  public void Parse_CsvBlankCells_BecomeNull()
  {
    var rows = _parser.Parse("name,website,careersUrl\nAcme,  ,\n", CompanyImportFormat.Csv);

    Assert.Equal(new CompanyImportRow("Acme", null, null), Assert.Single(rows));
  }

  [Fact]
  public void Parse_CsvShortRow_MissingCellsAreNull()
  {
    var rows = _parser.Parse("name,website,careersUrl\nAcme\n", CompanyImportFormat.Csv);

    Assert.Equal(new CompanyImportRow("Acme", null, null), Assert.Single(rows));
  }

  [Fact]
  public void Parse_CsvWithoutNameColumn_Throws()
  {
    Assert.Throws<ValidationFailedException>(() => _parser.Parse("website,careersUrl\nhttps://acme.com,\n", CompanyImportFormat.Csv));
  }

  [Fact]
  public void Parse_CsvHeaderOnly_ReturnsNoRows()
  {
    Assert.Empty(_parser.Parse("name,website,careersUrl\n", CompanyImportFormat.Csv));
  }

  [Theory]
  [InlineData(CompanyImportFormat.Json, "")]
  [InlineData(CompanyImportFormat.Json, "   \n ")]
  [InlineData(CompanyImportFormat.Csv, "")]
  [InlineData(CompanyImportFormat.Csv, "  \n\n")]
  public void Parse_EmptyContent_Throws(CompanyImportFormat format, string content)
  {
    Assert.Throws<ValidationFailedException>(() => _parser.Parse(content, format));
  }

  [Theory]
  [InlineData(",,,")]
  [InlineData("name,website\n,\n")]
  public void Parse_CsvWithOnlyEmptyCells_Throws(string content)
  {
    Assert.Throws<ValidationFailedException>(() => _parser.Parse(content, CompanyImportFormat.Csv));
  }

  [Fact]
  public void Parse_CsvWithUnterminatedQuote_Throws()
  {
    Assert.Throws<ValidationFailedException>(() => _parser.Parse("name\n\"Acme\nOther", CompanyImportFormat.Csv));
  }
}
