using System.Globalization;
using Microsoft.Extensions.Options;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Infrastructure.Pdf;

/// <summary>PDF-01 の帳票。MVP には写真欄を設けない。</summary>
public class QuestPdfReportRenderer(IOptions<PdfOptions> options) : IReportPdfRenderer
{
    public byte[] Render(ReportPdfModel model)
    {
        QuestPDF.Settings.License = ParseLicense(options.Value.License)
            ?? throw new InvalidOperationException(
                "PDF 設定エラー: Pdf:License に Community / Professional / Enterprise のいずれかを指定してください。");

        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(x => x.FontFamily(options.Value.FontFamily).FontSize(10).LineHeight(1.25f));
            page.Header().Element(c => Header(c, model));
            page.Content().PaddingTop(10).Column(column => Body(column, model));
            page.Footer().AlignCenter().Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(8));
                text.Span($"{model.ReportNo}  v{model.ReportVersion}  ");
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        }))
        .WithMetadata(new DocumentMetadata { Title = $"作業報告書 {model.ReportNo} v{model.ReportVersion}" })
        .GeneratePdf();
    }

    public static LicenseType? ParseLicense(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "COMMUNITY" => LicenseType.Community,
        "PROFESSIONAL" => LicenseType.Professional,
        "ENTERPRISE" => LicenseType.Enterprise,
        _ => null
    };

    private static void Header(IContainer container, ReportPdfModel model) =>
        container.BorderBottom(1).PaddingBottom(6).Row(row =>
        {
            row.RelativeItem().Text("作業報告書").FontSize(18).Bold();
            row.ConstantItem(220).AlignRight().Column(column =>
            {
                column.Item().AlignRight().Text($"報告書番号: {model.ReportNo}");
                column.Item().AlignRight().Text($"版: v{model.ReportVersion}");
                column.Item().AlignRight().Text(
                    $"出力日時: {model.OutputAt.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture)} (JST)");
            });
        });

    private static void Body(ColumnDescriptor column, ReportPdfModel m)
    {
        column.Spacing(8);

        Fields(column,
            ("案件番号", m.CaseNo),
            ("作成日", Date(m.CreatedDate)),
            ("作業担当者", m.WorkerName));

        var c = m.Customer;
        Heading(column, "客先情報");
        Fields(column,
            ("客先名", c.Name),
            ("部署", c.Department),
            ("役職", c.Position),
            ("担当者", c.ContactName),
            ("郵便番号", c.PostalCode),
            ("住所", $"{c.PrefectureName}{c.CityAddress}"),
            ("電話番号", c.PhoneNumber),
            ("FAX番号", c.FaxNumber),
            ("メール", c.EmailAddress));

        Heading(column, "作業・設備");
        Fields(column,
            ("作業期間", $"{Date(m.WorkStartDate)} ～ {Date(m.WorkEndDate)}"),
            ("作業区分", string.Join("、", m.WorkTypes.Select(x =>
                string.IsNullOrWhiteSpace(x.OtherText) ? x.Name : $"{x.Name}（{x.OtherText}）"))),
            ("機種名", m.MachineName),
            ("製造番号", m.SerialNumber),
            ("製造年月", m.ManufactureYearMonth),
            ("制御盤種別", m.ControlBoxType),
            ("制御盤型式", m.ControlBoxModel));

        Section(column, "作業条件", m.WorkConditions);
        Section(column, "依頼内容", m.RequestDetails);
        Section(column, "作業内容", m.WorkDetails);
        Section(column, "現象・症状", m.Symptom);
        Section(column, "原因・切り分け", m.Cause);
        Section(column, "処置内容", m.ActionTaken);
        Section(column, "今後の注意点", m.FollowUp);
    }

    private static void Heading(ColumnDescriptor column, string title) =>
        column.Item().EnsureSpace(50).Background(Colors.Grey.Lighten3).Padding(3).Text(title).Bold();

    private static void Fields(ColumnDescriptor column, params (string Label, string? Value)[] fields) =>
        column.Item().Column(rows =>
        {
            foreach (var (label, value) in fields)
                rows.Item().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(2).Row(row =>
                {
                    row.ConstantItem(90).Text(label).FontColor(Colors.Grey.Darken2);
                    row.RelativeItem().Text(value ?? string.Empty);
                });
        });

    private static void Section(ColumnDescriptor column, string title, string? body)
    {
        Heading(column, title);
        column.Item().PaddingHorizontal(3).Text(body ?? string.Empty);
    }

    private static string Date(DateOnly? value) =>
        value?.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture) ?? string.Empty;
}
