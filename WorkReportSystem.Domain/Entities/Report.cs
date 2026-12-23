namespace WorkReportSystem.Domain.Entities;

/// <summary>子報告書。無効化は Status = Voided で表す（IsVoided は持たない）。</summary>
public class Report
{
    public Guid ReportId { get; set; }
    public Guid CaseId { get; set; }
    public string? ReportNo { get; set; }
    public string Status { get; set; } = RecordStatus.Draft;
    public int ReportVersion { get; set; } = 1;
    public DateOnly? WorkStartDate { get; set; }
    public DateOnly? WorkEndDate { get; set; }
    public string? MachineName { get; set; }
    public string? SerialNumber { get; set; }
    public string? ManufactureYearMonth { get; set; }
    public string? ControlBoxType { get; set; }
    public string? ControlBoxModel { get; set; }
    public string? WorkConditions { get; set; }
    public string? RequestDetails { get; set; }
    public string? WorkDetails { get; set; }
    public string? Symptom { get; set; }
    public string? Cause { get; set; }
    public string? ActionTaken { get; set; }
    public string? FollowUp { get; set; }
    public string? PrivateMemo { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid UpdatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? RegisteredAt { get; set; }
    public byte[] RowVersion { get; set; } = null!;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    /// <summary>無効化理由 (REPORT-06)。DDL v4 への追加列。</summary>
    public string? VoidReason { get; set; }
}
