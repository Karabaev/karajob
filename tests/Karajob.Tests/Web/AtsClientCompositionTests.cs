using Karajob.Application.Scanning;
using Karajob.Domain.Companies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Karajob.Tests.Web;

public class AtsClientCompositionTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
  [Theory]
  [InlineData(AtsProvider.Greenhouse)]
  [InlineData(AtsProvider.Lever)]
  [InlineData(AtsProvider.Ashby)]
  [InlineData(AtsProvider.Workable)]
  [InlineData(AtsProvider.SmartRecruiters)]
  public void Host_ResolvesClientForEveryProvider(AtsProvider provider)
  {
    using var scope = factory.Services.CreateScope();

    var clients = scope.ServiceProvider.GetRequiredService<AtsClients>();

    Assert.Equal(provider, clients.For(provider).Provider);
  }

  [Fact]
  public void Host_CoversEveryDefinedProvider()
  {
    using var scope = factory.Services.CreateScope();
    var clients = scope.ServiceProvider.GetRequiredService<AtsClients>();

    foreach (var provider in Enum.GetValues<AtsProvider>())
    {
      Assert.Equal(provider, clients.For(provider).Provider);
    }
  }

  [Fact]
  public void Host_ResolvesJobFeedAndPostingPageReaders()
  {
    using var scope = factory.Services.CreateScope();

    Assert.NotNull(scope.ServiceProvider.GetRequiredService<IJobFeedReader>());
    Assert.NotNull(scope.ServiceProvider.GetRequiredService<IJobPostingPageReader>());
  }

  [Fact]
  public void Host_ResolvesSmartRecruitersDescriptionReader()
  {
    using var scope = factory.Services.CreateScope();

    var reader = scope.ServiceProvider.GetRequiredService<IAtsDescriptionReader>();

    Assert.Equal(AtsProvider.SmartRecruiters, reader.Provider);
  }
}
