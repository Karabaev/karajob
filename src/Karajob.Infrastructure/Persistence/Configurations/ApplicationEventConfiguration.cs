using Karajob.Domain.Applications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Karajob.Infrastructure.Persistence.Configurations;

public class ApplicationEventConfiguration : IEntityTypeConfiguration<ApplicationEvent>
{
  public void Configure(EntityTypeBuilder<ApplicationEvent> builder)
  {
    builder.Property(e => e.MeetingTimeZoneId).HasMaxLength(64);
    builder.Property(e => e.MeetingCallUrl).HasMaxLength(2048);
    builder.Property(e => e.CalendarEventId).HasMaxLength(1024);
    builder.Property(e => e.CalendarEventUrl).HasMaxLength(2048);
  }
}
