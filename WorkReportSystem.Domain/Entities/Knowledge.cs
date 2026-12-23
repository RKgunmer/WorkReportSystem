namespace WorkReportSystem.Domain.Entities;

public class Knowledge
{
    public Guid KnowledgeId { get; set; }
    public string KnowledgeType { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string? MachineModel { get; set; }
    public string? Component { get; set; }
    public string? Symptom { get; set; }
    public string? Cause { get; set; }
    public string? CauseStatus { get; set; }
    public string? Diagnosis { get; set; }
    public string? ActionTaken { get; set; }
    public string? Result { get; set; }
    public string? ResidualRisk { get; set; }
    public string? TechnicalNote { get; set; }
    public string ReviewStatus { get; set; } = "Candidate";
    public string CreationMethod { get; set; } = null!;
    public Guid? ExtractionId { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = null!;
}
