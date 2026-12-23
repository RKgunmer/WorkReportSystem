namespace WorkReportSystem.Application.Validators;

/// <summary>REPORT-06 の無効化理由。必須で、長さは Reports.VoidReason の列定義に合わせる。</summary>
public static class VoidReasonValidator
{
    public const int MaxLength = 500;

    public static string Validate(string? reason)
    {
        var e = new ValidationErrors();
        if (string.IsNullOrWhiteSpace(reason)) e.Add("reason", "無効化理由を入力してください。");
        e.MaxLength("reason", reason, MaxLength);
        e.ThrowIfAny();
        return reason!;
    }
}
