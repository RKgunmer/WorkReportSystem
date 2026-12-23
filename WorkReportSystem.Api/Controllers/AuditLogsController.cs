using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Infrastructure.Authentication;

namespace WorkReportSystem.Api.Controllers;

[Route("api/admin/audit-logs")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
[ProducesResponseType(StatusCodes.Status501NotImplemented)]
public class AuditLogsController(IAuditLogService auditLogs) : ApiControllerBase
{
    /// <summary>AUDIT-01（未実装・管理者のみ）</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogModel>>> List([FromQuery] int page = 1, CancellationToken ct = default) =>
        await auditLogs.ListAsync(page, ct);
}
