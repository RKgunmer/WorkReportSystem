using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class PhotoConfiguration : IEntityTypeConfiguration<Photo>
{
    public void Configure(EntityTypeBuilder<Photo> b)
    {
        b.ToTable("Photos", t => t.HasCheckConstraint("CK_Photos_SortOrder", "[SortOrder] BETWEEN 1 AND 8"));
        b.HasKey(x => x.PhotoId).HasName("PK_Photos");
        b.Property(x => x.PhotoId).ValueGeneratedNever();
        b.Property(x => x.OriginalStorageKey).HasMaxLength(500).IsRequired();
        b.Property(x => x.EditedStorageKey).HasMaxLength(500);
        b.Property(x => x.Comment).HasMaxLength(500);

        b.HasOne<Report>().WithMany().HasForeignKey(x => x.ReportId)
            .HasConstraintName("FK_Photos_ReportId").OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(x => new { x.ReportId, x.SortOrder }, "UX_Photos_ReportId_SortOrder").IsUnique();
    }
}
