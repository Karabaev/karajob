using System.ComponentModel.DataAnnotations.Schema;
using Karajob.Domain.Common;
using Karajob.Domain.Vacancies;

namespace Karajob.Domain.Applications;

public class ApplicationEvent : IUserOwned
{
  public Guid Id { get; private set; }
  public Guid UserId { get; private set; }
  public Guid VacancyId { get; private set; }
  public ApplicationEventType Type { get; private set; }
  public DateTime OccurredAt { get; private set; }
  public VacancyStage? FromStage { get; private set; }
  public VacancyStage? ToStage { get; private set; }
  public string? Note { get; set; }
  [NotMapped]
  public DateTime? MeetingEndUtc { get; private set; }
  [NotMapped]
  public string? MeetingTimeZoneId { get; private set; }
  [NotMapped]
  public string? MeetingCallUrl { get; private set; }
  [NotMapped]
  public string? CalendarEventId { get; private set; }
  [NotMapped]
  public string? CalendarEventUrl { get; private set; }
  public bool IsMeeting => MeetingEndUtc is not null;

  public ApplicationEvent(
    Guid userId,
    Guid vacancyId,
    ApplicationEventType type,
    DateTime occurredAt,
    VacancyStage? fromStage,
    VacancyStage? toStage,
    string? note,
    MeetingDetails? meeting = null)
  {
    if (meeting is not null) throw new NotImplementedException();

    if (type == ApplicationEventType.StageChanged)
    {
      if (toStage is null) throw new ArgumentException("StageChanged requires a target stage.", nameof(toStage));
      if (fromStage == toStage) throw new ArgumentException("StageChanged must change the stage.", nameof(toStage));
    }
    else if (fromStage is not null || toStage is not null)
    {
      throw new ArgumentException($"Only StageChanged events carry stages, got {type}.", nameof(type));
    }

    Id = Guid.CreateVersion7();
    UserId = Require.NotEmpty(userId);
    VacancyId = Require.NotEmpty(vacancyId);
    Type = type;
    OccurredAt = UtcGuard.Ensure(occurredAt);
    FromStage = fromStage;
    ToStage = toStage;
    Note = note;
  }

  private ApplicationEvent()
  {
  }
}
