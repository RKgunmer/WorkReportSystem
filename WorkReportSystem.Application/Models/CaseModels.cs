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

public record CaseSummaryModel(Guid CaseId, string? CaseNo, string? CustomerName, DateTimeOffset UpdatedAt);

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