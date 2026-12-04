namespace Karajob.Application.Scanning;

public class ScanOptions
{
  public const string SectionName = "Scan";

  public required bool Enabled { get; init; }
  public required int IntervalHours { get; init; }
}
