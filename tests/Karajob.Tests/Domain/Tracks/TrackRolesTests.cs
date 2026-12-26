using Karajob.Domain.Tracks;

namespace Karajob.Tests.Domain.Tracks;

public class TrackRolesTests
{
  private static readonly DateTime Now = new(2026, 11, 12, 10, 0, 0, DateTimeKind.Utc);

  private static readonly Guid Primary = Guid.NewGuid();
  private static readonly Guid Second = Guid.NewGuid();
  private static readonly Guid Third = Guid.NewGuid();
  private static readonly Guid Foreign = Guid.NewGuid();

  [Fact]
  public void SetAdditionalRoles_NewRoles_AddsThemWithTrackAndUserIds()
  {
    var track = Create();

    track.SetAdditionalRoles([Second, Third]);

    Assert.Equal(new[] { Second, Third }.Order(), RoleIds(track).Order());
    Assert.All(track.AdditionalRoles, r =>
    {
      Assert.NotEqual(Guid.Empty, r.Id);
      Assert.Equal(track.Id, r.TrackId);
      Assert.Equal(track.UserId, r.UserId);
    });
  }

  [Fact]
  public void SetAdditionalRoles_Duplicates_KeepsEachOnce()
  {
    var track = Create();

    track.SetAdditionalRoles([Second, Second, Third, Third]);

    Assert.Equal(new[] { Second, Third }.Order(), RoleIds(track).Order());
  }

  [Fact]
  public void SetAdditionalRoles_PrimaryRoleIncluded_ExcludesItSilently()
  {
    var track = Create();

    track.SetAdditionalRoles([Primary, Second]);

    Assert.Equal([Second], RoleIds(track));
    Assert.Equal(Primary, track.RoleId);
  }

  [Fact]
  public void SetAdditionalRoles_EmptyGuid_ThrowsAndKeepsRoles()
  {
    var track = Create();
    track.SetAdditionalRoles([Second]);

    Assert.ThrowsAny<ArgumentException>(() => track.SetAdditionalRoles([Third, Guid.Empty]));

    Assert.Equal([Second], RoleIds(track));
  }

  [Fact]
  public void SetAdditionalRoles_CalledAgain_ReplacesTheSet()
  {
    var track = Create();
    track.SetAdditionalRoles([Second]);

    track.SetAdditionalRoles([Third]);

    Assert.Equal([Third], RoleIds(track));
  }

  [Fact]
  public void SetAdditionalRoles_Empty_RemovesAll()
  {
    var track = Create();
    track.SetAdditionalRoles([Second, Third]);

    track.SetAdditionalRoles([]);

    Assert.Empty(track.AdditionalRoles);
  }

  [Fact]
  public void SetAdditionalRoles_UnchangedRole_KeepsItsInstance()
  {
    var track = Create();
    track.SetAdditionalRoles([Second]);
    var kept = Assert.Single(track.AdditionalRoles);

    track.SetAdditionalRoles([Second, Third]);

    Assert.Same(kept, track.AdditionalRoles.Single(r => r.RoleId == Second));
  }

  [Fact]
  public void RoleId_SetToAdditionalRole_RemovesItFromAdditionalRoles()
  {
    var track = Create();
    track.SetAdditionalRoles([Second, Third]);

    track.RoleId = Second;

    Assert.Equal(Second, track.RoleId);
    Assert.Equal([Third], RoleIds(track));
  }

  [Fact]
  public void RoleId_SetToUnrelatedRole_KeepsAdditionalRolesAndDoesNotDemoteOldPrimary()
  {
    var track = Create();
    track.SetAdditionalRoles([Second]);

    track.RoleId = Third;

    Assert.Equal([Second], RoleIds(track));
  }

  [Fact]
  public void HasRole_PrimaryRole_ReturnsTrue()
  {
    var track = Create();

    Assert.True(track.HasRole(Primary));
  }

  [Fact]
  public void HasRole_AdditionalRole_ReturnsTrue()
  {
    var track = CreateWith(Second, Third);

    Assert.True(track.HasRole(Third));
  }

  [Fact]
  public void HasRole_UnrelatedRole_ReturnsFalse()
  {
    var track = CreateWith(Second);

    Assert.False(track.HasRole(Foreign));
  }

  [Theory]
  [InlineData("Technical Artist")]
  [InlineData("Senior TECHNICAL ARTIST (remote)")]
  public void RoleForTitle_AdditionalRoleNameInTitle_ReturnsThatRole(string title)
  {
    var track = CreateWith(Second);

    Assert.Equal(Second, track.RoleForTitle(title, Names("Unity Developer", "Technical Artist")));
  }

