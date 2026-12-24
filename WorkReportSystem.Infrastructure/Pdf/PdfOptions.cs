namespace WorkReportSystem.Infrastructure.Pdf;

public class PdfOptions
{
    public const string Section = "Pdf";

    /// <summary>
    /// QuestPDF のライセンス種別 (Community / Professional / Enterprise)。
    /// 利用条件は組織ごとに異なるため、コードで既定値を決めない。
    /// </summary>
    public string? License { get; set; }

    /// <summary>
    /// サーバーにインストールされている日本語フォントの名前。名前は OS の表示言語で変わる
    /// （日本語版 Windows は「BIZ UDPゴシック」、英語版は「BIZ UDPGothic」）。
    /// </summary>
    public string FontFamily { get; set; } = "BIZ UDPゴシック";
}
