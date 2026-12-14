using System.Text.Json;

namespace Karajob.Web.Vacancies;

public static class Bookmarklet
{
  // Runs on the vacancy page. It never calls the server: it opens Quick Add and hands the text to that window
  // once the window says it is ready, which may be after the user has picked a profile.
  private const string Script = """
    (() => {
      const quickAdd = __QUICK_ADD__;
      const appOrigin = new URL(quickAdd).origin;
      const selected = String(window.getSelection()).trim();
      const main = document.querySelector('main, [role=main], article');
      const text = selected || (main && main.innerText.trim()) || document.body.innerText;
      // Cutting the text can split an emoji, and the server cannot read half of one.
      const page = { type: '__PAGE__', url: location.href, title: document.title.toWellFormed(), text: text.slice(0, __LIMIT__).toWellFormed() };
      const popup = window.open(
        quickAdd + '&url=' + encodeURIComponent(page.url) + '&title=' + encodeURIComponent(page.title),
        '_blank',
        'popup,width=600,height=800');
      window.addEventListener('message', event => {
        if (!popup || event.source !== popup || event.origin !== appOrigin) return;
        if (event.data && event.data.type === '__READY__') popup.postMessage(page, appOrigin);
      });
    })();
    """;

  public static string Build(string baseUri)
  {
    var quickAdd = JsonSerializer.Serialize($"{baseUri.TrimEnd('/')}/quick-add?from=bookmarklet");
    var script = Script
      .Replace("__QUICK_ADD__", quickAdd)
      .Replace("__PAGE__", BookmarkletMessage.PageType)
      .Replace("__READY__", BookmarkletMessage.ReadyType)
      .Replace("__LIMIT__", BookmarkletMessage.MaxTextLength.ToString(System.Globalization.CultureInfo.InvariantCulture));

    // The browser percent-decodes a javascript: URL before running it, so a literal % or # would break the code.
    return "javascript:" + Uri.EscapeDataString(script);
  }
}
