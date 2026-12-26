using Karajob.Domain.Common;
using Karajob.Domain.Companies;

namespace Karajob.Domain.Scanning;

public class ScanRun : IUserOwned
{
  private readonly List<ScanRunError> errors = [];

  public Guid Id { get; private set; }
  public Guid UserId { get; private set; }
  public ScanTrigger Trigger { get; private set; }
  public DateTime StartedAt { get; private set; }
  public DateTime FinishedAt { get; private set; }
  public int BoardsScanned { get; private set; }
  public int PostingsFound { get; private set; }
  public int CardsAdded { get; private set; }
  // Track names as they were at scan time, so that the log survives a renamed or deleted track.
  public List<string> SkippedTracks { get; private set; } = [];
  public IReadOnlyCollection<ScanRunError> Errors => errors;

  public void AddSkippedTrack(string trackName)
  {
    SkippedTracks.Add(Require.NotBlank(trackName));
  }

  public ScanRunError AddError(string companyName, AtsProvider? provider, string message)
  {
    var error = new ScanRunError(UserId, Id, companyName, provider, message);
    errors.Add(error);
    return error;
  }

  public ScanRun(
    Guid userId,
    ScanTrigger trigger,
    DateTime startedAt,
    DateTime finishedAt,
    int boardsScanned,
    int postingsFound,
    int cardsAdded)
  {
    ArgumentOutOfRangeException.ThrowIfNegative(boardsScanned);
    ArgumentOutOfRangeException.ThrowIfNegative(postingsFound);
    ArgumentOutOfRangeException.ThrowIfNegative(cardsAdded);
    if (!Enum.IsDefined(trigger)) throw new ArgumentOutOfRangeException(nameof(trigger), trigger, null);

    Id = Guid.CreateVersion7();
    UserId = Require.NotEmpty(userId);
    Trigger = trigger;
    StartedAt = UtcGuard.Ensure(startedAt);
    FinishedAt = UtcGuard.Ensure(finishedAt);
    BoardsScanned = boardsScanned;
    PostingsFound = postingsFound;
    CardsAdded = cardsAdded;
  }

  private ScanRun()
  {
  }
}
