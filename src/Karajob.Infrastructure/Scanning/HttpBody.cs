namespace Karajob.Infrastructure.Scanning;

internal static class HttpBody
{
  // HttpClient.Timeout stops at the response headers (ResponseHeadersRead), so the same budget is applied to the body.
  public static CancellationTokenSource TimeoutFor(HttpClient http, CancellationToken cancellationToken)
  {
    var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    if (http.Timeout != Timeout.InfiniteTimeSpan)
    {
      timeout.CancelAfter(http.Timeout);
    }

    return timeout;
  }

  public static async Task<MemoryStream> ReadAsync(HttpResponseMessage response, int maxBytes, CancellationToken cancellationToken)
  {
    await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
    var body = new MemoryStream();
    var chunk = new byte[81920];
    while (body.Length < maxBytes)
    {
      var read = await stream.ReadAsync(chunk.AsMemory(0, (int)Math.Min(chunk.Length, maxBytes - body.Length)), cancellationToken);
      if (read == 0) break;

      body.Write(chunk, 0, read);
    }

    body.Position = 0;
    return body;
  }
}
