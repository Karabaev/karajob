using Karajob.Web.Components.Common;
using Karajob.Web.Components.Companies;
using Microsoft.AspNetCore.Components.Web;
using Bunit;
using Karajob.Application.Catalogs;
using Karajob.Application.Companies;
using Karajob.Application.Persistence;
using Karajob.Application.Users;
using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Users;
using Karajob.Tests.Application;
using Karajob.Tests.Application.Companies;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Karajob.Tests.Web.Components.Companies;

public abstract class CompanyWebFixture : IAsyncLifetime
{
  protected BunitContext Context { get; } = new();
  protected SqliteTestDatabase Database { get; private set; } = null!;
  protected CompanyService Service { get; private set; } = null!;
  protected CatalogService Catalogs { get; private set; } = null!;
  internal StubSiteIconReader IconReader { get; } = new();

  protected static CompanyInput Input(string slug, string name)
  {
    return new CompanyInput(slug, name, null, null, [], [], []);
  }

  protected IRenderedComponent<CompanyPage> RenderCompanyPage(string slug = "pixel-forge")
  {
    var cut = Context.Render<CompanyPage>(p => p.Add(c => c.Slug, slug));
    cut.WaitForElement(".company-name .inline-text-display");
    return cut;
  }

  protected static void CommitName(IRenderedComponent<CompanyPage> cut, string name)
  {
    cut.Find(".company-name .inline-text-display").Click();
    cut.Find(".company-name .inline-text-input input").Input(name);
    cut.Find(".company-name .inline-text-input input").KeyDown(Key.Enter);
  }

  protected static void CommitMarkdown(IRenderedComponent<CompanyPage> cut, string field, string text)
  {
    cut.Find($"{field} textarea").Input(text);
    cut.WaitForElement($"{field} .commit-field-save").Click();
  }

  protected async Task<CompanyDetails> WaitForCompanyAsync(Func<CompanyDetails, bool> done, string slug = "pixel-forge")
  {
    var deadline = DateTime.UtcNow.AddSeconds(3);
    var found = await ReadAsync(() => Service.FindBySlugAsync(slug));
    while (DateTime.UtcNow < deadline && (found is null || !done(found)))
    {
      await Task.Delay(50);
      found = await ReadAsync(() => Service.FindBySlugAsync(slug));
    }

    Assert.NotNull(found);
    Assert.True(done(found), "The company was not saved as expected.");
    return found;
  }

  // The test database is one connection; reading on the renderer's thread keeps it from being used while the page saves.
  private Task<T> ReadAsync<T>(Func<Task<T>> read)
  {
    return Context.Renderer.Dispatcher.InvokeAsync(read);
  }

  public async Task InitializeAsync()
  {
    Database = await SqliteTestDatabase.CreateAsync();
    Service = TestDbContextFactory.CreateCompanyService(Database, SeedData.OwnerId, IconReader);
    Catalogs = TestDbContextFactory.CreateCatalogService(Database, SeedData.OwnerId);
    Context.Services.AddSingleton<IKarajobDbContextFactory>(new TestDbContextFactory(Database, SeedData.OwnerId));
    Context.Services.AddSingleton<ICurrentUser>(new FixedCurrentUser(SeedData.OwnerId));
    Context.Services.AddSingleton(TimeProvider.System);
    Context.Services.AddScoped<UserDates>();
    Context.Services.AddSingleton(Service);
    Context.Services.AddSingleton(Catalogs);
  }

  // MudBlazor services are IAsyncDisposable only, and xUnit v2 disposes test classes synchronously.
  public async Task DisposeAsync()
  {
    await Context.DisposeAsync();
    await Database.DisposeAsync();
  }

  protected CompanyWebFixture()
  {
    Context.JSInterop.Mode = JSRuntimeMode.Loose;
    Context.Services.AddMudServices();
    Context.Services.AddLocalization();
  }
}
