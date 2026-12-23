using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class PrefectureMasterConfiguration : IEntityTypeConfiguration<PrefectureMaster>
{
    public void Configure(EntityTypeBuilder<PrefectureMaster> b)
    {
        b.ToTable("PrefectureMaster");
        b.HasKey(x => x.PrefectureCode).HasName("PK_PrefectureMaster");
        b.Property(x => x.PrefectureCode).HasMaxLength(2).IsUnicode(false).IsFixedLength().ValueGeneratedNever();
        b.Property(x => x.PrefectureName).HasMaxLength(10).IsRequired();
    }
}
