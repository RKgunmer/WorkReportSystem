using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Interfaces;

public interface IAuditLogService
{
    Task<PagedResult<AuditLogModel>> ListAsync(int page, CancellationToken ct);   // AUDIT-01
}
