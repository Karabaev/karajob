using Karajob.Infrastructure.Persistence.DataPatches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Karajob.Infrastructure.Persistence.Configurations;

public class AppliedDataPatchConfiguration : IEntityTypeConfiguration<AppliedDataPatch>
{
  public const string TableName = "__DataPatches";

  public void Configure(EntityTypeBuilder<AppliedDataPatch> builder)
  {
    builder.ToTable(TableName);
    builder.HasKey(p => p.Number);
  }
}
