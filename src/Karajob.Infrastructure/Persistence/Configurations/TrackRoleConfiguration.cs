using Karajob.Domain.Catalogs;
using Karajob.Domain.Tracks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Karajob.Infrastructure.Persistence.Configurations;

public class TrackRoleConfiguration : IEntityTypeConfiguration<TrackRole>
{
  public void Configure(EntityTypeBuilder<TrackRole> builder)
  {
    builder.HasIndex(r => new { r.TrackId, r.RoleId }).IsUnique();
    builder.HasOne<Role>().WithMany().HasForeignKey(r => r.RoleId).OnDelete(DeleteBehavior.Restrict);
  }
}
