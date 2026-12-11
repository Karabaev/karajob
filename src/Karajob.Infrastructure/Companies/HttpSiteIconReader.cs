using System.Text;
using System.Text.RegularExpressions;
using Karajob.Application.Companies;
using Karajob.Infrastructure.Http;
using Microsoft.Extensions.Logging;

namespace Karajob.Infrastructure.Companies;

public class HttpSiteIconReader(HttpClient http, ILogger<HttpSiteIconReader> logger) : ISiteIconReader
{
  public async Task<SiteIcon?> ReadIconAsync(string pageUrl, CancellationToken cancellationToken = default)
  {
    // HttpClient.Timeout stops at the response headers (ResponseHeadersRead), so the same budget is applied to the body.
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    if (http.Timeout != Timeout.InfiniteTimeSpan)
    {
      timeout.CancelAfter(http.Timeout);
    }

    try
    {
      using var response = await http.GetAsync(pageUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
      if (!response.IsSuccessStatusCode)
      {
        logger.LogInformation("Site icon not read from {Url}: status {Status}", pageUrl, (int)response.StatusCode);
        return null;
      }

      var contentType = response.Content.Headers.ContentType;
      if (!HtmlPageBody.IsHtml(contentType))
      {
        logger.LogInformation("Site icon not read from {Url}: media type {MediaType}", pageUrl, contentType?.MediaType);
        return null;
      }

      var html = await HtmlPageBody.ReadAsync(response, timeout.Token);
      return new SiteIcon(SiteIconParser.Parse(html, response.RequestMessage!.RequestUri!));
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      logger.LogInformation("Site icon not read from {Url}: request timed out", pageUrl);
      return null;
    }
    catch (Exception ex) when (ex is HttpRequestException or ArgumentException or DecoderFallbackException or IOException or RegexMatchTimeoutException)
    {
      logger.LogInformation("Site icon not read from {Url}: {Reason}", pageUrl, ex.Message);
      return null;
    }
  }
}
