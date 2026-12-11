namespace Karajob.Web.Components.Shared;

public static class WebLink
{
  public static string? Openable(string? url)
  {
    return Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
      ? uri.AbsoluteUri
      : null;
  }
}
