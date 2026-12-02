using Karajob.Domain.Applications;
using Karajob.Domain.Catalogs;
using Karajob.Domain.Companies;
using Karajob.Domain.JobBoards;
using Karajob.Domain.Vacancies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Karajob.Infrastructure.Persistence.Configurations;

public class VacancyConfiguration : IEntityTypeConfiguration<Vacancy>
{
  public void Configure(EntityTypeBuilder<Vacancy> builder)
  {
    builder.HasIndex(v => new { v.UserId, v.Url }).IsUnique();
    builder.HasIndex(v => new { v.UserId, v.ExternalProvider, v.ExternalPostingId })
      .IsUnique()
      .HasFilter("\"ExternalProvider\" IS NOT NULL");
    builder.Property(v => v.Title).HasMaxLength(Vacancy.TitleMaxLength);
    builder.HasOne<Company>().WithMany().HasForeignKey(v => v.CompanyId).OnDelete(DeleteBehavior.Restrict);
    builder.HasOne<Role>().WithMany().HasForeignKey(v => v.RoleId).OnDelete(DeleteBehavior.Restrict);
    builder.HasOne<Location>().WithMany().HasForeignKey(v => v.LocationId).OnDelete(DeleteBehavior.Restrict);
    builder.HasOne<JobBoard>().WithMany().HasForeignKey(v => v.JobBoardId).OnDelete(DeleteBehavior.Restrict);
    builder.HasOne<Language>().WithMany().HasForeignKey(v => v.LanguageId).OnDelete(DeleteBehavior.Restrict);
    builder.ComplexProperty(v => v.Salary, salary =>
    {
      // Get-only properties are not mapped by convention; mapping them lets EF bind the constructor.
      salary.Property(s => s.Min);
      salary.Property(s => s.Max);
      // No FK to Currency.Code: complex types cannot take part in relationships, so VacancyService checks the code instead.
      salary.Property(s => s.Currency);
    });

    builder.HasMany(v => v.Matches).WithOne().HasForeignKey(m => m.VacancyId).OnDelete(DeleteBehavior.Cascade);
    builder.HasMany(v => v.Platforms).WithOne().HasForeignKey(p => p.VacancyId).OnDelete(DeleteBehavior.Cascade);
    builder.HasMany(v => v.Engines).WithOne().HasForeignKey(e => e.VacancyId).OnDelete(DeleteBehavior.Cascade);
    builder.HasMany(v => v.Events).WithOne().HasForeignKey(e => e.VacancyId).OnDelete(DeleteBehavior.Cascade);
    builder.HasOne(v => v.Application)
      .WithOne()
      .HasForeignKey<JobApplication>(a => a.VacancyId)
      .OnDelete(DeleteBehavior.Cascade);

    // Stage transitions read these: MoveTo/Apply check matches, Close and reopening from Closed set the outcome.
    builder.Navigation(v => v.Matches).AutoInclude();
    builder.Navigation(v => v.Application).AutoInclude();
    // SetPlatforms diffs against the loaded collection.
    builder.Navigation(v => v.Platforms).AutoInclude();
    builder.Navigation(v => v.Engines).AutoInclude();
  }
}