  [Fact]
  public void RoleForTitle_PrimaryRoleNameInTitle_ReturnsPrimary()
  {
    var track = CreateWith(Second);

    Assert.Equal(Primary, track.RoleForTitle("senior unity developer", Names("Unity Developer", "Technical Artist")));
  }

  [Fact]
  public void RoleForTitle_LongNameAtWordStart_AllowsOpenEnd()
  {
    var track = CreateWith(Second);

    Assert.Equal(Second, track.RoleForTitle("Team of Designers", Names("Unity Developer", "Designer")));
  }

  [Fact]
  public void RoleForTitle_LongNameInsideAWord_ReturnsPrimary()
  {
    var track = CreateWith(Second);

    Assert.Equal(Primary, track.RoleForTitle("Community Manager", Names("Game Designer", "Unity")));
  }

  [Theory]
  [InlineData("QA Lead")]
  [InlineData("Lead (qa)")]
  [InlineData("Senior QA/Automation")]
  public void RoleForTitle_ShortNameAsWholeWord_Matches(string title)
  {
    var track = CreateWith(Second);

    Assert.Equal(Second, track.RoleForTitle(title, Names("Unity Developer", "QA")));
  }

  [Theory]
  [InlineData("Aqua Lead")]
  [InlineData("QA2 Engineer")]
  [InlineData("SDETQA")]
  public void RoleForTitle_ShortNameInsideAWord_ReturnsPrimary(string title)
  {
    var track = CreateWith(Second);

    Assert.Equal(Primary, track.RoleForTitle(title, Names("Unity Developer", "QA")));
  }

  [Theory]
  [InlineData("Code and Design lead", false)]
  [InlineData("Design + Code lead", true)]
  public void RoleForTitle_NameWithPlusSign_IsMatchedAsOnePhrase(string title, bool matches)
  {
    var track = CreateWith(Second);

    var role = track.RoleForTitle(title, Names("Unity Developer", "Design + Code"));

    Assert.Equal(matches ? Second : Primary, role);
  }

  [Fact]
  public void RoleForTitle_SeveralNamesInTitle_LongestWinsOverPrimary()
  {
    var track = CreateWith(Second);

    Assert.Equal(Second, track.RoleForTitle("Senior Unity Developer", Names("Developer", "Unity Developer")));
  }

  [Fact]
  public void RoleForTitle_SeveralAdditionalNamesInTitle_LongestWins()
  {
    var track = CreateWith(Second, Third);

    var role = track.RoleForTitle("Lead Gameplay Programmer", Names("Unity Developer", "Programmer", "Gameplay Programmer"));

    Assert.Equal(Third, role);
  }

  [Fact]
  public void RoleForTitle_PrimaryNameLongest_ReturnsPrimary()
  {
    var track = CreateWith(Second);

    Assert.Equal(Primary, track.RoleForTitle("Senior Unity Developer", Names("Unity Developer", "Developer")));
  }

  [Fact]
  public void RoleForTitle_EqualLengthNames_PrimaryWins()
  {
    var track = CreateWith(Second);

    Assert.Equal(Primary, track.RoleForTitle("Game Lead", Names("Lead", "Game")));
  }

  [Fact]
  public void RoleForTitle_NoNameInTitle_ReturnsPrimary()
  {
    var track = CreateWith(Second);

    Assert.Equal(Primary, track.RoleForTitle("Accountant", Names("Unity Developer", "Technical Artist")));
  }

  [Theory]
  [InlineData("Senior Technical Producer and Artist", true)]
  [InlineData("Senior Technical Producer", false)]
  public void RoleForTitle_ForeignRoleNameInTitle_IsIgnored(string title, bool additionalNamed)
  {
    var track = CreateWith(Second);
    var names = new Dictionary<Guid, string>
    {
      [Primary] = "Unity Developer",
      [Second] = "Artist",
      [Foreign] = "Senior Technical Producer",
    };

    Assert.Equal(additionalNamed ? Second : Primary, track.RoleForTitle(title, names));
  }

  private static Track Create()
  {
    return new Track(Guid.NewGuid(), "Gamedev EU", Primary, Guid.NewGuid(), Now);
  }

  private static Track CreateWith(params Guid[] additional)
  {
    var track = Create();
    track.SetAdditionalRoles(additional);
    return track;
  }

  private static IReadOnlyList<Guid> RoleIds(Track track)
  {
    return track.AdditionalRoles.Select(r => r.RoleId).ToList();
  }

  private static Dictionary<Guid, string> Names(string primary, string second, string third = "Third Role Name")
  {
    return new Dictionary<Guid, string> { [Primary] = primary, [Second] = second, [Third] = third };
  }
}
