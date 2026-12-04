using Karajob.Application.Notifications;
using Karajob.Application.Resources;
using Karajob.Infrastructure.Persistence;
using Karajob.Domain.Users;
using Karajob.Tests.Application.Tracks;
using Karajob.Tests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Karajob.Tests.Application.Notifications;

// DB-backed: the Telegram columns come from a migration that is added after these tests, so they fail at schema level until then.
public class TelegramLinkServiceTests : IAsyncLifetime
{
  private static readonly DateTime Now = new(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc);
  private const long ChatId = 555001;

  private readonly FixedTimeProvider clock = new(Now);
  private readonly FakeNotifier notifier = new();
  private readonly TelegramBotStatus botStatus = new(true);
  private SqliteTestDatabase database = null!;
  private Guid secondUserId;

  [Fact]
  public async Task StartLinkAsync_ReturnsNonBlankCodeExpiringInFifteenMinutes()
  {
    var start = await ServiceFor(SeedData.OwnerId).StartLinkAsync(SeedData.OwnerId);

    Assert.False(string.IsNullOrWhiteSpace(start.Code));
    Assert.Equal(Now.AddMinutes(15), start.ExpiresAt);
  }

  [Fact]
  public async Task StartLinkAsync_CalledTwice_ReturnsDifferentCodes()
  {
    var service = ServiceFor(SeedData.OwnerId);

    var first = await service.StartLinkAsync(SeedData.OwnerId);
    var second = await service.StartLinkAsync(SeedData.OwnerId);

    Assert.NotEqual(first.Code, second.Code);
  }

  [Fact]
  public async Task StartLinkAsync_DoesNotStoreCodeInClearText()
  {
    var start = await ServiceFor(SeedData.OwnerId).StartLinkAsync(SeedData.OwnerId);

    var user = await LoadUserAsync(SeedData.OwnerId);
    Assert.NotNull(user.TelegramLinkCodeHash);
    Assert.NotEqual(start.Code, user.TelegramLinkCodeHash);
  }

  [Fact]
  public async Task HandleMessageAsync_StartWithValidCode_LinksIssuingProfile()
  {
    var service = ServiceFor(SeedData.OwnerId);
    var start = await service.StartLinkAsync(SeedData.OwnerId);

    await service.HandleMessageAsync(ChatId, $"/start {start.Code}");

    var user = await LoadUserAsync(SeedData.OwnerId);
    Assert.Equal(ChatId, user.TelegramChatId);
    Assert.Equal(Now, user.TelegramLinkedAt);
  }

  [Fact]
  public async Task HandleMessageAsync_StartWithValidCode_SendsConfirmationToThatChat()
  {
    var service = ServiceFor(SeedData.OwnerId);
    var start = await service.StartLinkAsync(SeedData.OwnerId);

    await service.HandleMessageAsync(ChatId, $"/start {start.Code}");

    var message = Assert.Single(notifier.Sent);
    Assert.Equal(ChatId, message.ChatId);
  }

  [Fact]
  public async Task HandleMessageAsync_CodeIssuedByAnotherProfile_LinksOnlyThatProfile()
  {
    var start = await ServiceFor(secondUserId).StartLinkAsync(secondUserId);

    await ServiceFor(SeedData.OwnerId).HandleMessageAsync(ChatId, $"/start {start.Code}");

    Assert.Equal(ChatId, (await LoadUserAsync(secondUserId)).TelegramChatId);
    Assert.Null((await LoadUserAsync(SeedData.OwnerId)).TelegramChatId);
  }

  [Fact]
  public async Task HandleMessageAsync_SameCodeUsedTwice_SecondUseDoesNothing()
  {
    var service = ServiceFor(SeedData.OwnerId);
    var start = await service.StartLinkAsync(SeedData.OwnerId);
    await service.HandleMessageAsync(ChatId, $"/start {start.Code}");

    await service.HandleMessageAsync(ChatId + 1, $"/start {start.Code}");

    Assert.Equal(ChatId, (await LoadUserAsync(SeedData.OwnerId)).TelegramChatId);
    Assert.Single(notifier.Sent);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("hello")]
  [InlineData("/start")]
  [InlineData("/start ")]
  [InlineData("/start unknown-code")]
  [InlineData("/help")]
  public async Task HandleMessageAsync_NotAValidStart_IgnoresMessage(string? text)
  {
    var service = ServiceFor(SeedData.OwnerId);
    await service.StartLinkAsync(SeedData.OwnerId);

    await service.HandleMessageAsync(ChatId, text);

    Assert.Null((await LoadUserAsync(SeedData.OwnerId)).TelegramChatId);
    Assert.Empty(notifier.Sent);
  }

