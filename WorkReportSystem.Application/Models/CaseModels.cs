namespace WorkReportSystem.Application.Models;

/// <summary>親案件の編集可能項目。番号・作成者・作成日時などは含めない。</summary>
public record CaseInput(
    string? CustomerName,
    string? CustomerDepartment,
    string? CustomerPosition,
    string? CustomerContactName,
    string? PostalCode,
    string? PrefectureCode,
    string? CityAddress,
    string? PhoneNumber,
    string? FaxNumber,
    string? EmailAddress);

/// <summary>CASE-01 の 1 件。ReportCount は有効な本登録済みの子の件数（Voided は含めない）。</summary>
public record CaseSummaryModel(
    Guid CaseId, string? CaseNo, string? CustomerName, string? PrefectureCode, int ReportCount, DateTimeOffset UpdatedAt);

/// <summary>CASE-01 の検索条件。From / To は JST の日付で、子報告書の本登録日時に適用する。</summary>
public record CaseSearchQuery(
    string? Keyword, DateOnly? From, DateOnly? To, string? Status, string? WorkTypeCode, string? PrefectureCode,
    bool IncludeVoided, int Page, int PageSize, string? Sort);

/// <summary>CASE-05 の一覧条件。</summary>
public record CaseReportsQuery(bool IncludeVoided, int Page, int PageSize, string? Sort);

public record CaseDetailModel(
    Guid CaseId, string? CaseNo, string Status, CaseInput Customer,
    Guid CreatedBy, DateTimeOffset CreatedAt, Guid UpdatedBy, DateTimeOffset UpdatedAt,
    string RowVersion);

/// <summary>
/// PATCH の入力。Specified に含まれる項目だけを変更する (値が null ならクリア)。
/// Specified の要素は CaseInput のプロパティ名。
/// </summary>
public record CasePatch(CaseInput Values, IReadOnlySet<string> Specified);

public record CaseUpdateResult(Guid CaseId, string Status, DateTimeOffset UpdatedAt, string RowVersion);

/// <summary>CASE-06 の結果。CaseNo は訂正前と同じ。</summary>
public record CorrectCaseResult(Guid CaseId, string CaseNo, string Status, DateTimeOffset UpdatedAt, string RowVersion);
