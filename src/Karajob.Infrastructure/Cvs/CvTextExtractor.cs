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
  public const string PdfContentType = "application/pdf";
  public const string DocxContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

  public string? Extract(Stream content, string contentType)
  {
    Func<Stream, string> read = contentType switch
    {
      PdfContentType => ReadPdf,
      DocxContentType => ReadDocx,
      _ => throw new ArgumentException($"Unsupported CV content type '{contentType}'.", nameof(contentType)),
    };

    try
    {
      var text = Normalize.LineEndings(read(content)).Trim();
      return text.Length == 0 ? null : text;
    }
    catch (Exception exception) when (exception is not OperationCanceledException)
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
    var paragraphs = document.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>();
    return string.Join("\n", paragraphs.Select(p => p.InnerText));
  }
}
