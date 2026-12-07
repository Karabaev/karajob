using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Karajob.Tests.Infrastructure.Cvs;

internal static class CvFixtureFiles
{
  public static byte[] Pdf(params string[] lines)
  {
    var builder = new PdfDocumentBuilder();
    var font = builder.AddStandard14Font(Standard14Font.Helvetica);
    var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
    var y = 780.0;
    foreach (var line in lines)
    {
      page.AddText(line, 12, new PdfPoint(25, y), font);
      y -= 20;
    }

    return builder.Build();
  }

  public static byte[] Docx(IEnumerable<string> paragraphs, string[][]? table = null)
  {
    using var stream = new MemoryStream();
    using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
    {
      var main = document.AddMainDocumentPart();
      var body = new Body();
      main.Document = new Document(body);
      foreach (var paragraph in paragraphs)
      {
        body.AppendChild(NewParagraph(paragraph));
      }

      if (table is not null)
      {
        var wordTable = new Table();
        foreach (var row in table)
        {
          var tableRow = new TableRow();
          foreach (var cell in row)
          {
            tableRow.AppendChild(new TableCell(NewParagraph(cell)));
          }

          wordTable.AppendChild(tableRow);
        }

        body.AppendChild(wordTable);
        body.AppendChild(new Paragraph());
      }

      main.Document.Save();
    }

    return stream.ToArray();
  }

  public static byte[] DocxBody(params OpenXmlElement[] elements)
  {
    using var stream = new MemoryStream();
    using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
    {
      var main = document.AddMainDocumentPart();
      main.Document = new Document(new Body(elements));
      main.Document.Save();
    }

    return stream.ToArray();
  }

  private static Paragraph NewParagraph(string text)
  {
    return new Paragraph(new Run(new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
  }
}
