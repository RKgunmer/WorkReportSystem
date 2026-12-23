using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class WorkCaseConfiguration : IEntityTypeConfiguration<WorkCase>
{
    public void Configure(EntityTypeBuilder<WorkCase> b)
    {
        b.ToTable("WorkCases", t =>
        {
            t.HasCheckConstraint("CK_WorkCases_Status", "[Status] IN ('Draft','Registered')");
            t.HasCheckConstraint("CK_WorkCases_SoftDelete",
                "([IsDeleted]=0 AND [DeletedAt] IS NULL AND [DeletedBy] IS NULL) OR ([IsDeleted]=1 AND [DeletedAt] IS NOT NULL AND [DeletedBy] IS NOT NULL)");
            t.HasCheckConstraint("CK_WorkCases_StatusCaseNo",
                "([Status]='Draft' AND [CaseNo] IS NULL) OR ([Status]='Registered' AND [CaseNo] IS NOT NULL)");
        });
        b.HasKey(x => x.CaseId).HasName("PK_WorkCases");
        b.Property(x => x.CaseId).ValueGeneratedNever();
        b.Property(x => x.CaseNo).HasMaxLength(20).IsUnicode(false);
        b.Property(x => x.CustomerName).HasMaxLength(200);
        b.Property(x => x.CustomerDepartment).HasMaxLength(100);
        b.Property(x => x.CustomerPosition).HasMaxLength(100);
        b.Property(x => x.CustomerContactName).HasMaxLength(100);
        b.Property(x => x.PostalCode).HasMaxLength(8).IsUnicode(false);
        b.Property(x => x.PrefectureCode).HasMaxLength(2).IsUnicode(false).IsFixedLength();
        b.Property(x => x.CityAddress).HasMaxLength(300);
        b.Property(x => x.PhoneNumber).HasMaxLength(30).IsUnicode(false);
        b.Property(x => x.FaxNumber).HasMaxLength(30).IsUnicode(false);
        b.Property(x => x.EmailAddress).HasMaxLength(254);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.Status).HasMaxLength(20).IsUnicode(false).IsRequired()
            .HasDefaultValue(RecordStatus.Draft, "DF_WorkCases_Status");
        b.Property(x => x.IsDeleted).HasDefaultValue(false, "DF_WorkCases_IsDeleted");

        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy)
            .HasConstraintName("FK_WorkCases_CreatedBy").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UpdatedBy)
            .HasConstraintName("FK_WorkCases_UpdatedBy").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DeletedBy)
            .HasConstraintName("FK_WorkCases_DeletedBy").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<PrefectureMaster>().WithMany().HasForeignKey(x => x.PrefectureCode)
            .HasConstraintName("FK_WorkCases_PrefectureCode").OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(x => x.CaseNo, "UX_WorkCases_CaseNo").IsUnique().HasFilter("[CaseNo] IS NOT NULL");
        b.HasIndex(x => x.CreatedBy, "IX_WorkCases_CreatedBy");
    }
}
