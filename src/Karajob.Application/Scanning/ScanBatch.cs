using Karajob.Domain.Companies;

namespace Karajob.Application.Scanning;

public record BoardScan(Guid CompanyId, string CompanyName, AtsBoard Board, AtsBoardResult Result);

public record FeedScan(Guid JobBoardId, string Name, JobFeedResult Result);

public record ScanBatch(DateTime StartedAt, IReadOnlyList<BoardScan> Boards, IReadOnlyList<FeedScan> Feeds);
