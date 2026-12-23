using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> b)
    {
        b.ToTable("Reports", t =>
        {
            t.HasCheckConstraint("CK_Reports_Status", "[Status] IN ('Draft','Registered','Voided')");
            t.HasCheckConstraint("CK_Reports_SoftDelete",
                "([IsDeleted]=0 AND [DeletedAt] IS NULL AND [DeletedBy] IS NULL) OR ([IsDeleted]=1 AND [DeletedAt] IS NOT NULL AND [DeletedBy] IS NOT NULL)");
            t.HasCheckConstraint("CK_Reports_StatusReportNo",
                "([Status]='Draft' AND [ReportNo] IS NULL) OR ([Status] IN ('Registered','Voided') AND [ReportNo] IS NOT NULL)");
            t.HasCheckConstraint("CK_Reports_WorkPeriod",
                "[WorkStartDate] IS NULL OR [WorkEndDate] IS NULL OR [WorkStartDate]<=[WorkEndDate]");
            t.HasCheckConstraint("CK_Reports_ReportVersion", "[ReportVersion]>=1");
        });
        b.HasKey(x => x.ReportId).HasName("PK_Reports");
        b.Property(x => x.ReportId).ValueGeneratedNever();
        b.Property(x => x.ReportNo).HasMaxLength(20).IsUnicode(false);
        b.Property(x => x.Status).HasMaxLength(20).IsUnicode(false).IsRequired()
            .HasDefaultValue(RecordStatus.Draft, "DF_Reports_Status");
        b.Property(x => x.ReportVersion).HasDefaultValue(1, "DF_Reports_ReportVersion");
        b.Property(x => x.MachineName).HasMaxLength(150);
        b.Property(x => x.SerialNumber).HasMaxLength(100);
        b.Property(x => x.ManufactureYearMonth).HasMaxLength(7).IsUnicode(false).IsFixedLength();
        b.Property(x => x.ControlBoxType).HasMaxLength(30).IsUnicode(false);
        b.Property(x => x.ControlBoxModel).HasMaxLength(100);
        b.Property(x => x.VoidReason).HasMaxLength(500);   // DDLv4.1.void-reason.sql
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.IsDeleted).HasDefaultValue(false, "DF_Reports_IsDeleted");

        b.HasOne<WorkCase>().WithMany().HasForeignKey(x => x.CaseId)
            .HasConstraintName("FK_Reports_CaseId").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy)
            .HasConstraintName("FK_Reports_CreatedBy").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedBy)
            .HasConstraintName("FK_Reports_UpdatedBy").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DeletedBy)
            .HasConstraintName("FK_Reports_DeletedBy").OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(x => x.ReportNo, "UX_Reports_ReportNo").IsUnique().HasFilter("[ReportNo] IS NOT NULL");
        b.HasIndex(x => x.CaseId, "IX_Reports_CaseId");
        b.HasIndex(x => x.CreatedBy, "IX_Reports_CreatedBy");
    }
}
