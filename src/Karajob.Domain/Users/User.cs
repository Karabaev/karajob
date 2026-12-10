using Karajob.Domain.Common;
using Karajob.Domain.Normalization;

namespace Karajob.Domain.Users;

public class User
{
  public const int MaxCoverLetterInstructionsLength = 2000;

  public Guid Id { get; private set; }
  public string Name { get; set => field = Require.NotBlank(value); }
  public string Color { get; set => field = Normalize.HexColor(value); }
  public string TimeZoneId { get; set => field = UserTime.NormalizeId(value); }
  public string? CoverLetterInstructions { get; set => field = NormalizeCoverLetterInstructions(value); }
  public DateTime CreatedAt { get; private set; }
  public string? ApiTokenHash { get; private set; }
  public DateTime? ApiTokenCreatedAt { get; private set; }
  public long? TelegramChatId { get; private set; }
  public DateTime? TelegramLinkedAt { get; private set; }
  public string? TelegramLinkCodeHash { get; private set; }
  public DateTime? TelegramLinkCodeExpiresAt { get; private set; }

  public static readonly TimeSpan TelegramLinkCodeLifetime = TimeSpan.FromMinutes(15);

  public User(string name, string color, DateTime createdAt)
  {
    Id = Guid.CreateVersion7();
    Name = name;
    Color = color;
    TimeZoneId = UserTime.DefaultTimeZoneId;
    CreatedAt = UtcGuard.Ensure(createdAt);
  }

  public void IssueApiToken(string tokenHash, DateTime createdAt)
  {
    var hash = Require.NotBlank(tokenHash);
    var created = UtcGuard.Ensure(createdAt);
    ApiTokenHash = hash;
    ApiTokenCreatedAt = created;
  }

  // Replaces any previous pending code; it expires TelegramLinkCodeLifetime after now.
  public void StartTelegramLink(string codeHash, DateTime now)
  {
    var hash = Require.NotBlank(codeHash);
    var started = UtcGuard.Ensure(now);
    TelegramLinkCodeHash = hash;
    TelegramLinkCodeExpiresAt = started + TelegramLinkCodeLifetime;
  }

  // False when there is no pending code, it does not match or it has expired. A success clears the code, so it works once.
  public bool CompleteTelegramLink(string codeHash, long chatId, DateTime now)
  {
    var completed = UtcGuard.Ensure(now);
    if (TelegramLinkCodeHash is null || TelegramLinkCodeExpiresAt is null) return false;
    if (TelegramLinkCodeHash != codeHash || completed >= TelegramLinkCodeExpiresAt) return false;

    TelegramChatId = chatId;
    TelegramLinkedAt = completed;
    TelegramLinkCodeHash = null;
    TelegramLinkCodeExpiresAt = null;
    return true;
  }

  public void UnlinkTelegram()
  {
    TelegramChatId = null;
    TelegramLinkedAt = null;
    TelegramLinkCodeHash = null;
    TelegramLinkCodeExpiresAt = null;
  }

  public void RevokeApiToken()
  {
    ApiTokenHash = null;
    ApiTokenCreatedAt = null;
  }

  private static string? NormalizeCoverLetterInstructions(string? value)
  {
    if (string.IsNullOrWhiteSpace(value)) return null;

    var trimmed = value.Trim();
    if (trimmed.Length > MaxCoverLetterInstructionsLength)
    {
      throw new ArgumentException($"Cover letter instructions are limited to {MaxCoverLetterInstructionsLength} characters.", nameof(value));
    }

    return trimmed;
  }
}
