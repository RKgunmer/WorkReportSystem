using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Infrastructure.Authentication;

namespace WorkReportSystem.Api.Controllers;

[Route("api/drafts")]
public class DraftsController(IDraftService drafts) : ApiControllerBase
{
    /// <summary>DRAFT-01 下書き一覧（20 件ずつ。本人分、管理者は全件）</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<DraftModel>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResult<DraftModel>>> List([FromQuery] int page = 1, CancellationToken ct = default) =>
        await drafts.ListAsync(page, ct);

    /// <summary>DRAFT-02 案件の下書きの論理削除（管理者のみ）</summary>
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [HttpDelete("cases/{caseId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteCase(Guid caseId, CancellationToken ct)
    {
        await drafts.DeleteCaseDraftAsync(caseId, ct);
        return NoContent();
    }

    /// <summary>DRAFT-03 子報告書の下書きの論理削除（管理者のみ）</summary>
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [HttpDelete("reports/{reportId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteReport(Guid reportId, CancellationToken ct)
    {
        await drafts.DeleteReportDraftAsync(reportId, ct);
        return NoContent();
    }
}
