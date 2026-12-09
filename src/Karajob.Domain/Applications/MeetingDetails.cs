namespace Karajob.Domain.Applications;

public record MeetingDetails(DateTime EndUtc, string TimeZoneId, string? CallUrl, string? CalendarEventId, string? CalendarEventUrl);
