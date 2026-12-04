using System.Net;
using System.Text;

namespace Karajob.Tests.Infrastructure.Telegram;

internal class StubTelegramHandler(HttpStatusCode status, string body) : HttpMessageHandler
{
  public List<HttpRequestMessage> Requests { get; } = [];
  public List<string> Bodies { get; } = [];

  public static StubTelegramHandler Ok(string result)
  {
    return new StubTelegramHandler(HttpStatusCode.OK, $"{{\"ok\":true,\"result\":{result}}}");
  }

  public string RequestText(int index = 0)
  {
    return Requests[index].RequestUri!.AbsoluteUri + " " + Bodies[index];
  }

  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
  {
    Requests.Add(request);
    Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
    return new HttpResponseMessage(status)
    {
      Content = new StringContent(body, Encoding.UTF8, "application/json")
    };
  }
}
