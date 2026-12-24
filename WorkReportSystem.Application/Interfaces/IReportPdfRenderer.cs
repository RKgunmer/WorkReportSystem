using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Interfaces;

/// <summary>帳票の描画。QuestPDF を使う実装は Infrastructure に置く。</summary>
public interface IReportPdfRenderer
{
    byte[] Render(ReportPdfModel model);
}
