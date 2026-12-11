using Karajob.Application.Applications;
using Karajob.Application.Catalogs;
using Karajob.Application.Companies;
using Karajob.Application.Cvs;
using Karajob.Application.JobBoards;
using Karajob.Application.Goals;
using Karajob.Application.Tracks;
using Karajob.Application.Transfer;
using Karajob.Application.MasterProfiles;
using Karajob.Application.Metrics;
using Karajob.Application.Notifications;
using Karajob.Application.Scanning;
using Karajob.Application.SearchContexts;
using Karajob.Application.Users;
using Karajob.Application.Vacancies;
using Karajob.Application.WeeklyReviews;
using Karajob.Domain.Common;
using Karajob.Infrastructure.Companies;
using Karajob.Infrastructure.Cvs;
using Karajob.Infrastructure.Files;
using Karajob.Infrastructure.Persistence;
using Karajob.Infrastructure.Scanning;
using Karajob.Infrastructure.Telegram;
using Karajob.Infrastructure.Vacancies;
using Karajob.Web.Components;
using Karajob.Web.Components.Common;
using Karajob.Web.Cvs;
using Karajob.Web.Mcp;
using Karajob.Web.Persistence;
using Karajob.Web.Scanning;
using Karajob.Web.Telegram;
using Karajob.Web.Transfer;
using Karajob.Web.Users;
using Karajob.Web.Vacancies;
using Microsoft.AspNetCore.Authentication;
using MudBlazor.Services;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
  .AddInteractiveServerComponents()
  // Each keystroke in the master profile editor sends the whole text; the 32 KB default drops the circuit
  // at ~16k Cyrillic characters, while the profile has no length limit.
  .AddHubOptions(options => options.MaximumReceiveMessageSize = 2 * 1024 * 1024);
builder.Services.AddMudServices(config =>
{
  config.SnackbarConfiguration.ShowTransitionDuration = 250;
  config.SnackbarConfiguration.HideTransitionDuration = 250;
  config.SnackbarConfiguration.VisibleStateDuration = 2500;
  config.SnackbarConfiguration.RequireInteraction = false;
});
builder.Services.AddLocalization();

var defaultCulture = builder.Configuration["Localization:DefaultCulture"]
  ?? throw new InvalidOperationException("Configuration value 'Localization:DefaultCulture' is missing.");
var supportedCultures = new[] { "en", "ru" };
if (!supportedCultures.Contains(defaultCulture))
{
  throw new InvalidOperationException($"Localization:DefaultCulture must be one of: {string.Join(", ", supportedCultures)}.");
}

// In Docker the default key ring lives inside the container and is lost on recreation.
var keysDirectory = builder.Configuration["DataProtection:KeysDirectory"];
if (!string.IsNullOrWhiteSpace(keysDirectory))
{
  builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysDirectory));
}

var databaseOptions = builder.Configuration.GetRequiredSection(DatabaseOptions.SectionName).Get<DatabaseOptions>()
  ?? throw new InvalidOperationException($"Configuration section '{DatabaseOptions.SectionName}' is empty.");
builder.Services.AddKarajobPersistence(databaseOptions);
var backupOptions = builder.Configuration.GetRequiredSection(BackupOptions.SectionName).Get<BackupOptions>()
  ?? throw new InvalidOperationException($"Configuration section '{BackupOptions.SectionName}' is empty.");
builder.Services.AddKarajobDailyBackup(databaseOptions, backupOptions);
if (databaseOptions.Provider == DatabaseOptions.SqliteProvider)
{
  builder.Services.AddHostedService<DailyBackupHostedService>();
}
builder.Services.AddProfileAuthentication();
builder.Services.AddAuthentication()
  .AddScheme<AuthenticationSchemeOptions, ApiTokenAuthenticationHandler>(ApiTokenAuthenticationHandler.Scheme, null);
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<SearchGoalService>();
builder.Services.AddScoped<MasterProfileService>();
builder.Services.AddScoped<CompanyService>();
builder.Services.AddScoped<CompanyImportParser>();
builder.Services.AddScoped<CompanyImportService>();
builder.Services.AddScoped<CompanyUpsertService>();
builder.Services.AddScoped<JobBoardService>();
builder.Services.AddScoped<TrackService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<VacancyService>();
builder.Services.AddScoped<IngestService>();
builder.Services.AddScoped<VacancyReadService>();
builder.Services.AddScoped<ApplicationService>();
builder.Services.AddHttpClient<IPageTitleReader, HttpPageTitleReader>(client =>
{
  client.Timeout = TimeSpan.FromSeconds(5);
  client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Karajob/1.0)");
  client.DefaultRequestHeaders.Accept.ParseAdd("text/html");
});
builder.Services.AddHttpClient<ISiteIconReader, HttpSiteIconReader>(client =>
{
  client.Timeout = TimeSpan.FromSeconds(5);
  client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Karajob/1.0)");
  client.DefaultRequestHeaders.Accept.ParseAdd("text/html");
});
builder.Services.AddKarajobAtsClients();
var scanOptions = builder.Configuration.GetRequiredSection(ScanOptions.SectionName).Get<ScanOptions>()
  ?? throw new InvalidOperationException($"Configuration section '{ScanOptions.SectionName}' is empty.");
