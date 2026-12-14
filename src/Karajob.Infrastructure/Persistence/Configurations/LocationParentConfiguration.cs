using Karajob.Domain.Catalogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Karajob.Infrastructure.Persistence.Configurations;

public class LocationParentConfiguration : IEntityTypeConfiguration<LocationParent>
{
  public void Configure(EntityTypeBuilder<LocationParent> builder)
  {
    builder.HasIndex(p => new { p.LocationId, p.ParentId }).IsUnique();
    builder.HasOne<Location>().WithMany().HasForeignKey(p => p.ParentId).OnDelete(DeleteBehavior.Restrict);
  }
}
