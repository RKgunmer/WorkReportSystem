using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class WorkTypeMasterConfiguration : IEntityTypeConfiguration<WorkTypeMaster>
{
    public void Configure(EntityTypeBuilder<WorkTypeMaster> b)
    {
        b.ToTable("WorkTypeMaster");
        b.HasKey(x => x.WorkTypeCode).HasName("PK_WorkTypeMaster");
        b.Property(x => x.WorkTypeCode).HasMaxLength(20).IsUnicode(false).ValueGeneratedNever();
        b.Property(x => x.WorkTypeName).HasMaxLength(50).IsRequired();
        b.Property(x => x.IsActive).HasDefaultValue(true, "DF_WorkTypeMaster_IsActive");
    }
}
