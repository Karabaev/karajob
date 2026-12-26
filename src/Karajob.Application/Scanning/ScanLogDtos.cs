using Karajob.Domain.Companies;
using Karajob.Domain.Scanning;

namespace Karajob.Application.Scanning;

public record ScanErrorItem(string CompanyName, AtsProvider? Provider, string Message);

public record ScanRunItem(
  Guid Id,
  ScanTrigger Trigger,
  DateTime StartedAt,
  DateTime FinishedAt,
  int BoardsScanned,
  int PostingsFound,
  int CardsAdded,
  IReadOnlyList<string> SkippedTracks,
  IReadOnlyList<ScanErrorItem> Errors);