  [Fact]
  public async Task HandleMessageAsync_CodeWithoutStartCommand_IsIgnored()
  {
    var service = ServiceFor(SeedData.OwnerId);
    var start = await service.StartLinkAsync(SeedData.OwnerId);

    await service.HandleMessageAsync(ChatId, start.Code);

    Assert.Null((await LoadUserAsync(SeedData.OwnerId)).TelegramChatId);
    Assert.Empty(notifier.Sent);
  }

  [Fact]
  public async Task HandleMessageAsync_ExpiredCode_IsIgnored()
  {
    var service = ServiceFor(SeedData.OwnerId);
    var start = await service.StartLinkAsync(SeedData.OwnerId);
    clock.UtcNow = Now.AddMinutes(16);

    await service.HandleMessageAsync(ChatId, $"/start {start.Code}");

    Assert.Null((await LoadUserAsync(SeedData.OwnerId)).TelegramChatId);
    Assert.Empty(notifier.Sent);
  }

  [Fact]
  public async Task HandleMessageAsync_CodeReplacedByNewStart_OldCodeIsIgnored()
  {
    var service = ServiceFor(SeedData.OwnerId);
    var old = await service.StartLinkAsync(SeedData.OwnerId);
    await service.StartLinkAsync(SeedData.OwnerId);

    await service.HandleMessageAsync(ChatId, $"/start {old.Code}");

    Assert.Null((await LoadUserAsync(SeedData.OwnerId)).TelegramChatId);
    Assert.Empty(notifier.Sent);
  }

  [Fact]
  public async Task HandleMessageAsync_CodeReplacedByNewStart_NewCodeLinks()
  {
    var service = ServiceFor(SeedData.OwnerId);
    await service.StartLinkAsync(SeedData.OwnerId);
    var current = await service.StartLinkAsync(SeedData.OwnerId);

    await service.HandleMessageAsync(ChatId, $"/start {current.Code}");

    Assert.Equal(ChatId, (await LoadUserAsync(SeedData.OwnerId)).TelegramChatId);
  }

  [Fact]
  public async Task UnlinkAsync_Linked_ClearsChatAndLinkedAt()
  {
    var service = ServiceFor(SeedData.OwnerId);
    var start = await service.StartLinkAsync(SeedData.OwnerId);
    await service.HandleMessageAsync(ChatId, $"/start {start.Code}");

    await service.UnlinkAsync(SeedData.OwnerId);

    var user = await LoadUserAsync(SeedData.OwnerId);
    Assert.Null(user.TelegramChatId);
    Assert.Null(user.TelegramLinkedAt);
  }

  [Fact]
  public async Task UnlinkAsync_PendingCode_CodeNoLongerWorks()
  {
    var service = ServiceFor(SeedData.OwnerId);
    var start = await service.StartLinkAsync(SeedData.OwnerId);

    await service.UnlinkAsync(SeedData.OwnerId);
    await service.HandleMessageAsync(ChatId, $"/start {start.Code}");

    Assert.Null((await LoadUserAsync(SeedData.OwnerId)).TelegramChatId);
  }

