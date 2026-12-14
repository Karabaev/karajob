using Karajob.Domain.Catalogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Karajob.Infrastructure.Persistence.Configurations;

public class LocationConfiguration : IEntityTypeConfiguration<Location>
{
  public void Configure(EntityTypeBuilder<Location> builder)
  {
    builder.Property(l => l.TimeZoneId).HasMaxLength(64);
    builder.Property(l => l.CountryCode).HasMaxLength(2);
    builder.HasIndex(l => l.NormalizedName).IsUnique();
    builder.HasMany(l => l.Parents).WithOne().HasForeignKey(p => p.LocationId).OnDelete(DeleteBehavior.Cascade);
    builder.Navigation(l => l.Parents).AutoInclude();
    builder.HasData(
      new { Id = SeedData.EuLocationId, Name = "EU", CountryCode = (string?)"eu", NormalizedName = "eu", TimeZoneId = (string?)null },
      new { Id = SeedData.UsaLocationId, Name = "USA", CountryCode = (string?)"us", NormalizedName = "usa", TimeZoneId = (string?)null },
      new { Id = SeedData.SerbiaLocationId, Name = "Serbia", CountryCode = (string?)"rs", NormalizedName = "serbia", TimeZoneId = (string?)"Europe/Belgrade" });
  }
}
