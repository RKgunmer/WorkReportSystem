namespace WorkReportSystem.Domain.Entities;

public class KnowledgeExtraction
{
    public Guid ExtractionId { get; set; }
    public Guid? ReportId { get; set; }
    public string? SourceFileUrl { get; set; }
    public string ExtractionMethod { get; set; } = null!;
    public string ExtractionStatus { get; set; } = null!;
    public int? ExtractedCount { get; set; }
    public string? ModelName { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
}
