using System.Net;
using Karajob.Infrastructure.Scanning;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Infrastructure.Scanning;

public class JsonLdJobPostingReaderWebsiteTests
{
  // A company is matched by domain, so a shared profile host would merge unrelated employers.
  [Theory]
  [InlineData("""{"sameAs":"https://x.com/acme"}""", null)]
  [InlineData("""{"sameAs":"https://www.facebook.com/acme","url":"https://acme.example.com"}""", "https://acme.example.com")]
  [InlineData("""{"sameAs":["https://twitter.com/acme","https://acme.example.com"]}""", "https://acme.example.com")]
  [InlineData("""{"sameAs":"https://en.wikipedia.org/wiki/Acme","url":"https://github.com/acme"}""", null)]
  [InlineData("""{"sameAs":"https://netflix.com"}""", "https://netflix.com")]
  public async Task ReadAsync_SocialProfile_IsNotTheCompanyWebsite(string organization, string? expected)
  {
    var html = $$"""<script type="application/ld+json">{"@type":"JobPosting","hiringOrganization":{{organization}}}</script>""";
    var handler = new FakeAtsHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) });
    var reader = new JsonLdJobPostingReader(new HttpClient(handler), NullLogger<JsonLdJobPostingReader>.Instance);

    var page = await reader.ReadAsync("https://jobs.example.com/1");

    Assert.Equal(expected, page!.CompanyWebsite);
  }
}
