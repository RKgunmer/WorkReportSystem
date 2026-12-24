namespace WorkReportSystem.Application.Models;

/// <summary>
/// PDF-01 で印字する内容。社内メモ (PrivateMemo) と無効化理由 (VoidReason) は印字しないため項目を持たない。
/// 日時は JST に変換済み。date 型は変換しない。
/// </summary>
public record ReportPdfModel(
    string ReportNo,
    int ReportVersion,
    DateTimeOffset OutputAt,
    DateOnly CreatedDate,
    string CaseNo,
    string WorkerName,
    PdfCustomer Customer,
    DateOnly? WorkStartDate,
    DateOnly? WorkEndDate,
    string? MachineName,
    string? SerialNumber,
    string? ManufactureYearMonth,
    string? ControlBoxType,
    string? ControlBoxModel,
    IReadOnlyList<PdfWorkType> WorkTypes,
    string? WorkConditions,
    string? RequestDetails,
    string? WorkDetails,
    string? Symptom,
    string? Cause,
    string? ActionTaken,
    string? FollowUp);

/// <summary>親案件の客先情報。出力時点の最新値。</summary>
public record PdfCustomer(
    string? Name, string? Department, string? Position, string? ContactName, string? PostalCode,
    string? PrefectureName, string? CityAddress, string? PhoneNumber, string? FaxNumber, string? EmailAddress);

public record PdfWorkType(string Name, string? OtherText);
