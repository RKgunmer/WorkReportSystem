namespace WorkReportSystem.Domain.Entities;

public class WorkTypeMaster
{
    public string WorkTypeCode { get; set; } = null!;
    public string WorkTypeName { get; set; } = null!;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
