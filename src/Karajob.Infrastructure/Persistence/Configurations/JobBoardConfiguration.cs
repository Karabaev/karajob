using Karajob.Domain.JobBoards;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Karajob.Infrastructure.Persistence.Configurations;

public class JobBoardConfiguration : IEntityTypeConfiguration<JobBoard>
{
  public void Configure(EntityTypeBuilder<JobBoard> builder)
  {
    builder.HasIndex(b => b.NormalizedName).IsUnique();
    builder.HasIndex(b => b.Url).IsUnique();
  }
}
