namespace Karajob.Application.JobBoards;

public record JobBoardInput(string Name, string Url, string? Description, string? FeedUrl = null, bool RequiresPaidSubscription = false);

public record JobBoardListItem(
  Guid Id,
  string Name,
  string Url,
  string? Description,
  string IconUrl,
  string? FeedUrl = null,
  int VacancyCount = 0,
  bool RequiresPaidSubscription = false);
