using WorkReportSystem.Application.Models;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Validators;

/// <summary>CASE-01・05 のクエリ検証。違反は 422。並び順は許可した値だけを受け付ける。</summary>
public static class CaseSearchValidator
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxKeywordLength = 100;

    public const string CaseSortDefault = "updatedAt_desc";
    public const string ReportSortDefault = "registeredAt_desc";

    public static readonly IReadOnlyList<string> CaseSorts =
        [CaseSortDefault, "updatedAt_asc", "caseNo_desc", "caseNo_asc", "customerName_desc", "customerName_asc"];

    public static readonly IReadOnlyList<string> ReportSorts =
        [ReportSortDefault, "registeredAt_asc", "reportNo_desc", "reportNo_asc"];

    public static CaseSearchQuery NormalizeAndValidate(CaseSearchQuery query)
    {
        var errors = new ValidationErrors();

        var keyword = InputNormalizer.BlankToNull(query.Keyword)?.Trim();
        errors.MaxLength("keyword", keyword, MaxKeywordLength);

        var workTypeCode = InputNormalizer.BlankToNull(query.WorkTypeCode)?.Trim();
        errors.MaxLength("workTypeCode", workTypeCode, 20);

        var prefectureCode = InputNormalizer.BlankToNull(query.PrefectureCode)?.Trim();
        errors.MaxLength("prefectureCode", prefectureCode, 2);

        if (query.From > query.To) errors.Add("to", "終了日は開始日以降にしてください。");

        string? status = null;
        if (InputNormalizer.BlankToNull(query.Status)?.Trim() is { } requested)
        {
            if (string.Equals(requested, RecordStatus.Registered, StringComparison.OrdinalIgnoreCase))
                status = RecordStatus.Registered;
            else if (string.Equals(requested, RecordStatus.Voided, StringComparison.OrdinalIgnoreCase))
                status = RecordStatus.Voided;
            else
                errors.Add("status", "Registered か Voided を指定してください。");

            if (status == RecordStatus.Voided && !query.IncludeVoided)
                errors.Add("status", "Voided を指定する場合は includeVoided=true が必要です。");
        }

        CheckPaging(errors, query.Page, query.PageSize);
        var sort = ResolveSort(errors, query.Sort, CaseSorts);
        errors.ThrowIfAny();

        return query with
        {
            Keyword = keyword, WorkTypeCode = workTypeCode, PrefectureCode = prefectureCode,
            Status = status, Sort = sort
        };
    }

    public static CaseReportsQuery NormalizeAndValidate(CaseReportsQuery query)
    {
        var errors = new ValidationErrors();
        CheckPaging(errors, query.Page, query.PageSize);
        var sort = ResolveSort(errors, query.Sort, ReportSorts);
        errors.ThrowIfAny();
        return query with { Sort = sort };
    }

    private static void CheckPaging(ValidationErrors errors, int page, int pageSize)
    {
        if (page < 1) errors.Add("page", "1 以上を指定してください。");
        if (pageSize is < 1 or > MaxPageSize) errors.Add("pageSize", $"1〜{MaxPageSize} を指定してください。");
    }

    // 許可リストの先頭が既定値。
    private static string ResolveSort(ValidationErrors errors, string? sort, IReadOnlyList<string> allowed)
    {
        if (InputNormalizer.BlankToNull(sort)?.Trim() is not { } requested) return allowed[0];

        var match = allowed.FirstOrDefault(x => string.Equals(x, requested, StringComparison.OrdinalIgnoreCase));
        if (match is null) errors.Add("sort", $"指定できる値は {string.Join(", ", allowed)} です。");
        return match ?? allowed[0];
    }
}
