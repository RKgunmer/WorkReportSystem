using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class ReportWorkTypeConfiguration : IEntityTypeConfiguration<ReportWorkType>
{
    public void Configure(EntityTypeBuilder<ReportWorkType> b)
    {
        b.ToTable("ReportWorkTypes");
        b.HasKey(x => new { x.ReportId, x.WorkTypeCode }).HasName("PK_ReportWorkTypes");
        b.Property(x => x.WorkTypeCode).HasMaxLength(20).IsUnicode(false);
        b.Property(x => x.OtherText).HasMaxLength(100);

        b.HasOne<Report>().WithMany().HasForeignKey(x => x.ReportId)
            .HasConstraintName("FK_ReportWorkTypes_ReportId").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<WorkTypeMaster>().WithMany().HasForeignKey(x => x.WorkTypeCode)
            .HasConstraintName("FK_ReportWorkTypes_WorkTypeCode").OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(x => x.WorkTypeCode, "IX_ReportWorkTypes_WorkTypeCode");
    }
}
