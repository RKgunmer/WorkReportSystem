using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence.Configurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("AuditLogs");
        b.HasKey(x => x.AuditId).HasName("PK_AuditLogs");
        b.Property(x => x.AuditId).UseIdentityColumn();
        b.Property(x => x.TargetType).HasMaxLength(20).IsUnicode(false).IsRequired();
        b.Property(x => x.Action).HasMaxLength(40).IsUnicode(false).IsRequired();

        b.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId)
            .HasConstraintName("FK_AuditLogs_ActorUserId").OnDelete(DeleteBehavior.NoAction);

        b.HasIndex(x => new { x.TargetType, x.TargetId }, "IX_AuditLogs_TargetType_TargetId");
    }
}
