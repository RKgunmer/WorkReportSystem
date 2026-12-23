namespace WorkReportSystem.Domain.Entities;

public class KnowledgeSource
{
    public Guid KnowledgeSourceId { get; set; }
    public Guid KnowledgeId { get; set; }
    public Guid? ReportId { get; set; }
    public string? SourceFileUrl { get; set; }
    public string? SourceLocation { get; set; }
    public string? SourceExcerpt { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
