namespace WorkReportSystem.Domain.Entities;

public class AuditLog
{
    public long AuditId { get; set; }
    public string TargetType { get; set; } = null!;
    public Guid TargetId { get; set; }
    public Guid ActorUserId { get; set; }
    public string Action { get; set; } = null!;
    public DateTime OccurredAt { get; set; }
    public int? ReportVersion { get; set; }
    public string? DetailsJson { get; set; }
}
