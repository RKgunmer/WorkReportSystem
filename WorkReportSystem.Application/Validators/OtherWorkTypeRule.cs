using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Validators;

/// <summary>「その他」の作業区分を選んだ場合は OtherText を必須にする。対象コードは構成で指定する。</summary>
public sealed class OtherWorkTypeRule(IEnumerable<string>? codes)
{
    private readonly HashSet<string> _codes = new(
        (codes ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()),
        StringComparer.OrdinalIgnoreCase);

    public bool IsConfigured => _codes.Count > 0;

    public void Ensure(IReadOnlyList<WorkTypeInput>? workTypes)
    {
        var e = new ValidationErrors();
        Check(e, (workTypes ?? []).Select(x => (x.WorkTypeCode, x.OtherText)));
        e.ThrowIfAny();
    }

    internal void Check(ValidationErrors errors, IEnumerable<(string? Code, string? OtherText)> workTypes)
    {
        if (workTypes.Any(x => x.Code is not null && _codes.Contains(x.Code) && string.IsNullOrWhiteSpace(x.OtherText)))
            errors.Add("workTypes", "「その他」を選択した場合は、内容を入力してください。");
    }
}
