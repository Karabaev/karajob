using Karajob.Domain.Common;

namespace Karajob.Domain.Tracks;

public class Track : IUserOwned
{
  private readonly List<TrackRole> additionalRoles = [];
  private readonly List<TrackLocation> locations = [];
  private readonly List<TrackPlatform> platforms = [];
  private readonly List<TrackEngine> engines = [];
  private DateTime? startedAt;
  private DateTime? periodStartedAt;

  public Guid Id { get; private set; }
  public Guid UserId { get; private set; }
  public string Name { get; set => field = Require.NotBlank(value); }
  // The primary role; further roles of the track are in AdditionalRoles.
  public Guid RoleId
  {
    get;
    set
    {
      field = Require.NotEmpty(value);
      additionalRoles.RemoveAll(r => r.RoleId == field);
    }
  }
  public IReadOnlyCollection<TrackRole> AdditionalRoles => additionalRoles;
  public IReadOnlyCollection<TrackLocation> Locations => locations;
  public IReadOnlyCollection<TrackPlatform> Platforms => platforms;
  public IReadOnlyCollection<TrackEngine> Engines => engines;
  public List<string> Industries { get; private set; } = [];
  public List<string> TitleKeywords { get; private set; } = [];
  public List<string> TitleStopWords { get; private set; } = [];
  public WorkFormat WorkFormat { get; set; }
  public Guid LanguageId { get; set => field = Require.NotEmpty(value); }
  public string? Positioning { get; set; }
  public Guid? PrimaryCvDocumentId { get; set; }
  public TrackStatus Status { get; set; }
  public DateTime CreatedAt { get; private set; }

  public DateTime? StartedAt
  {
    get => startedAt;
    set => startedAt = UtcGuard.Ensure(value);
  }

  public DateTime? PeriodStartedAt
  {
    get => periodStartedAt;
    private set => periodStartedAt = UtcGuard.Ensure(value);
  }

  public void SetAdditionalRoles(IEnumerable<Guid> roleIds)
  {
    var wanted = roleIds.Select(id => Require.NotEmpty(id, nameof(roleIds))).Distinct().Where(id => id != RoleId).ToList();
    additionalRoles.RemoveAll(r => !wanted.Contains(r.RoleId));
    foreach (var roleId in wanted.Where(id => additionalRoles.All(r => r.RoleId != id)))
    {
      additionalRoles.Add(new TrackRole(UserId, Id, roleId));
    }
  }

  public bool HasRole(Guid roleId)
  {
    return RoleId == roleId || additionalRoles.Any(r => r.RoleId == roleId);
  }

  // The role the title names, the longest name first; the primary role when it names none.
  public Guid RoleForTitle(string title, IReadOnlyDictionary<Guid, string> roleNames)
  {
    return additionalRoles.Select(r => r.RoleId)
      .Prepend(RoleId)
      .Where(id => TitleFilter.ContainsPhrase(title, roleNames[id]))
      .OrderByDescending(id => roleNames[id].Length)
      .DefaultIfEmpty(RoleId)
      .First();
  }

  public void SetLocations(IEnumerable<Guid> locationIds)
  {
    var wanted = locationIds.Select(id => Require.NotEmpty(id, nameof(locationIds))).Distinct().ToList();
    locations.RemoveAll(l => !wanted.Contains(l.LocationId));
    foreach (var locationId in wanted.Where(id => locations.All(l => l.LocationId != id)))
    {
      locations.Add(new TrackLocation(UserId, Id, locationId));
    }
  }

  public void SetPlatforms(IEnumerable<Guid> platformIds)
  {
    var wanted = platformIds.Select(id => Require.NotEmpty(id, nameof(platformIds))).Distinct().ToList();
    platforms.RemoveAll(p => !wanted.Contains(p.PlatformId));
    foreach (var platformId in wanted.Where(id => platforms.All(p => p.PlatformId != id)))
    {
      platforms.Add(new TrackPlatform(UserId, Id, platformId));
    }
  }

  public void SetEngines(IEnumerable<Guid> engineIds)
  {
    var wanted = engineIds.Select(id => Require.NotEmpty(id, nameof(engineIds))).Distinct().ToList();
    engines.RemoveAll(e => !wanted.Contains(e.EngineId));
    foreach (var engineId in wanted.Where(id => engines.All(e => e.EngineId != id)))
    {
      engines.Add(new TrackEngine(UserId, Id, engineId));
    }
  }

  public bool MatchesTitle(string title)
  {
    return TitleFilter.Matches(title, TitleKeywords, TitleStopWords);
  }

  public void ChangeStatus(TrackStatus status, DateTime utcNow)
  {
    Status = status;
    if (status is TrackStatus.Active or TrackStatus.Expanded && StartedAt is null)
    {
      StartedAt = utcNow;
      PeriodStartedAt = utcNow;
    }
  }

  public void ApplyDecision(TrackDecisionKind kind, DateTime utcNow)
  {
    if (!ActiveTracksRule.IsActive(Status)) throw new InvalidOperationException($"A decision cannot be applied to a {Status} track.");
    UtcGuard.Ensure(utcNow);

    switch (kind)
    {
      case TrackDecisionKind.Expand:
        Status = TrackStatus.Expanded;
        PeriodStartedAt = utcNow;
        break;
      case TrackDecisionKind.Disable:
        Status = TrackStatus.Disabled;
        break;
      case TrackDecisionKind.Continue:
        break;
      default:
        throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
    }
  }

  public Track(Guid userId, string name, Guid roleId, Guid languageId, DateTime createdAt)
  {
    Id = Guid.CreateVersion7();
    UserId = Require.NotEmpty(userId);
    Name = name;
    RoleId = roleId;
    LanguageId = languageId;
    Status = TrackStatus.Draft;
    CreatedAt = UtcGuard.Ensure(createdAt);
  }
}
