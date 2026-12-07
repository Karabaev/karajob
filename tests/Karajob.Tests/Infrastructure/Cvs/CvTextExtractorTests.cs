using Karajob.Infrastructure.Cvs;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Infrastructure.Cvs;

public class CvTextExtractorTests
{
  private readonly CvTextExtractor extractor = new(NullLogger<CvTextExtractor>.Instance);

  [Fact]
  public void Extract_PdfWithText_ContainsEveryLine()
  {
    var bytes = CvFixtureFiles.Pdf("Jane Doe", "Senior Unity Developer", "Belgrade");

    var text = Extract(bytes, CvTextExtractor.PdfContentType);

    Assert.NotNull(text);
    Assert.Contains("Jane Doe", text);
    Assert.Contains("Senior Unity Developer", text);
    Assert.Contains("Belgrade", text);
  }

  [Fact]
  public void Extract_PdfWithText_ReturnsTrimmedTextWithoutCarriageReturns()
  {
    var bytes = CvFixtureFiles.Pdf("Jane Doe", "Belgrade");

    var text = Extract(bytes, CvTextExtractor.PdfContentType);

    Assert.NotNull(text);
    Assert.Equal(text.Trim(), text);
    Assert.DoesNotContain('\r', text);
  }

  [Fact]
  public void Extract_PdfWithoutText_ReturnsNull()
  {
    var bytes = CvFixtureFiles.Pdf();

    Assert.Null(Extract(bytes, CvTextExtractor.PdfContentType));
  }

  [Fact]
  public void Extract_PdfGarbageBytes_ReturnsNull()
  {
    byte[] garbage = [0x25, 0x50, 0x44, 0x46, 1, 2, 3, 4, 5];

    Assert.Null(Extract(garbage, CvTextExtractor.PdfContentType));
  }

  [Fact]
  public void Extract_DocxParagraphs_ContainsEveryParagraphOnItsOwnLine()
  {
    var bytes = CvFixtureFiles.Docx(["Jane Doe", "Senior Unity Developer"]);

    var text = Extract(bytes, CvTextExtractor.DocxContentType);

    Assert.NotNull(text);
    Assert.Equal(["Jane Doe", "Senior Unity Developer"], text.Split('\n'));
  }

  [Fact]
  public void Extract_DocxTableCells_ContainsCellText()
  {
    var bytes = CvFixtureFiles.Docx(["Skills"], [["Unity", "C#"], ["Godot", "GDScript"]]);

    var text = Extract(bytes, CvTextExtractor.DocxContentType);

    Assert.NotNull(text);
    Assert.Contains("Skills", text);
    Assert.Contains("Unity", text);
    Assert.Contains("C#", text);
    Assert.Contains("Godot", text);
    Assert.Contains("GDScript", text);
  }

  [Fact]
  public void Extract_DocxGarbageBytes_ReturnsNull()
  {
    byte[] garbage = [0x50, 0x4B, 0x03, 0x04, 9, 9, 9, 9];

    Assert.Null(Extract(garbage, CvTextExtractor.DocxContentType));
  }

  [Fact]
  public void Extract_DocxWithOnlyWhitespace_ReturnsNull()
  {
    var bytes = CvFixtureFiles.Docx(["   ", "", "\t"]);

    Assert.Null(Extract(bytes, CvTextExtractor.DocxContentType));
  }

  [Fact]
  public void Extract_UnsupportedContentType_ThrowsArgumentException()
  {
    using var stream = new MemoryStream([1, 2, 3]);

    Assert.Throws<ArgumentException>(() => extractor.Extract(stream, "text/plain"));
  }

  private string? Extract(byte[] bytes, string contentType)
  {
    using var stream = new MemoryStream(bytes);
    return extractor.Extract(stream, contentType);
  }
}
