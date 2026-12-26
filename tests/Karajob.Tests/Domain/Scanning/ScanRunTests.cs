using Karajob.Domain.Companies;
using Karajob.Domain.Scanning;

namespace Karajob.Tests.Domain.Scanning;

public class ScanRunTests
{
  private static readonly DateTime Now = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);
  private static readonly Guid UserId = Guid.CreateVersion7();

  [Fact]
  public void Constructor_ValidArguments_SetsFields()
  {
    var run = new ScanRun(UserId, ScanTrigger.Manual, Now, Now.AddMinutes(2), 3, 40, 5);

    Assert.NotEqual(Guid.Empty, run.Id);
    Assert.Equal(UserId, run.UserId);
    Assert.Equal(ScanTrigger.Manual, run.Trigger);
    Assert.Equal(Now, run.StartedAt);
    Assert.Equal(Now.AddMinutes(2), run.FinishedAt);
    Assert.Equal((3, 40, 5), (run.BoardsScanned, run.PostingsFound, run.CardsAdded));
    Assert.Empty(run.Errors);
  }

  [Theory]
  [InlineData(-1, 0, 0)]
  [InlineData(0, -1, 0)]
  [InlineData(0, 0, -1)]
  public void Constructor_NegativeCount_Throws(int boards, int postings, int cards)
  {
    Assert.Throws<ArgumentOutOfRangeException>(() => new ScanRun(UserId, ScanTrigger.Scheduled, Now, Now, boards, postings, cards));
  }

  [Fact]
  public void Constructor_ZeroCounts_Allowed()
  {
    var run = new ScanRun(UserId, ScanTrigger.Scheduled, Now, Now, 0, 0, 0);

    Assert.Equal(0, run.BoardsScanned);
  }

  [Fact]
  public void Constructor_NonUtcStartedAt_Throws()
  {
    var local = new DateTime(2026, 11, 12, 10, 0, 0, DateTimeKind.Local);

    Assert.ThrowsAny<ArgumentException>(() => new ScanRun(UserId, ScanTrigger.Scheduled, local, Now, 0, 0, 0));
  }

  [Fact]
  public void Constructor_UnspecifiedFinishedAt_Throws()
  {
    var unspecified = new DateTime(2026, 11, 12, 10, 0, 0, DateTimeKind.Unspecified);

    Assert.ThrowsAny<ArgumentException>(() => new ScanRun(UserId, ScanTrigger.Scheduled, Now, unspecified, 0, 0, 0));
  }

  [Fact]
  public void Constructor_EmptyUserId_Throws()
  {
    Assert.ThrowsAny<ArgumentException>(() => new ScanRun(Guid.Empty, ScanTrigger.Scheduled, Now, Now, 0, 0, 0));
  }

  [Fact]
  public void AddError_Valid_AddsErrorLinkedToRun()
  {
    var run = new ScanRun(UserId, ScanTrigger.Scheduled, Now, Now, 1, 0, 0);

    var error = run.AddError("Broken Co", AtsProvider.Lever, "HTTP 500");

    Assert.Same(error, Assert.Single(run.Errors));
    Assert.Equal(run.Id, error.ScanRunId);
    Assert.Equal(UserId, error.UserId);
    Assert.Equal("Broken Co", error.CompanyName);
    Assert.Equal(AtsProvider.Lever, error.Provider);
    Assert.Equal("HTTP 500", error.Message);
  }

  [Fact]
  public void AddError_NullProvider_IsAllowedForFeedErrors()
  {
    var run = new ScanRun(UserId, ScanTrigger.Scheduled, Now, Now, 1, 0, 0);

    var error = run.AddError("Remote Game Jobs", null, "HTTP 500");

    Assert.Null(error.Provider);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void AddError_BlankCompanyName_Throws(string name)
  {
    var run = new ScanRun(UserId, ScanTrigger.Scheduled, Now, Now, 1, 0, 0);

    Assert.ThrowsAny<ArgumentException>(() => run.AddError(name, AtsProvider.Lever, "HTTP 500"));
    Assert.Empty(run.Errors);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void AddError_BlankMessage_Throws(string message)
  {
    var run = new ScanRun(UserId, ScanTrigger.Scheduled, Now, Now, 1, 0, 0);

    Assert.ThrowsAny<ArgumentException>(() => run.AddError("Broken Co", AtsProvider.Lever, message));
    Assert.Empty(run.Errors);
  }

  [Fact]
  public void Constructor_NewRun_HasNoSkippedTracks()
  {
    var run = new ScanRun(UserId, ScanTrigger.Scheduled, Now, Now, 0, 0, 0);

    Assert.Empty(run.SkippedTracks);
  }

  [Fact]
  public void AddSkippedTrack_SeveralNames_KeepsTheirOrder()
  {
    var run = new ScanRun(UserId, ScanTrigger.Scheduled, Now, Now, 0, 0, 0);

    run.AddSkippedTrack("Unity EU");
    run.AddSkippedTrack("Backend");

    Assert.Equal(["Unity EU", "Backend"], run.SkippedTracks);
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void AddSkippedTrack_BlankName_ThrowsAndAddsNothing(string name)
  {
    var run = new ScanRun(UserId, ScanTrigger.Scheduled, Now, Now, 0, 0, 0);

    Assert.ThrowsAny<ArgumentException>(() => run.AddSkippedTrack(name));
    Assert.Empty(run.SkippedTracks);
  }
}
