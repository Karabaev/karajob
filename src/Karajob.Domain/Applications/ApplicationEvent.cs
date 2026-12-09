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
  public DateTime? MeetingEndUtc { get; private set; }
  public string? MeetingTimeZoneId { get; private set; }
  public string? MeetingCallUrl { get; private set; }
  public string? CalendarEventId { get; private set; }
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
    ApplyMeeting(meeting);
  }

  private ApplicationEvent()
  {
  }

  private void ApplyMeeting(MeetingDetails? meeting)
  {
    if (meeting is null) return;

    if (Type is not (ApplicationEventType.Screening or ApplicationEventType.TechInterview or ApplicationEventType.TestTask))
    {
      throw new ArgumentException($"{Type} events cannot carry meeting data.", nameof(Type));
    }

    UtcGuard.Ensure(meeting.EndUtc, nameof(MeetingDetails.EndUtc));
    if (meeting.EndUtc <= OccurredAt)
    {
      throw new ArgumentException("The meeting must end after it starts.", nameof(MeetingDetails.EndUtc));
    }

    MeetingEndUtc = meeting.EndUtc;
    MeetingTimeZoneId = NormalizeZone(meeting.TimeZoneId);
    MeetingCallUrl = NormalizeUrl(meeting.CallUrl, nameof(MeetingDetails.CallUrl));
    CalendarEventId = BlankToNull(meeting.CalendarEventId);
    CalendarEventUrl = NormalizeUrl(meeting.CalendarEventUrl, nameof(MeetingDetails.CalendarEventUrl));
  }

  private static string NormalizeZone(string timeZoneId)
  {
    try
    {
      return UserTime.NormalizeId(timeZoneId);
    }
    catch (ArgumentException exception)
    {
      throw new ArgumentException(exception.Message, nameof(MeetingDetails.TimeZoneId), exception);
    }
  }

  private static string? NormalizeUrl(string? value, string paramName)
  {
    var trimmed = BlankToNull(value);
    if (trimmed is null) return null;

    var valid = Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
    return valid ? trimmed : throw new ArgumentException($"'{trimmed}' is not an http(s) URL.", paramName);
  }

  private static string? BlankToNull(string? value)
  {
    return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
  }
}
