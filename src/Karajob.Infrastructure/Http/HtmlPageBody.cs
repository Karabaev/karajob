using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;

namespace Karajob.Infrastructure.Http;

internal static partial class HtmlPageBody
{
  private const int MaxBodyBytes = 512 * 1024;
  private const int CharsetSniffBytes = 2048;

  public static bool IsHtml(MediaTypeHeaderValue? contentType)
  {
    return contentType?.MediaType is "text/html" or "application/xhtml+xml";
  }

  /// <summary>Reads at most the first 512 KB of an HTML response and decodes it.</summary>
  public static async Task<string> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
  {
    await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
    var buffer = new byte[MaxBodyBytes];
    var total = 0;
    while (total < buffer.Length)
    {
      var read = await stream.ReadAsync(buffer.AsMemory(total), cancellationToken);
      if (read == 0) break;

      total += read;
    }

    var body = buffer[..total];
    return DetectEncoding(response.Content.Headers.ContentType!, body).GetString(body);
  }

  private static Encoding DetectEncoding(MediaTypeHeaderValue contentType, byte[] body)
  {
    if (contentType.CharSet is { Length: > 0 } charset)
    {
      return Encoding.GetEncoding(charset.Trim('"'));
    }

    var bomEncoding = BomEncoding(body);
    if (bomEncoding is not null)
    {
      return bomEncoding;
    }

    var head = Encoding.Latin1.GetString(body, 0, Math.Min(body.Length, CharsetSniffBytes));
    var meta = MetaCharsetRegex().Match(head);
    if (!meta.Success) return Encoding.UTF8;

    try
    {
      return Encoding.GetEncoding(meta.Groups[1].Value);
    }
    catch (ArgumentException)
    {
      return Encoding.UTF8;
    }
  }

  private static Encoding? BomEncoding(byte[] body)
  {
    return body switch
    {
      [0xEF, 0xBB, 0xBF, ..] => Encoding.UTF8,
      [0xFF, 0xFE, ..] => Encoding.Unicode,
      [0xFE, 0xFF, ..] => Encoding.BigEndianUnicode,
      _ => null,
    };
  }

  [GeneratedRegex(@"<meta\b[^>]*?charset\s*=\s*[""']?([-\w:.]+)", RegexOptions.IgnoreCase)]
  private static partial Regex MetaCharsetRegex();

  // Pages declare legacy charsets such as windows-1251, which .NET resolves only through the code pages provider.
  static HtmlPageBody()
  {
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
  }
}
