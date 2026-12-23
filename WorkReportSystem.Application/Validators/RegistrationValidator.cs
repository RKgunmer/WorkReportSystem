using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Validators;

/// <summary>本登録・訂正時の親子必須項目。REPORT-04 で使用。REPORT-05 / CASE-06 は実装時に呼び出す。</summary>
public static class RegistrationValidator
{
    public static void ValidateCase(WorkCase workCase)
    {
        var e = new ValidationErrors();
        CheckCase(e, workCase);
        e.ThrowIfAny();
    }

    public static void Validate(
        WorkCase workCase, Report report, IReadOnlyCollection<ReportWorkType> workTypes, OtherWorkTypeRule otherRule)
    {
        var e = new ValidationErrors();
        CheckCase(e, workCase);
        CheckReport(e, report, workTypes, otherRule);
        e.ThrowIfAny();
    }

    /// <summary>親が本登録済みの場合は、子の項目だけを検証する。</summary>
    public static void ValidateReport(
        Report report, IReadOnlyCollection<ReportWorkType> workTypes, OtherWorkTypeRule otherRule)
    {
        var e = new ValidationErrors();
        CheckReport(e, report, workTypes, otherRule);
        e.ThrowIfAny();
    }

    private static void CheckReport(
        ValidationErrors e, Report report, IReadOnlyCollection<ReportWorkType> workTypes, OtherWorkTypeRule otherRule)
    {
        if (report.WorkStartDate is null) e.Add("workStartDate", "本登録には入力が必須です。");
        if (report.WorkEndDate is null) e.Add("workEndDate", "本登録には入力が必須です。");
        if (report.WorkStartDate > report.WorkEndDate) e.Add("workEndDate", "作業終了日は開始日以降にしてください。");
        e.Required("machineName", report.MachineName);
        e.Required("serialNumber", report.SerialNumber);
        e.Required("manufactureYearMonth", report.ManufactureYearMonth);
        e.Required("controlBoxType", report.ControlBoxType);
        e.Required("requestDetails", report.RequestDetails);
        e.Required("workDetails", report.WorkDetails);
        if (workTypes.Count == 0) e.Add("workTypes", "作業区分を1つ以上選択してください。");

        otherRule.Check(e, workTypes.Select(x => ((string?)x.WorkTypeCode, x.OtherText)));
    }

    private static void CheckCase(ValidationErrors e, WorkCase c)
    {
        e.Required("customerName", c.CustomerName);
        e.Required("customerContactName", c.CustomerContactName);
        e.Required("postalCode", c.PostalCode);
        e.Required("prefectureCode", c.PrefectureCode);
        e.Required("cityAddress", c.CityAddress);
    }
}
