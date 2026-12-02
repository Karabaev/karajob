using System.Net;
using System.Text;

namespace Karajob.Tests.Infrastructure.Scanning;

public class FakeAtsHandler(Func<HttpRequestMessage, int, HttpResponseMessage> respond) : HttpMessageHandler
{
  public List<string> Requests { get; } = [];

  public static FakeAtsHandler Json(string body)
  {
    return new FakeAtsHandler((_, _) => JsonResponse(body));
  }

  public static FakeAtsHandler Sequence(params string[] bodies)
  {
    return new FakeAtsHandler((_, index) => JsonResponse(bodies[Math.Min(index, bodies.Length - 1)]));
  }

  public static FakeAtsHandler ByUrl(IReadOnlyDictionary<string, string> bodies)
  {
    return new FakeAtsHandler((request, _) => bodies.TryGetValue(request.RequestUri!.AbsoluteUri, out var body)
      ? JsonResponse(body)
      : new HttpResponseMessage(HttpStatusCode.NotFound));
  }

  public static FakeAtsHandler Status(HttpStatusCode status)
  {
    return new FakeAtsHandler((_, _) => new HttpResponseMessage(status));
  }

  public static FakeAtsHandler Throws(Exception exception)
  {
    return new FakeAtsHandler((_, _) => throw exception);
  }

  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
  {
    cancellationToken.ThrowIfCancellationRequested();
    Requests.Add(request.RequestUri!.AbsoluteUri);
    return Task.FromResult(respond(request, Requests.Count - 1));
  }

  private static HttpResponseMessage JsonResponse(string body)
  {
    return new HttpResponseMessage(HttpStatusCode.OK)
    {
      Content = new StringContent(body, Encoding.UTF8, "application/json")
    };
  }
}