  [Fact]
  public async Task UnlinkAsync_OneProfile_DoesNotAffectOther()
  {
    var ownerStart = await ServiceFor(SeedData.OwnerId).StartLinkAsync(SeedData.OwnerId);
    var secondStart = await ServiceFor(secondUserId).StartLinkAsync(secondUserId);
    await ServiceFor(SeedData.OwnerId).HandleMessageAsync(ChatId, $"/start {ownerStart.Code}");
    await ServiceFor(SeedData.OwnerId).HandleMessageAsync(ChatId + 1, $"/start {secondStart.Code}");

    await ServiceFor(SeedData.OwnerId).UnlinkAsync(SeedData.OwnerId);

    Assert.Null((await LoadUserAsync(SeedData.OwnerId)).TelegramChatId);
    Assert.Equal(ChatId + 1, (await LoadUserAsync(secondUserId)).TelegramChatId);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task GetStatusAsync_Enabled_ReflectsNotifier(bool enabled)
  {
    notifier.IsEnabled = enabled;

    var status = await ServiceFor(SeedData.OwnerId).GetStatusAsync(SeedData.OwnerId);

    Assert.Equal(enabled, status.Enabled);
  }

  [Fact]
  public async Task GetStatusAsync_BotActive_ReportsStateUsernameAndName()
  {
    botStatus.MarkActive("karajob_bot", "Karajob");

    var status = await ServiceFor(SeedData.OwnerId).GetStatusAsync(SeedData.OwnerId);

    Assert.Equal(TelegramBotState.Active, status.BotState);
    Assert.Equal("karajob_bot", status.BotUsername);
    Assert.Equal("Karajob", status.BotName);
    Assert.Null(status.BotError);
  }

  [Fact]
  public async Task GetStatusAsync_BotFailed_ReportsError()
  {
    botStatus.MarkFailed("boom");

    var status = await ServiceFor(SeedData.OwnerId).GetStatusAsync(SeedData.OwnerId);

    Assert.Equal(TelegramBotState.Failed, status.BotState);
    Assert.Equal("boom", status.BotError);
  }

  [Fact]
  public async Task GetStatusAsync_FreshProfile_IsNotLinkedAndHasNoPendingCode()
  {
    var status = await ServiceFor(SeedData.OwnerId).GetStatusAsync(SeedData.OwnerId);

    Assert.False(status.Linked);
    Assert.Null(status.LinkedAt);
    Assert.Null(status.PendingCode);
    Assert.Null(status.PendingCodeExpiresAt);
  }

  [Fact]
  public async Task GetStatusAsync_CodePending_ReportsExpiryButNeverTheCode()
  {
    var service = ServiceFor(SeedData.OwnerId);
    await service.StartLinkAsync(SeedData.OwnerId);

    var status = await service.GetStatusAsync(SeedData.OwnerId);

    Assert.False(status.Linked);
    Assert.Null(status.PendingCode);
    Assert.Equal(Now.AddMinutes(15), status.PendingCodeExpiresAt);
  }

  [Fact]
  public async Task GetStatusAsync_Linked_ReportsLinkedAtAndNoPendingCode()
  {
    var service = ServiceFor(SeedData.OwnerId);
    var start = await service.StartLinkAsync(SeedData.OwnerId);
    await service.HandleMessageAsync(ChatId, $"/start {start.Code}");

    var status = await service.GetStatusAsync(SeedData.OwnerId);

    Assert.True(status.Linked);
    Assert.Equal(Now, status.LinkedAt);
    Assert.Null(status.PendingCodeExpiresAt);
  }

  [Fact]
  public async Task GetStatusAsync_OtherProfileLinked_IsNotLinked()
  {
    var start = await ServiceFor(secondUserId).StartLinkAsync(secondUserId);
    await ServiceFor(secondUserId).HandleMessageAsync(ChatId, $"/start {start.Code}");

    var status = await ServiceFor(SeedData.OwnerId).GetStatusAsync(SeedData.OwnerId);

    Assert.False(status.Linked);
    Assert.Null(status.LinkedAt);
  }

  public async Task InitializeAsync()
  {
    database = await SqliteTestDatabase.CreateAsync();
    var second = new User("Second", "#26a69a", Now);
    secondUserId = second.Id;
    await using var context = database.CreateContext(SeedData.OwnerId);
    context.Users.Add(second);
    await context.SaveChangesAsync();
  }

  public async Task DisposeAsync()
  {
    await database.DisposeAsync();
  }

  private TelegramLinkService ServiceFor(Guid userId)
  {
    return new TelegramLinkService(
      new TestDbContextFactory(database, userId),
      notifier,
      botStatus,
      clock,
      TestLocalizer.For<NotificationMessages>());
  }

  private async Task<User> LoadUserAsync(Guid userId)
  {
    await using var context = database.CreateContext(userId);
    return await context.Users.AsNoTracking().SingleAsync(u => u.Id == userId);
  }
}
