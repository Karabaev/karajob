using Karajob.Application.Notifications;
using Karajob.Application.Resources;
using Microsoft.Extensions.Localization;

namespace Karajob.Tests.Application.Notifications;

public class ScanDigestTests
{
  private const string BaseUrl = "https://karajob.example.com";

  [Fact]
  public void Build_OversizedTitleAndPostingUrl_EveryMessageStaysWithinTheLimitAndKeepsTheCardLink()
  {
    var card = new DigestCard(Guid.NewGuid(), new string('C', 5000), new string('T', 5000), "https://example.com/?q=" + new string('&', 5000));

    var messages = Build([card]);

    Assert.All(messages, m => Assert.True(m.Length <= ScanDigest.MaxMessageLength, $"Message has {m.Length} characters."));
    Assert.Contains(messages, m => m.Contains($"{BaseUrl}/vacancies/{card.VacancyId}"));
  }

  [Fact]
  public void Build_OversizedCardNextToNormalCards_NormalCardsAreUntouched()
  {
    var normal = new DigestCard(Guid.NewGuid(), "Acme", "Unity Developer", "https://example.com/1");
    var oversized = new DigestCard(Guid.NewGuid(), "Big", new string('T', 9000), "https://example.com/" + new string('x', 9000));

    var messages = Build([normal, oversized]);

    Assert.All(messages, m => Assert.True(m.Length <= ScanDigest.MaxMessageLength));
    Assert.Contains(messages, m => m.Contains("Unity Developer") && m.Contains("https://example.com/1"));
  }

  [Fact]
  public void Build_NoCards_ReturnsNoMessages()
  {
    var messages = Build([]);

    Assert.Empty(messages);
  }

  [Fact]
  public void Build_SingleCard_ContainsCompanyTitleCardLinkAndPostingUrl()
  {
    var card = new DigestCard(Guid.NewGuid(), "Acme", "Unity Developer", "https://boards.greenhouse.io/acme/jobs/1");

    var message = Assert.Single(Build([card]));

    Assert.Contains("Acme", message);
    Assert.Contains("Unity Developer", message);
    Assert.Contains($"{BaseUrl}/vacancies/{card.VacancyId}", message);
    Assert.Contains("https://boards.greenhouse.io/acme/jobs/1", message);
  }

  [Fact]
  public void Build_BaseUrlWithTrailingSlash_DoesNotDoubleTheSlash()
  {
    var card = new DigestCard(Guid.NewGuid(), "Acme", "Unity Developer", "https://example.com/1");

    var message = Assert.Single(ScanDigest.Build([card], BaseUrl + "/", Localizer()));

    Assert.Contains($"https://karajob.example.com/vacancies/{card.VacancyId}", message);
    Assert.DoesNotContain("com//vacancies", message);
  }

  [Fact]
  public void Build_HtmlSpecialCharsInCompanyAndTitle_AreEscaped()
  {
    var card = new DigestCard(Guid.NewGuid(), "A&B <Games>", "C# & <b>Unity</b>", "https://example.com/1");

    var message = Assert.Single(Build([card]));

    Assert.Contains("A&amp;B &lt;Games&gt;", message);
    Assert.Contains("C# &amp; &lt;b&gt;Unity&lt;/b&gt;", message);
    Assert.DoesNotContain("<Games>", message);
    Assert.DoesNotContain("<b>Unity</b>", message);
  }

  [Fact]
  public void Build_UrlWithAmpersandAndQuote_CannotBreakOutOfHref()
  {
    var card = new DigestCard(Guid.NewGuid(), "Acme", "Dev", "https://example.com/j?a=1&b=2&q=\"x\"");

    var message = Assert.Single(Build([card]));

    Assert.Contains("a=1&amp;b=2", message);
    Assert.DoesNotContain("q=\"x\"", message);
  }

  [Fact]
  public void Build_ManyCards_SplitsIntoMessagesWithinTelegramLimit()
  {
    var cards = ManyCards(200);

    var messages = Build(cards);

    Assert.True(messages.Count > 1);
    Assert.All(messages, m => Assert.True(m.Length <= ScanDigest.MaxMessageLength, $"message length {m.Length}"));
  }

  [Fact]
  public void Build_ManyCards_NeverSplitsACardAcrossMessages()
  {
    var cards = ManyCards(200);

    var messages = Build(cards);

    foreach (var card in cards)
    {
      var holders = messages.Where(m => m.Contains(card.Title)).ToList();
      var holder = Assert.Single(holders);
      Assert.Contains($"/vacancies/{card.VacancyId}", holder);
      Assert.Contains(card.Url, holder);
      Assert.Contains(card.CompanyName, holder);
    }
  }

  [Fact]
  public void Build_ManyCards_KeepsAllCardsInOrder()
  {
    var cards = ManyCards(200);

    var joined = string.Concat(Build(cards));

    var positions = cards.Select(c => joined.IndexOf(c.Title, StringComparison.Ordinal)).ToList();
    Assert.All(positions, p => Assert.True(p >= 0));
    Assert.Equal(positions.Order().ToList(), positions);
  }

  [Fact]
  public void Build_FewCards_ReturnsSingleMessage()
  {
    var messages = Build(ManyCards(3));

    Assert.Single(messages);
  }

  private static List<DigestCard> ManyCards(int count)
  {
    return Enumerable.Range(0, count)
      .Select(i => new DigestCard(
        Guid.NewGuid(),
        $"Company {i:D4}",
        $"Title {i:D4} {new string('x', 60)}",
        $"https://boards.greenhouse.io/acme/jobs/{i:D4}"))
      .ToList();
  }

  private static IReadOnlyList<string> Build(IReadOnlyList<DigestCard> cards)
  {
    return ScanDigest.Build(cards, BaseUrl, Localizer());
  }

  private static IStringLocalizer<NotificationMessages> Localizer()
  {
    return TestLocalizer.For<NotificationMessages>();
  }
}
