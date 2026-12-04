namespace Karajob.Application.Notifications;

public record TelegramStatus(
  bool Enabled,
  TelegramBotState BotState,
  string? BotUsername,
  string? BotName,
  string? BotError,
  bool Linked,
  DateTime? LinkedAt,
  string? PendingCode,
  DateTime? PendingCodeExpiresAt);

public record TelegramLinkStart(string Code, DateTime ExpiresAt);

public record DigestCard(Guid VacancyId, string CompanyName, string Title, string Url);
