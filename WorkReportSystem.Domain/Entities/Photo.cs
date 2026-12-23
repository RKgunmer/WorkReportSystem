namespace WorkReportSystem.Domain.Entities;

public class Photo
{
    public Guid PhotoId { get; set; }
    public Guid ReportId { get; set; }
    public byte SortOrder { get; set; }
    public string OriginalStorageKey { get; set; } = null!;
    public string? EditedStorageKey { get; set; }
    public string? AnnotationJson { get; set; }
    public string? Comment { get; set; }
    public DateTime UploadedAt { get; set; }
}
