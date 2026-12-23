using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class KnowledgeExtractionConfiguration : IEntityTypeConfiguration<KnowledgeExtraction>
{
    public void Configure(EntityTypeBuilder<KnowledgeExtraction> b)
    {
        b.ToTable("KnowledgeExtractions", t =>
        {
            t.HasCheckConstraint("CK_KnowledgeExtractions_Source",
                "[ReportId] IS NOT NULL OR NULLIF(LTRIM(RTRIM([SourceFileUrl])),N'') IS NOT NULL");
            t.HasCheckConstraint("CK_KnowledgeExtractions_ExtractionMethod", "[ExtractionMethod] IN ('AI','Manual')");
            t.HasCheckConstraint("CK_KnowledgeExtractions_ExtractionStatus",
                "[ExtractionStatus] IN ('Pending','Running','Completed','Failed')");
            t.HasCheckConstraint("CK_KnowledgeExtractions_ExtractedCount", "[ExtractedCount] IS NULL OR [ExtractedCount]>=0");
        });
        b.HasKey(x => x.ExtractionId).HasName("PK_KnowledgeExtractions");
        b.Property(x => x.ExtractionId).ValueGeneratedNever();
        b.Property(x => x.SourceFileUrl).HasMaxLength(1000);
        b.Property(x => x.ExtractionMethod).HasMaxLength(20).IsUnicode(false).IsRequired();
        b.Property(x => x.ExtractionStatus).HasMaxLength(20).IsUnicode(false).IsRequired();
        b.Property(x => x.ModelName).HasMaxLength(100);

        b.HasOne<Report>().WithMany().HasForeignKey(x => x.ReportId)
            .HasConstraintName("FK_KnowledgeExtractions_ReportId").OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(x => x.ReportId, "IX_KnowledgeExtractions_ReportId");
    }
}
