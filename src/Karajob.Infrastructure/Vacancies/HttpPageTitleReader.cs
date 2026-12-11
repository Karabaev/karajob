using System.Text;
using Karajob.Application.Vacancies;
using Karajob.Infrastructure.Http;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Vacancies;

public class HttpPageTitleReader(HttpClient http, ILogger<HttpPageTitleReader> logger) : IPageTitleReader
{
  public async Task<string?> ReadTitleAsync(string url, CancellationToken cancellationToken = default)
  {
    // HttpClient.Timeout stops at the response headers (ResponseHeadersRead), so the same budget is applied to the body.
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    if (http.Timeout != Timeout.InfiniteTimeSpan)
    {
      timeout.CancelAfter(http.Timeout);
    }

    try
    {
      using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
      if (!response.IsSuccessStatusCode)
      {
        logger.LogInformation("Page title not read from {Url}: status {Status}", url, (int)response.StatusCode);
        return null;
      }

      var contentType = response.Content.Headers.ContentType;
      if (!HtmlPageBody.IsHtml(contentType))
      {
        logger.LogInformation("Page title not read from {Url}: media type {MediaType}", url, contentType?.MediaType);
        return null;
      }

      var html = await HtmlPageBody.ReadAsync(response, timeout.Token);
      return PageTitleParser.Parse(html);
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      logger.LogInformation("Page title not read from {Url}: request timed out", url);
      return null;
    }
    catch (Exception ex) when (ex is HttpRequestException or ArgumentException or DecoderFallbackException or IOException)
    {
      logger.LogInformation("Page title not read from {Url}: {Reason}", url, ex.Message);
      return null;
    }
  }
}
