namespace WorkReportSystem.Infrastructure.Pdf;

public class PdfOptions
{
    public const string Section = "Pdf";

    /// <summary>
    /// QuestPDF のライセンス種別 (Community / Professional / Enterprise)。
    /// 利用条件は組織ごとに異なるため、コードで既定値を決めない。
    /// </summary>
    public string? License { get; set; }

    /// <summary>帳票に印字する拠点の電話番号。リポジトリには置かず、環境の設定で渡す。未設定なら欄ごと印字しない。</summary>
    public string? CompanyPhone { get; set; }
}
