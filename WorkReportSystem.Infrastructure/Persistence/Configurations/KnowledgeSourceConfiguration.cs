using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class KnowledgeSourceConfiguration : IEntityTypeConfiguration<KnowledgeSource>
{
    public void Configure(EntityTypeBuilder<KnowledgeSource> b)
    {
        b.ToTable("KnowledgeSources", t => t.HasCheckConstraint("CK_KnowledgeSources_Source",
            "[ReportId] IS NOT NULL OR NULLIF(LTRIM(RTRIM([SourceFileUrl])),N'') IS NOT NULL"));
        b.HasKey(x => x.KnowledgeSourceId).HasName("PK_KnowledgeSources");
        b.Property(x => x.KnowledgeSourceId).ValueGeneratedNever();
        b.Property(x => x.SourceFileUrl).HasMaxLength(1000);
        b.Property(x => x.SourceLocation).HasMaxLength(200);

        b.HasOne<Knowledge>().WithMany().HasForeignKey(x => x.KnowledgeId)
            .HasConstraintName("FK_KnowledgeSources_KnowledgeId").OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Report>().WithMany().HasForeignKey(x => x.ReportId)
            .HasConstraintName("FK_KnowledgeSources_ReportId").OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(x => x.KnowledgeId, "IX_KnowledgeSources_KnowledgeId");
        b.HasIndex(x => x.ReportId, "IX_KnowledgeSources_ReportId");
    }
}
