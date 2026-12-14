using System.Text.Json;
using Karajob.Application.Companies;
using Karajob.Application.Users;
using Karajob.Infrastructure.Persistence;
using Karajob.Tests.Application.Companies;
using Karajob.Web.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Karajob.Tests.Web.Mcp;

public class McpCompanyToolsTests : IDisposable
{
  private const string GetTool = "get_company";
  private const string UpsertTool = "upsert_company";
  private const string AddProjectTool = "add_company_project";

  private readonly string root = Path.Combine(Path.GetTempPath(), "karajob-web-mcp-companies-" + Guid.NewGuid().ToString("N"));
  private readonly WebApplicationFactory<Program> factory;

  [Fact]
  public async Task ListTools_ValidToken_ContainsCompanyTools()
  {
    await using var client = await ConnectAsync();

    var tools = await client.ListToolsAsync();

    Assert.Contains(tools, t => t.Name == UpsertTool);
    Assert.Contains(tools, t => t.Name == AddProjectTool);
    Assert.Contains(tools, t => t.Name == GetTool);
  }

  [Fact]
  public async Task GetCompany_ExistingCompany_ReturnsStructuredProfileWithProjects()
  {
    await using var client = await ConnectAsync();
    await client.CallToolAsync(UpsertTool, new Dictionary<string, object?>
    {
      ["name"] = "Acme Games",
      ["website"] = "https://acme.com",
      ["description"] = "Makes games",
      ["aliases"] = new[] { "ACME" },
      ["locations"] = new[] { "EU" },
      ["careersUrl"] = "https://boards.greenhouse.io/acme",
    });
    await client.CallToolAsync(AddProjectTool, new Dictionary<string, object?>
    {
      ["companySlug"] = "acme-games",
      ["name"] = "Dragon Quest",
      ["status"] = "InDevelopment",
      ["engine"] = "Unity",
    });

    var result = await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["name"] = "ACME" });

    var content = StructuredOf(result);
    Assert.True(content.GetProperty("exists").GetBoolean());
    var company = content.GetProperty("company");
    Assert.Equal("acme-games", company.GetProperty("slug").GetString());
    Assert.Equal("Acme Games", company.GetProperty("name").GetString());
    Assert.Equal("https://acme.com", company.GetProperty("website").GetString());
    Assert.Equal("https://boards.greenhouse.io/acme", company.GetProperty("careersUrl").GetString());
    Assert.Equal("Makes games", company.GetProperty("description").GetString());
    Assert.Equal("acme.com", Assert.Single(company.GetProperty("domains").EnumerateArray()).GetString());
    Assert.Equal("acme", Assert.Single(company.GetProperty("aliases").EnumerateArray()).GetString());
    Assert.Equal("EU", Assert.Single(company.GetProperty("locations").EnumerateArray()).GetString());
    Assert.True(company.GetProperty("needsReview").GetBoolean());
    Assert.False(company.GetProperty("isBlacklisted").GetBoolean());
    var project = Assert.Single(company.GetProperty("projects").EnumerateArray());
    Assert.Equal("Dragon Quest", project.GetProperty("name").GetString());
    Assert.Equal("Unity", project.GetProperty("engineName").GetString());
    Assert.Equal("InDevelopment", project.GetProperty("status").GetString());
  }

  [Fact]
  public async Task GetCompany_UnknownCompany_ReturnsNotExisting()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["name"] = "Nobody Here" });

    var content = StructuredOf(result);
    Assert.False(content.GetProperty("exists").GetBoolean());
    Assert.True(!content.TryGetProperty("company", out var company) || company.ValueKind == JsonValueKind.Null);
  }

  [Fact]
  public async Task GetCompany_DomainConflict_ReturnsErrorNamingExistingCompany()
  {
    await using var client = await ConnectAsync();
    await client.CallToolAsync(UpsertTool, new Dictionary<string, object?>
    {
      ["name"] = "Lookup Studio",
      ["slug"] = "ls-slug",
      ["website"] = "https://lookup-studio.example",
    });

    var result = await client.CallToolAsync(GetTool, new Dictionary<string, object?>
    {
      ["name"] = "Lookup Studio",
      ["website"] = "https://other.example",
    });

    Assert.True(result.IsError);
    var text = TextOf(result);
    Assert.Contains("Lookup Studio", text);
    Assert.Contains("ls-slug", text);
  }

  [Fact]
  public async Task UpsertCompany_NewCompany_ReturnsStructuredResultAndStoresIt()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(UpsertTool, new Dictionary<string, object?>
    {
      ["name"] = "Acme Games",
      ["website"] = "https://acme.com",
      ["description"] = "Makes games",
      ["domains"] = new[] { "acme.io" },
      ["aliases"] = new[] { "ACME" },
      ["locations"] = new[] { "EU", "Narnia" },
      ["careersUrl"] = "https://boards.greenhouse.io/acme",
    });

    var content = StructuredOf(result);
    Assert.Equal("acme-games", content.GetProperty("slug").GetString());
    Assert.Equal("Acme Games", content.GetProperty("name").GetString());
    Assert.Equal("Created", content.GetProperty("outcome").GetString());
    Assert.True(content.GetProperty("needsReview").GetBoolean());
    var warning = Assert.Single(content.GetProperty("warnings").EnumerateArray());
    Assert.Contains("Narnia", warning.GetString());
    var company = await FindAsync("acme-games");
    Assert.Equal(company.Id, content.GetProperty("companyId").GetGuid());
    Assert.Equal("Makes games", company.Description);
    Assert.Equal(["acme.com", "acme.io"], company.Domains);
    Assert.Equal(["acme"], company.Aliases);
    Assert.Single(company.LocationIds);
    Assert.Equal("https://boards.greenhouse.io/acme", company.CareersUrl);
  }

  [Fact]
  public async Task UpsertCompany_DomainConflict_ReturnsErrorNamingExistingCompany()
  {
    await using var client = await ConnectAsync();
    await client.CallToolAsync(UpsertTool, new Dictionary<string, object?>
    {
      ["name"] = "Conflict Studio",
      ["slug"] = "cs-slug",
      ["website"] = "https://conflict-studio.example",
    });

    var result = await client.CallToolAsync(UpsertTool, new Dictionary<string, object?>
    {
      ["name"] = "Conflict Studio",
      ["website"] = "https://other.example",
    });

    Assert.True(result.IsError);
    var text = TextOf(result);
    Assert.Contains("Conflict Studio", text);
    Assert.Contains("cs-slug", text);
  }

  [Fact]
  public async Task UpsertCompany_LinkedInUrl_StoresIt()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(UpsertTool, new Dictionary<string, object?>
    {
      ["name"] = "Acme Games",
      ["linkedInUrl"] = "https://www.linkedin.com/company/acme",
    });

    StructuredOf(result);
    Assert.Equal("https://www.linkedin.com/company/acme", (await FindAsync("acme-games")).LinkedInUrl);
  }

  [Fact]
  public async Task UpsertCompany_InvalidLinkedInUrl_ReturnsError()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(UpsertTool, new Dictionary<string, object?>
    {
      ["name"] = "Acme Games",
      ["linkedInUrl"] = "https://example.com/company/acme",
    });

    Assert.True(result.IsError);
  }

  [Fact]
  public async Task GetCompany_CompanyWithLinkedInUrl_ReturnsIt()
  {
    await using var client = await ConnectAsync();
    using (var scope = factory.Services.CreateScope())
    {
      scope.ServiceProvider.GetRequiredService<ProfileCurrentUser>().SetUserId(SeedData.OwnerId);
      await scope.ServiceProvider.GetRequiredService<CompanyService>().CreateAsync(new CompanyInput(
        "acme-games", "Acme Games", null, null, [], [], [], LinkedInUrl: "https://www.linkedin.com/company/acme"));
    }

    var result = await client.CallToolAsync(GetTool, new Dictionary<string, object?> { ["name"] = "Acme Games" });

    var company = StructuredOf(result).GetProperty("company");
    Assert.Equal("https://www.linkedin.com/company/acme", company.GetProperty("linkedInUrl").GetString());
  }

  [Fact]
  public async Task AddCompanyProject_ExistingCompany_ReturnsStructuredResultAndStoresIt()
  {
    await using var client = await ConnectAsync();
    await client.CallToolAsync(UpsertTool, new Dictionary<string, object?> { ["name"] = "Acme Games" });

    var result = await client.CallToolAsync(AddProjectTool, new Dictionary<string, object?>
    {
      ["companySlug"] = "acme-games",
      ["name"] = "Dragon Quest",
      ["status"] = "InDevelopment",
      ["engine"] = "Frostbite",
      ["genre"] = "RPG",
      ["url"] = "https://dragon.example",
    });

    var content = StructuredOf(result);
    Assert.Equal("acme-games", content.GetProperty("companySlug").GetString());
    Assert.Equal("Dragon Quest", content.GetProperty("name").GetString());
    Assert.Equal("Created", content.GetProperty("outcome").GetString());
    var warning = Assert.Single(content.GetProperty("warnings").EnumerateArray());
    Assert.Contains("Frostbite", warning.GetString());
    var project = Assert.Single((await FindAsync("acme-games")).Projects);
    Assert.Equal(project.Id, content.GetProperty("projectId").GetGuid());
    Assert.Equal("RPG", project.Genre);
    Assert.Equal("https://dragon.example", project.Url);
  }

  [Fact]
  public async Task AddCompanyProject_UnknownCompany_ReturnsErrorWithMessage()
  {
    await using var client = await ConnectAsync();

    var result = await client.CallToolAsync(AddProjectTool, new Dictionary<string, object?>
    {
      ["companySlug"] = "nobody-here",
      ["name"] = "Dragon Quest",
      ["status"] = "Released",
    });

    Assert.True(result.IsError);
    Assert.Contains("nobody-here", TextOf(result));
  }

  public void Dispose()
  {
    factory.Dispose();
    if (Directory.Exists(root))
    {
      Directory.Delete(root, recursive: true);
    }
  }

  private static JsonElement StructuredOf(CallToolResult result)
  {
    Assert.NotEqual(true, result.IsError);
    Assert.NotNull(result.StructuredContent);
    return result.StructuredContent.Value;
  }

  private static string TextOf(CallToolResult result)
  {
    return string.Join(" ", result.Content.OfType<TextContentBlock>().Select(b => b.Text));
  }

  private async Task<McpClient> ConnectAsync()
  {
    string token;
    using (var scope = factory.Services.CreateScope())
    {
      var users = scope.ServiceProvider.GetRequiredService<UserService>();
      var profile = await users.CreateAsync(new UserInput("Companies", "#26a69a"));
      token = await users.IssueApiTokenAsync(profile.Id);
    }

    var httpClient = ProfileClient.CreateClient(factory);
    var transport = new HttpClientTransport(
      new HttpClientTransportOptions
      {
        Endpoint = new Uri(httpClient.BaseAddress!, "/mcp"),
        TransportMode = HttpTransportMode.StreamableHttp,
        AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + token },
      },
      httpClient);
    return await McpClient.CreateAsync(transport);
  }

  private async Task<CompanyDetails> FindAsync(string slug)
  {
    using var scope = factory.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<ProfileCurrentUser>().SetUserId(SeedData.OwnerId);
    var company = await scope.ServiceProvider.GetRequiredService<CompanyService>().FindBySlugAsync(slug);
    Assert.NotNull(company);
    return company;
  }

  public McpCompanyToolsTests()
  {
    factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
      .UseSetting("Files:RootDirectory", root)
      .ConfigureTestServices(services => services.AddSingleton<ISiteIconReader>(new StubSiteIconReader())));
  }
}
