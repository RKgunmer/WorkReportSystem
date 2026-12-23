using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Interfaces;

public interface IPdfService
{
    Task<PdfFile> GenerateAsync(Guid reportId, CancellationToken ct);   // PDF-01
}
