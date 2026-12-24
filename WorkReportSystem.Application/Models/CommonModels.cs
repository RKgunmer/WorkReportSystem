namespace WorkReportSystem.Application.Models;

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
public record RowVersionResult(string RowVersion);
public record MeModel(Guid UserId, string? DisplayName, string? Email, bool IsAdmin, bool IsRegisteredUser, bool? IsActive);
public record LookupItem(string Code, string Name);
/// <summary>DRAFT-01 の 1 件。CreatedBy は下書き（案件または報告書）の作成者。</summary>
public record DraftModel(
    string Kind, Guid CaseId, Guid? ReportId, string? CustomerName,
    Guid CreatedBy, string CreatedByName, DateTimeOffset UpdatedAt);
public record PdfFile(string FileName, byte[] Content);
public record AuditLogModel(
    long AuditId, string TargetType, Guid TargetId, Guid ActorUserId, string Action,
    DateTimeOffset OccurredAt, int? ReportVersion, string? DetailsJson);

/// <summary>DB は UTC。応答は JST (+09:00)。date 型には適用しない。</summary>
public static class Jst
{
    public static DateTimeOffset FromUtc(DateTime utc) =>
        new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToOffset(TimeSpan.FromHours(9));
}
