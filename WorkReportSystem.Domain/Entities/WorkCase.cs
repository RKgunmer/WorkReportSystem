namespace WorkReportSystem.Domain.Entities;

/// <summary>親案件。RegisteredAt 列は DDL v4 に存在しないため持たない。</summary>
public class WorkCase
{
    public Guid CaseId { get; set; }
    public string? CaseNo { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerDepartment { get; set; }
    public string? CustomerPosition { get; set; }
    public string? CustomerContactName { get; set; }
    public string? PostalCode { get; set; }
    public string? PrefectureCode { get; set; }
    public string? CityAddress { get; set; }
    public string? PhoneNumber { get; set; }
    public string? FaxNumber { get; set; }
    public string? EmailAddress { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid UpdatedBy { get; set; }
    public DateTime UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = null!;
    public string Status { get; set; } = RecordStatus.Draft;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
}
