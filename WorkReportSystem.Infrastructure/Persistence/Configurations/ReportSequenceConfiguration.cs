using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class ReportSequenceConfiguration : IEntityTypeConfiguration<ReportSequence>
{
    public void Configure(EntityTypeBuilder<ReportSequence> b)
    {
        b.ToTable("ReportSequences");
        b.HasKey(x => x.SequenceKey).HasName("PK_ReportSequences");
        b.Property(x => x.SequenceKey).HasMaxLength(20).IsUnicode(false).ValueGeneratedNever();
    }
}
