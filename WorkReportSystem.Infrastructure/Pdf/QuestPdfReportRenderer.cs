using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.Options;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Infrastructure.Pdf;

/// <summary>
/// PDF-01 の帳票。既存の Excel 様式に準拠したモック（作業報告書_PDFモック_既存Excel準拠.pdf）に合わせる。
/// MVP には写真欄を設けない。
/// </summary>
public class QuestPdfReportRenderer(IOptions<PdfOptions> options) : IReportPdfRenderer
{
    private const string FontFamily = "BIZ UDPGothic";
    private const string Unregistered = "未登録";
    private const string NotEntered = "未入力";
    private const string Separator = "　／　";

    private static readonly Color TitleColor = Color.FromHex("#2F5B8C");
    private static readonly Color HeadingBackground = Color.FromHex("#EEF3F6");
    private static readonly Color LineColor = Color.FromHex("#B0BEC5");

    /// <summary>
    /// 同梱したフォントを登録する。動かす環境で帳票が変わらないように、サーバーのフォントは使わない。
    /// </summary>
    public static void RegisterFonts()
    {
        QuestPDF.Settings.UseSystemFonts = false;
        // 利用者が入力した特殊な文字 1 つで、出力全体が失敗しないようにする。
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;

        var assembly = Assembly.GetExecutingAssembly();
        foreach (var name in assembly.GetManifestResourceNames().Where(x => x.EndsWith(".ttf", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            FontManager.RegisterFontFromStream(stream);
        }
    }

    public byte[] Render(ReportPdfModel model)
    {
        QuestPDF.Settings.License = ParseLicense(options.Value.License)
            ?? throw new InvalidOperationException(
                "PDF 設定エラー: Pdf:License に Community / Professional / Enterprise のいずれかを指定してください。");

        var reportNo = model.ReportNo ?? Unregistered;
        var version = model.IsDraft ? "下書き" : $"v{model.ReportVersion}";

        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.MarginHorizontal(38);
            page.MarginVertical(34);
            page.DefaultTextStyle(x => x.FontFamily(FontFamily).FontSize(9.5f).LineHeight(1.35f));
            page.Header().Element(c => Header(c, model, reportNo));
            if (model.IsDraft) page.Foreground().Element(DraftWatermark);
            page.Content().PaddingTop(10).Column(column => Body(column, model, options.Value.CompanyPhone));
            page.Footer().Element(c => Footer(c, model, reportNo, version));
        }))
        .WithMetadata(new DocumentMetadata { Title = $"プレス作業報告書 {reportNo} {version}", Author = model.WorkerName })
        .GeneratePdf();
    }

    public static LicenseType? ParseLicense(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "COMMUNITY" => LicenseType.Community,
        "PROFESSIONAL" => LicenseType.Professional,
        "ENTERPRISE" => LicenseType.Enterprise,
        _ => null
    };

    /// <summary>全ページの中央に斜めに重ねる。見出しの背景に隠れないよう前面に置き、本文が読めるよう半透明にする。</summary>
    private static void DraftWatermark(IContainer container) =>
        container.AlignCenter().AlignMiddle().Rotate(-45)
            .Text("DRAFT").FontSize(120).Bold().FontColor(Color.FromARGB(48, 200, 0, 0));

    private static void Header(IContainer container, ReportPdfModel model, string reportNo) =>
        container.BorderBottom(0.75f).BorderColor(LineColor).PaddingBottom(8).Row(row =>
        {
            row.RelativeItem().AlignMiddle().Text("プレス作業報告書").FontSize(20).FontColor(TitleColor);
            row.ConstantItem(230).Column(column =>
            {
                column.Item().AlignRight().Text($"プレス作業報告書 NO. {reportNo}");
                column.Item().PaddingTop(5).AlignRight().Text($"作成日 {Date(model.CreatedDate)}").FontSize(8.5f);
            });
        });

    // モックにない項目（案件番号・作業担当者・版・出力日時）は、帳票の体裁を変えないように欄外へ小さく印字する。
    private static void Footer(IContainer container, ReportPdfModel model, string reportNo, string version) =>
        container.PaddingTop(6).DefaultTextStyle(x => x.FontSize(7).FontColor(Colors.Grey.Darken1)).Row(row =>
        {
            row.RelativeItem().Text(
                $"案件番号 {model.CaseNo ?? Unregistered}　作業担当者 {model.WorkerName}　版 {version}　" +
                $"出力日時 {model.OutputAt.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture)} (JST)");
            row.AutoItem().Text(text =>
            {
                text.Span($"{reportNo}  ");
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        });

    private static void Body(ColumnDescriptor column, ReportPdfModel m, string? companyPhone)
    {
        column.Spacing(9);

        column.Item().PaddingBottom(4).Column(greeting =>
        {
            greeting.Spacing(3);
            greeting.Item().Text("貴社ますますご清祥のこととお喜び申し上げます。").FontSize(8.5f);
            greeting.Item().Text("平素は格別のお引き立てを賜り、ありがたく厚く御礼申し上げます。").FontSize(8.5f);
            greeting.Item().Text("下記の通り、作業を実施致しましたのでご報告申し上げます。").FontSize(8.5f);
        });

        var c = m.Customer;
        Section(column, "【お客先名】", c.Name, 11);
        Section(column, "【所在地】", Join("　", c.PostalCode is null ? null : $"〒{c.PostalCode}", $"{c.PrefectureName}{c.CityAddress}"));
        Section(column, "【御担当者名】", Join("　", c.Department, c.Position, Honorific(c.ContactName)));
        Section(column, "【ご連絡先】",
            $"TEL：{c.PhoneNumber ?? NotEntered}　　FAX：{c.FaxNumber ?? NotEntered}　　メール：{c.EmailAddress ?? NotEntered}");
        column.Item().LineHorizontal(0.75f).LineColor(LineColor);

        Section(column, "○ 作業区分", string.Join("　　", m.WorkTypes.Select(WorkType)));
        Section(column, "○ 機種名・製造番号・製造年月・制御ボックス型式", string.Join(Separator,
            m.MachineName ?? NotEntered, m.SerialNumber ?? NotEntered, YearMonth(m.ManufactureYearMonth), ControlBox(m)));
        Section(column, "○ 作業の条件", m.WorkConditions);
        Section(column, "○ 依頼内容", m.RequestDetails);
        Section(column, "○ 作業・確認内容", m.WorkDetails);

        // モックに欄がない項目。入力した内容が帳票から抜けないように、値がある場合だけ続けて印字する。
        OptionalSection(column, "○ 現象・症状", m.Symptom);
        OptionalSection(column, "○ 原因・切り分け", m.Cause);
        OptionalSection(column, "○ 処置内容", m.ActionTaken);
        OptionalSection(column, "○ 今後の注意点", m.FollowUp);

        column.Item().PaddingTop(6).BorderTop(0.75f).BorderColor(LineColor).PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text($"作業実施日　{Date(m.WorkStartDate)} ～ {Date(m.WorkEndDate)}");
            if (!string.IsNullOrWhiteSpace(companyPhone))
                row.AutoItem().Text($"会社連絡先　TEL：{companyPhone.Trim()}").FontSize(8.5f);
        });
    }

    // 見出しだけがページの末尾に残らないように、見出しと本文をまとめて改ページを判定する。
    private static void Section(ColumnDescriptor column, string title, string? body, float fontSize = 9.5f) =>
        column.Item().EnsureSpace(55).Column(section =>
        {
            section.Spacing(5);
            section.Item().Background(HeadingBackground).PaddingVertical(4).PaddingHorizontal(8).Text(title);
            section.Item().PaddingHorizontal(8).Text(body ?? string.Empty).FontSize(fontSize);
        });

    private static void OptionalSection(ColumnDescriptor column, string title, string? body)
    {
        if (!string.IsNullOrWhiteSpace(body)) Section(column, title, body);
    }

    private static string WorkType(PdfWorkType x)
    {
        var name = x.IsSelected && !string.IsNullOrWhiteSpace(x.OtherText) ? $"{x.Name}（{x.OtherText}）" : x.Name;
        return $"{name}　{(x.IsSelected ? "■" : "□")}";
    }

    private static string ControlBox(ReportPdfModel m) => m.ControlBoxType switch
    {
        null => NotEntered,
        "Standard" => $"標準型式（{m.ControlBoxModel ?? "詳細なし"}）",
        _ => $"その他（{m.ControlBoxModel ?? "詳細なし"}）"
    };

    private static string? Honorific(string? name) =>
        name is null || name.EndsWith('様') ? name : $"{name} 様";

    private static string Join(string separator, params string?[] values) =>
        string.Join(separator, values.Where(x => !string.IsNullOrWhiteSpace(x)));

    // 保存値は YYYY-MM。検証済みだが、想定外の値はそのまま印字する。
    private static string YearMonth(string? value) =>
        value is null ? NotEntered
        : DateTime.TryParseExact(value, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? $"{date.Year}年{date.Month}月" : value;

    private static string Date(DateOnly? value) =>
        value is { } date ? $"{date.Year}年{date.Month}月{date.Day}日" : NotEntered;
}
