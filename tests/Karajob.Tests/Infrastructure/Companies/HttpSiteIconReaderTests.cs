using System.Net;
using System.Text;
using Karajob.Application.Companies;
using Karajob.Infrastructure.Companies;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Infrastructure.Companies;

public class HttpSiteIconReaderTests
{
  private const string Url = "https://example.com/en/about";

  [Fact]
  public async Task ReadIconAsync_HtmlWithIcon_ReturnsIcon()
  {
    var reader = ReaderFor(Html("<link rel=\"icon\" href=\"https://cdn.example.com/icon.png\">"));

    Assert.Equal(new SiteIcon("https://cdn.example.com/icon.png"), await reader.ReadIconAsync(Url));
  }

  [Fact]
  public async Task ReadIconAsync_HtmlWithoutIcon_ReturnsSiteIconWithoutUrl()
  {
    var reader = ReaderFor(Html("<html><head><title>Studio</title></head></html>"));

    Assert.Equal(new SiteIcon(null), await reader.ReadIconAsync(Url));
  }

  [Fact]
  public async Task ReadIconAsync_AnyPage_SendsGetToPageUrl()
  {
    var requests = new List<(HttpMethod Method, string? Url)>();
    var reader = ReaderFor(request =>
    {
      requests.Add((request.Method, request.RequestUri?.AbsoluteUri));
      return Html("<html></html>")(request);
    });

    await reader.ReadIconAsync(Url);

    Assert.Equal((HttpMethod.Get, Url), Assert.Single(requests));
  }

  [Fact]
  public async Task ReadIconAsync_RelativeHref_ResolvesAgainstPageUrl()
  {
    var reader = ReaderFor(Html("<link rel=\"icon\" href=\"icon.png\">"));

    Assert.Equal(new SiteIcon("https://example.com/en/icon.png"), await reader.ReadIconAsync(Url));
  }

  [Fact]
  public async Task ReadIconAsync_Redirected_ResolvesRelativeHrefAgainstFinalUri()
  {
    var reader = ReaderFor(request =>
    {
      var response = Html("<link rel=\"icon\" href=\"icon.png\">")(request);
      response.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://www.other.example/home/");
      return response;
    });

    Assert.Equal(new SiteIcon("https://www.other.example/home/icon.png"), await reader.ReadIconAsync(Url));
  }

  [Theory]
  [InlineData(HttpStatusCode.NotFound)]
  [InlineData(HttpStatusCode.Forbidden)]
  [InlineData(HttpStatusCode.InternalServerError)]
  public async Task ReadIconAsync_NonSuccessStatus_ReturnsNull(HttpStatusCode status)
  {
    var reader = ReaderFor(_ => new HttpResponseMessage(status)
    {
      Content = new StringContent("<link rel=\"icon\" href=\"/icon.png\">", Encoding.UTF8, "text/html")
    });

    Assert.Null(await reader.ReadIconAsync(Url));
  }

  [Fact]
  public async Task ReadIconAsync_JsonContent_ReturnsNull()
  {
    var reader = ReaderFor(_ => new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StringContent("{\"icon\":\"x\"}", Encoding.UTF8, "application/json")
    });

    Assert.Null(await reader.ReadIconAsync(Url));
  }

  [Fact]
  public async Task ReadIconAsync_HandlerThrowsHttpRequestException_ReturnsNull()
  {
    var reader = ReaderFor(_ => throw new HttpRequestException("boom"));

    Assert.Null(await reader.ReadIconAsync(Url));
  }

  [Fact]
  public async Task ReadIconAsync_HandlerThrowsIOException_ReturnsNull()
  {
    var reader = ReaderFor(_ => throw new IOException("connection reset"));

    Assert.Null(await reader.ReadIconAsync(Url));
  }

  [Fact]
  public async Task ReadIconAsync_TimeoutWithoutCallerCancellation_ReturnsNull()
  {
    var reader = ReaderFor(_ => throw new TaskCanceledException("timeout"));

    Assert.Null(await reader.ReadIconAsync(Url, CancellationToken.None));
  }

  [Fact]
  public async Task ReadIconAsync_BodyStallsAfterHeaders_ReturnsNullWithinTimeout()
  {
    var http = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StreamContent(new StallingStream()) { Headers = { { "Content-Type", "text/html" } } }
    }))
    {
      Timeout = TimeSpan.FromMilliseconds(200)
    };
    var reader = new HttpSiteIconReader(http, NullLogger<HttpSiteIconReader>.Instance);

    var read = reader.ReadIconAsync(Url);
    var finished = await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(10)));

    Assert.Same(read, finished);
    Assert.Null(await read);
  }

  [Fact]
  public async Task ReadIconAsync_PageTooSlowToParse_ReturnsNull()
  {
    var reader = ReaderFor(Html(string.Concat(Enumerable.Repeat("<link ", 80_000))));

    var read = Task.Run(() => reader.ReadIconAsync(Url));
    var finished = await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(10)));

    Assert.Same(read, finished);
    Assert.Null(await read);
  }

  [Fact]
  public async Task ReadIconAsync_CallerTokenCancelled_ThrowsOperationCanceled()
  {
    using var cts = new CancellationTokenSource();
    await cts.CancelAsync();
    var reader = ReaderFor(Html("<html></html>"));

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.ReadIconAsync(Url, cts.Token));
  }

  private static Func<HttpRequestMessage, HttpResponseMessage> Html(string body)
  {
    return _ => new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StringContent(body, Encoding.UTF8, "text/html")
    };
  }

  private static HttpSiteIconReader ReaderFor(Func<HttpRequestMessage, HttpResponseMessage> respond)
  {
    return new HttpSiteIconReader(new HttpClient(new FakeHandler(respond)), NullLogger<HttpSiteIconReader>.Instance);
  }

  private class StallingStream : MemoryStream
  {
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
      await Task.Delay(Timeout.Infinite, cancellationToken);
      return 0;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
      return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
  }

  private class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      cancellationToken.ThrowIfCancellationRequested();
      var response = respond(request);
      // The real handler always reports the request that produced the response.
      response.RequestMessage ??= request;
      return Task.FromResult(response);
    }
  }
}
