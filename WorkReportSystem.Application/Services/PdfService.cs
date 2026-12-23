using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Services;

public class PdfService : IPdfService
{
    // TODO PDF-01: Registered は全員、Draft は作成者＋管理者。Voided は出力不可。
    //   Draft は DRAFT 透かし、PrivateMemo 除外、最新の親情報を反映。ファイルは保存せず AuditLogs に記録。
    public Task<PdfFile> GenerateAsync(Guid reportId, CancellationToken ct) =>
        throw new FeatureNotImplementedException("PDF-01");
}
