using Karajob.Domain.Scanning;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Karajob.Infrastructure.Persistence.Configurations;

public class ScanRunConfiguration : IEntityTypeConfiguration<ScanRun>
{
  public void Configure(EntityTypeBuilder<ScanRun> builder)
  {
    builder.HasIndex(r => new { r.UserId, r.StartedAt });
    builder.HasMany(r => r.Errors).WithOne().HasForeignKey(e => e.ScanRunId).OnDelete(DeleteBehavior.Cascade);
    builder.Navigation(r => r.Errors).UsePropertyAccessMode(PropertyAccessMode.Field);
  }
}