if (scanOptions.IntervalHours <= 0)
{
  throw new InvalidOperationException($"{ScanOptions.SectionName}:{nameof(ScanOptions.IntervalHours)} must be positive.");
}

builder.Services.AddSingleton(scanOptions);
builder.Services.AddScoped<ScanService>();
var telegramOptions = builder.Configuration.GetSection(TelegramOptions.SectionName).Get<TelegramOptions>() ?? new TelegramOptions();
var telegramEnabled = !string.IsNullOrWhiteSpace(telegramOptions.BotToken);
var baseUrl = builder.Configuration[$"{NotificationOptions.SectionName}:{nameof(NotificationOptions.BaseUrl)}"];
var baseUrlValid = Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) && baseUri.Scheme is "http" or "https";
if (telegramEnabled && !baseUrlValid)
{
  throw new InvalidOperationException($"{NotificationOptions.SectionName}:{nameof(NotificationOptions.BaseUrl)} must be an absolute http(s) URL when {TelegramOptions.SectionName}:{nameof(TelegramOptions.BotToken)} is set.");
}

builder.Services.AddSingleton(new NotificationOptions { BaseUrl = baseUrl ?? string.Empty });
builder.Services.AddKarajobTelegram(telegramOptions);
builder.Services.AddSingleton(new TelegramBotStatus(telegramEnabled));
builder.Services.AddScoped<TelegramLinkService>();
if (telegramEnabled)
{
  builder.Services.AddHostedService<TelegramPollingService>();
}

builder.Services.AddScoped<ProfileScanService>();
builder.Services.AddScoped<ScanLogService>();
builder.Services.AddSingleton<IProfileScanRunner, ProfileScanRunner>();
builder.Services.AddSingleton<IScanExecutor, ScopedScanExecutor>();
builder.Services.AddSingleton<ScanCoordinator>();
if (scanOptions.Enabled)
{
  builder.Services.AddHostedService<ScanHostedService>();
}

builder.Services.AddScoped<TrackMetricsService>();
builder.Services.AddScoped<TrackDecisionService>();
builder.Services.AddScoped<WeeklyReviewService>();
builder.Services.AddScoped<TrackReportService>();
builder.Services.AddScoped<UserDates>();
builder.Services.AddScoped<InboxNotifier>();

var cvOptions = builder.Configuration.GetRequiredSection(CvOptions.SectionName).Get<CvOptions>()
  ?? throw new InvalidOperationException($"Configuration section '{CvOptions.SectionName}' is empty.");
if (cvOptions.MaxFileSizeMb <= 0)
{
  throw new InvalidOperationException($"{CvOptions.SectionName}:{nameof(CvOptions.MaxFileSizeMb)} must be positive.");
}
builder.Services.AddSingleton(cvOptions);
var fileStorageOptions = builder.Configuration.GetRequiredSection(FileStorageOptions.SectionName).Get<FileStorageOptions>()
  ?? throw new InvalidOperationException($"Configuration section '{FileStorageOptions.SectionName}' is empty.");
builder.Services.AddKarajobFileStorage(new FileStorageOptions
{
  RootDirectory = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, fileStorageOptions.RootDirectory))
});
var transferOptions = builder.Configuration.GetRequiredSection(TransferOptions.SectionName).Get<TransferOptions>()
  ?? throw new InvalidOperationException($"Configuration section '{TransferOptions.SectionName}' is empty.");
if (transferOptions.MaxImportSizeMb <= 0)
{
  throw new InvalidOperationException($"{TransferOptions.SectionName}:{nameof(TransferOptions.MaxImportSizeMb)} must be positive.");
}
builder.Services.AddSingleton(transferOptions);
builder.Services.AddKarajobCvText();
builder.Services.AddScoped<CvService>();
builder.Services.AddScoped<TagService>();
builder.Services.AddScoped<SearchContextService>();
builder.Services.AddKarajobMcp();

var app = builder.Build();

UserTime.EnsureTimeZoneDatabase();

// Before Run: Kestrel is not listening yet, so no request ever sees an unmigrated schema.
try
{
  await app.Services.InitializeKarajobDatabaseAsync();
}
catch
{
  // Disposing flushes the console logger, so the critical entry with the backup path reaches the log.
  await app.DisposeAsync();
  throw;
}

if (!app.Environment.IsDevelopment())
{
  app.UseExceptionHandler("/Error", createScopeForErrors: true);
  app.UseHsts();
}
var localizationOptions = new RequestLocalizationOptions()
  .SetDefaultCulture(defaultCulture)
  .AddSupportedCultures(supportedCultures)
  .AddSupportedUICultures(supportedCultures);
// The browser Accept-Language must not switch the language: it is a deployment setting.
localizationOptions.RequestCultureProviders.Clear();
app.UseRequestLocalization(localizationOptions);
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseMiddleware<CurrentUserMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
  .AddInteractiveServerRenderMode();
app.MapCvEndpoints();
app.MapTransferEndpoints();
app.MapProfileEndpoints();
app.MapInboxApiEndpoints();
app.MapKarajobMcp();

await app.RunAsync();
