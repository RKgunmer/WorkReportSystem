using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Services;

public class AuditLogService : IAuditLogService
{
    // TODO AUDIT-01: 後続フェーズで実装する（MVP では 501）。管理者のみ。検索条件と個人情報の表示範囲は未確定。
    public Task<PagedResult<AuditLogModel>> ListAsync(int page, CancellationToken ct) =>
        throw new FeatureNotImplementedException("AUDIT-01");
}
