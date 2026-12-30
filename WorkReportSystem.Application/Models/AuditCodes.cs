namespace WorkReportSystem.Application.Models;

/// <summary>AuditLogs のコード値。テーブル定義書v8 の例に合わせて固定する。</summary>
public static class AuditCodes
{
    public const string TargetWorkCase = "WorkCase";
    public const string TargetReport = "Report";
    public const string TargetUser = "User";
    public const string ActionCreate = "Create";
    public const string ActionRegister = "Register";
    /// <summary>本登録後の訂正（REPORT-05）。下書き保存は監査対象外。</summary>
    public const string ActionUpdate = "Update";
    public const string ActionVoid = "Void";
    /// <summary>下書きの手動削除（論理削除）。</summary>
    public const string ActionDelete = "Delete";
    public const string ActionPdfExport = "PdfExport";
    /// <summary>利用者の無効化。</summary>
    public const string ActionDeactivate = "Deactivate";
    /// <summary>無効化した利用者を有効に戻す。</summary>
    public const string ActionActivate = "Activate";
}
