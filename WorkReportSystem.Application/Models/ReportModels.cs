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

/// <summary>REPORT-05 の結果。ReportNo は訂正前と同じ。</summary>
public record CorrectReportResult(
    Guid ReportId, string ReportNo, string Status, int ReportVersion, DateTimeOffset UpdatedAt, string RowVersion);

/// <summary>REPORT-06 の結果。ReportNo は無効化前と同じ。</summary>
public record VoidReportResult(
    Guid ReportId, string ReportNo, string Status, DateTimeOffset UpdatedAt, string RowVersion);

/// <summary>CASE-05 の 1 件。VoidReason と PrivateMemo は含めない。</summary>
public record ReportSummaryModel(
    Guid ReportId, string? ReportNo, string Status, int ReportVersion, DateOnly? WorkStartDate, DateOnly? WorkEndDate,
    string? MachineName, string? SerialNumber, DateTimeOffset? RegisteredAt, DateTimeOffset UpdatedAt);

public record ReportDetailModel(
    Guid ReportId, Guid CaseId, string? ReportNo, string Status, int ReportVersion, ReportInput Content,
    Guid CreatedBy, DateTimeOffset CreatedAt, Guid UpdatedBy, DateTimeOffset UpdatedAt,
    DateTimeOffset? RegisteredAt, string RowVersion);

public record RegisterResult(
    Guid ReportId, Guid CaseId, string CaseNo, string ReportNo, string Status,
    DateTimeOffset RegisteredAt, DateTimeOffset UpdatedAt, string CaseRowVersion, string ReportRowVersion);
