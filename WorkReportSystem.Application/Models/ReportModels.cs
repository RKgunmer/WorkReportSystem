namespace WorkReportSystem.Application.Models;

public record WorkTypeInput(string? WorkTypeCode, string? OtherText);

public record ReportInput(
    DateOnly? WorkStartDate,
    DateOnly? WorkEndDate,
    string? MachineName,
    string? SerialNumber,
    string? ManufactureYearMonth,
    string? ControlBoxType,
    string? ControlBoxModel,
    string? WorkConditions,
    string? RequestDetails,
    string? WorkDetails,
    string? Symptom,
    string? Cause,
    string? ActionTaken,
    string? FollowUp,
    string? PrivateMemo,
    IReadOnlyList<WorkTypeInput>? WorkTypes);

/// <summary>
/// PATCH の入力。Specified に含まれる項目だけを変更する (値が null ならクリア)。
/// Specified の要素は ReportInput のプロパティ名。
/// </summary>
public record ReportPatch(ReportInput Values, IReadOnlySet<string> Specified);

public record ReportUpdateResult(Guid ReportId, string Status, DateTimeOffset UpdatedAt, string RowVersion);

public record ReportSummaryModel(
    Guid ReportId, string? ReportNo, string Status, DateOnly? WorkStartDate, DateOnly? WorkEndDate, string? MachineName);

public record ReportDetailModel(
    Guid ReportId, Guid CaseId, string? ReportNo, string Status, int ReportVersion, ReportInput Content,
    Guid CreatedBy, DateTimeOffset CreatedAt, Guid UpdatedBy, DateTimeOffset UpdatedAt,
    DateTimeOffset? RegisteredAt, string RowVersion);

public record RegisterResult(
    Guid ReportId, Guid CaseId, string CaseNo, string ReportNo, string Status,
    DateTimeOffset RegisteredAt, DateTimeOffset UpdatedAt, string CaseRowVersion, string ReportRowVersion);
