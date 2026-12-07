using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Karajob.Application.Cvs;
using Karajob.Domain.Normalization;
using Microsoft.Extensions.Logging;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Karajob.Infrastructure.Cvs;

public class CvTextExtractor(ILogger<CvTextExtractor> logger) : ICvTextExtractor
{
  public string? Extract(Stream content, string contentType)
  {
    Func<Stream, string> read = contentType switch
    {
      CvContentTypes.Pdf => ReadPdf,
      CvContentTypes.Docx => ReadDocx,
      _ => throw new ArgumentException($"Unsupported CV content type '{contentType}'.", nameof(contentType)),
    };

    try
    {
      var text = Normalize.LineEndings(read(content)).Trim();
      return text.Length == 0 ? null : text;
    }
    catch (Exception exception)
    {
      // Third-party parsers throw many unrelated exception types for corrupt input; a bad file must not fail the upload.
      logger.LogWarning(exception, "Could not extract text from a CV file of type {ContentType}", contentType);
      return null;
    }
  }

  private static string ReadPdf(Stream content)
  {
    using var buffer = new MemoryStream();
    content.CopyTo(buffer);
    buffer.Position = 0;
    using var document = PdfDocument.Open(buffer);
    return string.Join("\n\n", document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
  }

  private static string ReadDocx(Stream content)
  {
    using var document = WordprocessingDocument.Open(content, false);
    var paragraphs = document.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>()
      .Where(p => !p.Ancestors<Paragraph>().Any() && !IsFallback(p));
    return string.Join("\n", paragraphs.Select(ParagraphText));
  }

  // InnerText drops tabs and line breaks, and Word stores a text box twice (AlternateContent Choice and Fallback).
  private static string ParagraphText(Paragraph paragraph)
  {
    var text = new StringBuilder();
    foreach (var element in paragraph.Descendants().Where(e => !IsFallback(e)))
    {
      switch (element)
      {
        case Text run:
          text.Append(run.Text);
          break;
        case TabChar:
          text.Append('\t');
          break;
        case Break or CarriageReturn or Paragraph:
          text.Append('\n');
          break;
      }
    }

    return text.ToString();
  }

  private static bool IsFallback(OpenXmlElement element)
  {
    return element.Ancestors<AlternateContentFallback>().Any();
  }
}
