using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Karajob.Infrastructure.Scanning;
using Microsoft.Extensions.Logging.Abstractions;

namespace Karajob.Tests.Infrastructure.Scanning;

public static class AtsFixtures
{
  public const string GreenhouseFile = "greenhouse-jobs.json";
  public const string LeverPage1 = "lever-postings-page1.json";
  public const string LeverPage2 = "lever-postings-page2.json";
  public const string AshbyFile = "ashby-job-board.json";
  public const string WorkableFile = "workable-account.json";
  public const string SmartRecruitersPage1 = "smartrecruiters-postings-page1.json";
  public const string SmartRecruitersPage2 = "smartrecruiters-postings-page2.json";
  public const string SmartRecruitersPosting = "smartrecruiters-posting.json";

  public static string Read(string fileName)
  {
    var name = $"Scanning.Fixtures.{fileName}";
    using var stream = typeof(AtsFixtures).Assembly.GetManifestResourceStream(name)
      ?? throw new InvalidOperationException($"Embedded fixture {name} not found.");
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }

  public static FakeAtsHandler HandlerFor(AtsProvider provider)
  {
    return provider switch
    {
      AtsProvider.Greenhouse => FakeAtsHandler.Json(Read(GreenhouseFile)),
      AtsProvider.Lever => FakeAtsHandler.Json(Read(LeverPage1)),
      AtsProvider.Ashby => FakeAtsHandler.Json(Read(AshbyFile)),
      AtsProvider.Workable => FakeAtsHandler.Json(Read(WorkableFile)),
      AtsProvider.SmartRecruiters => FakeAtsHandler.Sequence(Read(SmartRecruitersPage1), Read(SmartRecruitersPage2)),
      _ => throw new ArgumentOutOfRangeException(nameof(provider))
    };
  }

  public static IAtsClient ClientFor(AtsProvider provider, FakeAtsHandler handler)
  {
    var http = new HttpClient(handler);
    return provider switch
    {
      AtsProvider.Greenhouse => new GreenhouseClient(http, NullLogger<GreenhouseClient>.Instance),
      AtsProvider.Lever => new LeverClient(http, NullLogger<LeverClient>.Instance),
      AtsProvider.Ashby => new AshbyClient(http, NullLogger<AshbyClient>.Instance),
      AtsProvider.Workable => new WorkableClient(http, NullLogger<WorkableClient>.Instance),
      AtsProvider.SmartRecruiters => new SmartRecruitersClient(http, NullLogger<SmartRecruitersClient>.Instance),
      _ => throw new ArgumentOutOfRangeException(nameof(provider))
    };
  }

  public static GreenhouseClient Greenhouse(FakeAtsHandler handler) => new(new HttpClient(handler), NullLogger<GreenhouseClient>.Instance);
  public static LeverClient Lever(FakeAtsHandler handler) => new(new HttpClient(handler), NullLogger<LeverClient>.Instance);
  public static AshbyClient Ashby(FakeAtsHandler handler) => new(new HttpClient(handler), NullLogger<AshbyClient>.Instance);
  public static WorkableClient Workable(FakeAtsHandler handler) => new(new HttpClient(handler), NullLogger<WorkableClient>.Instance);
  public static SmartRecruitersClient SmartRecruiters(FakeAtsHandler handler) => new(new HttpClient(handler), NullLogger<SmartRecruitersClient>.Instance);
}
