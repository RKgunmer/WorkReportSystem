using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class KnowledgeConfiguration : IEntityTypeConfiguration<Knowledge>
{
    public void Configure(EntityTypeBuilder<Knowledge> b)
    {
        b.ToTable("Knowledge", t =>
        {
            t.HasCheckConstraint("CK_Knowledge_KnowledgeType", "[KnowledgeType] IN ('Case','Insight')");
            t.HasCheckConstraint("CK_Knowledge_CreationMethod", "[CreationMethod] IN ('AI','Manual')");
            t.HasCheckConstraint("CK_Knowledge_ReviewStatus", "[ReviewStatus] IN ('Candidate','Reviewed','Returned')");
            t.HasCheckConstraint("CK_Knowledge_CauseStatus",
                "[CauseStatus] IS NULL OR [CauseStatus] IN ('Confirmed','Suspected','Unknown')");
        });
        b.HasKey(x => x.KnowledgeId).HasName("PK_Knowledge");
        b.Property(x => x.KnowledgeId).ValueGeneratedNever();
        b.Property(x => x.KnowledgeType).HasMaxLength(20).IsUnicode(false).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.MachineModel).HasMaxLength(150);
        b.Property(x => x.Component).HasMaxLength(100);
        b.Property(x => x.CauseStatus).HasMaxLength(20).IsUnicode(false);
        b.Property(x => x.ReviewStatus).HasMaxLength(20).IsUnicode(false).IsRequired()
            .HasDefaultValue("Candidate", "DF_Knowledge_ReviewStatus");
        b.Property(x => x.CreationMethod).HasMaxLength(20).IsUnicode(false).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy)
            .HasConstraintName("FK_Knowledge_CreatedBy").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedBy)
            .HasConstraintName("FK_Knowledge_ReviewedBy").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<KnowledgeExtraction>().WithMany().HasForeignKey(x => x.ExtractionId)
            .HasConstraintName("FK_Knowledge_ExtractionId").OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(x => x.ReviewStatus, "IX_Knowledge_ReviewStatus");
    }
}
