using System.Text.RegularExpressions;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Validators;

/// <summary>下書き・訂正に共通する桁数と形式の検証。NULL は許可する。</summary>
public static partial class ReportDraftValidator
{
    public static readonly IReadOnlyList<string> ControlBoxTypes = ["Standard", "Other"];

    [GeneratedRegex(@"^[0-9]{4}-(0[1-9]|1[0-2])\z")]
    private static partial Regex YearMonthPattern();

    /// <summary>
    /// 空文字・空白のみを NULL にしてから検証し、保存してよい値を返す。
    /// 作業区分コードのマスタ存在確認は呼び出し側で行う。
    /// </summary>
    public static ReportInput NormalizeAndValidate(ReportInput input)
    {
        var normalized = input with
        {
            MachineName = InputNormalizer.BlankToNull(input.MachineName),
            SerialNumber = InputNormalizer.BlankToNull(input.SerialNumber),
            ManufactureYearMonth = InputNormalizer.BlankToNull(input.ManufactureYearMonth),
            ControlBoxType = InputNormalizer.BlankToNull(input.ControlBoxType),
            ControlBoxModel = InputNormalizer.BlankToNull(input.ControlBoxModel),
            WorkConditions = InputNormalizer.BlankToNull(input.WorkConditions),
            RequestDetails = InputNormalizer.BlankToNull(input.RequestDetails),
            WorkDetails = InputNormalizer.BlankToNull(input.WorkDetails),
            Symptom = InputNormalizer.BlankToNull(input.Symptom),
            Cause = InputNormalizer.BlankToNull(input.Cause),
            ActionTaken = InputNormalizer.BlankToNull(input.ActionTaken),
            FollowUp = InputNormalizer.BlankToNull(input.FollowUp),
            PrivateMemo = InputNormalizer.BlankToNull(input.PrivateMemo),
            // null の要素は検証でエラーにするため、そのまま残す。
            WorkTypes = input.WorkTypes?
                .Select(x => x is null ? x! : x with { OtherText = InputNormalizer.BlankToNull(x.OtherText) })
                .ToList()
        };
        Validate(normalized);
        return normalized;
    }

    private static void Validate(ReportInput input)
    {
        var e = new ValidationErrors();
        e.MaxLength("machineName", input.MachineName, 150);
        e.MaxLength("serialNumber", input.SerialNumber, 100);
        e.MaxLength("controlBoxModel", input.ControlBoxModel, 100);

        if (!string.IsNullOrEmpty(input.ManufactureYearMonth) && !YearMonthPattern().IsMatch(input.ManufactureYearMonth))
            e.Add("manufactureYearMonth", "YYYY-MM形式で入力してください。");
        if (!string.IsNullOrEmpty(input.ControlBoxType) && !ControlBoxTypes.Contains(input.ControlBoxType))
            e.Add("controlBoxType", "Standard または Other を指定してください。");
        if (input.WorkStartDate > input.WorkEndDate)
            e.Add("workEndDate", "作業終了日は開始日以降にしてください。");

        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var workType in input.WorkTypes ?? [])
        {
            if (workType is null || string.IsNullOrWhiteSpace(workType.WorkTypeCode))
            {
                e.Add("workTypes", "作業区分コードを指定してください。");
                continue;
            }
            e.MaxLength("workTypes", workType.WorkTypeCode, 20);
            e.MaxLength("workTypes", workType.OtherText, 100);
            if (!codes.Add(workType.WorkTypeCode)) e.Add("workTypes", "作業区分が重複しています。");
        }

        e.ThrowIfAny();
    }
}
