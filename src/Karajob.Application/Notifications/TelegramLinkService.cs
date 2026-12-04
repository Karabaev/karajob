using System.Security.Cryptography;
using System.Text;
using Karajob.Application.Persistence;
using Karajob.Application.Resources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Karajob.Application.Notifications;

public class TelegramLinkService(
  IKarajobDbContextFactory dbContextFactory,
  INotifier notifier,
  TelegramBotStatus botStatus,
  TimeProvider timeProvider,
  IStringLocalizer<NotificationMessages> localizer)
{
  private const int CodeBytes = 12;
  private const string StartCommand = "/start";

  public async Task<TelegramStatus> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
      ?? throw new KeyNotFoundException($"Profile {userId} not found.");
    var now = timeProvider.GetUtcNow().UtcDateTime;
    var pendingExpiresAt = user.TelegramLinkCodeHash is not null && user.TelegramLinkCodeExpiresAt > now
      ? user.TelegramLinkCodeExpiresAt
      : null;
    var bot = botStatus.Current;
    return new TelegramStatus(
      notifier.IsEnabled,
      bot.State,
      bot.Username,
      bot.Name,
      bot.Error,
      user.TelegramChatId is not null,
      user.TelegramLinkedAt,
      null,
      pendingExpiresAt);
  }

  // Issues a fresh one-time code (the previous one stops working) and returns it in clear text exactly once.
  public async Task<TelegramLinkStart> StartLinkAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
      ?? throw new KeyNotFoundException($"Profile {userId} not found.");
    var code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(CodeBytes));
    user.StartTelegramLink(HashCode(code), timeProvider.GetUtcNow().UtcDateTime);
    await db.SaveChangesAsync(cancellationToken);
    return new TelegramLinkStart(code, user.TelegramLinkCodeExpiresAt!.Value);
  }

  public async Task UnlinkAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
      ?? throw new KeyNotFoundException($"Profile {userId} not found.");
    user.UnlinkTelegram();
    await db.SaveChangesAsync(cancellationToken);
  }

  // Handles one incoming message: "/start <code>" links the profile that issued the code and confirms in the chat; anything else is ignored.
  public async Task HandleMessageAsync(long chatId, string? text, CancellationToken cancellationToken = default)
  {
    var parts = (text ?? string.Empty).Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    if (parts.Length != 2 || parts[0] != StartCommand) return;

    var hash = HashCode(parts[1]);
    await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
    var user = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(u => u.TelegramLinkCodeHash == hash, cancellationToken);
    if (user is null) return;
    if (!user.CompleteTelegramLink(hash, chatId, timeProvider.GetUtcNow().UtcDateTime)) return;

    await db.SaveChangesAsync(cancellationToken);
    if (!notifier.IsEnabled) return;

    await notifier.SendAsync(chatId, localizer["Link.Confirmed"], cancellationToken);
  }

  private static string HashCode(string code)
  {
    return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
  }
}
