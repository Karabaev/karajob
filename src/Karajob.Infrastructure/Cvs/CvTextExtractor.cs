using Karajob.Application.Cvs;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Cvs;

public class CvTextExtractor(ILogger<CvTextExtractor> logger) : ICvTextExtractor
{
  public const string PdfContentType = "application/pdf";
  public const string DocxContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

  public string? Extract(Stream content, string contentType)
  {
    throw new NotImplementedException();
  }
}
