using Karajob.Domain.Companies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Karajob.Infrastructure.Persistence.Configurations;

public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
  public void Configure(EntityTypeBuilder<Company> builder)
  {
    builder.Ignore(c => c.AtsBoard);
    builder.HasIndex(c => c.Slug).IsUnique();
    builder.HasIndex(c => new { c.AtsProvider, c.AtsBoardSlug }).IsUnique().HasFilter("\"AtsProvider\" IS NOT NULL");

    builder.HasMany(c => c.Domains).WithOne().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Cascade);
    builder.HasMany(c => c.Aliases).WithOne().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Cascade);
    builder.HasMany(c => c.Locations).WithOne().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Cascade);

    // AddDomain/AddAlias deduplicate against the loaded collections.
    builder.Navigation(c => c.Domains).AutoInclude();
    builder.Navigation(c => c.Aliases).AutoInclude();
    builder.Navigation(c => c.Locations).AutoInclude();
  }
}
