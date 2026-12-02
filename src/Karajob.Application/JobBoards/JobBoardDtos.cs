namespace Karajob.Application.JobBoards;

public record JobBoardInput(string Name, string Url, string? Description);

public record JobBoardListItem(Guid Id, string Name, string Url, string? Description, string IconUrl);
