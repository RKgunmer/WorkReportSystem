namespace WorkReportSystem.Domain.Entities;

public class ReportWorkType
{
    public Guid ReportId { get; set; }
    public string WorkTypeCode { get; set; } = null!;
    public string? OtherText { get; set; }
}
