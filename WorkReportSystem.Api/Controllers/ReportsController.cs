using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkReportSystem.Api.DTOs;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Infrastructure.Authentication;

namespace WorkReportSystem.Api.Controllers;

[Route("api/reports/{reportId:guid}")]
public class ReportsController(IReportService reports, IPdfService pdfs) : ApiControllerBase
{
    /// <summary>REPORT-02 子報告書の取得</summary>
    [HttpGet]
    [ProducesResponseType<ReportDetailModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReportDetailModel>> Get(Guid reportId, CancellationToken ct) =>
        await reports.GetAsync(reportId, ct);

    /// <summary>REPORT-03 子報告書の下書き更新</summary>
    [HttpPatch("draft")]
    [ProducesResponseType<UpdateReportDraftResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<UpdateReportDraftResponse>> UpdateDraft(Guid reportId, UpdateReportDraftRequest request, CancellationToken ct) =>
        UpdateReportDraftResponse.From(await reports.UpdateDraftAsync(reportId, request.ToPatch(), request.ExpectedRowVersion, ct));

    /// <summary>REPORT-04 子報告書の本登録（親が下書きなら同時に本登録）</summary>
    [HttpPost("register")]
    [ProducesResponseType<RegisterResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RegisterResult>> Register(Guid reportId, RegisterReportRequest request, CancellationToken ct) =>
        await reports.RegisterAsync(reportId, request.ExpectedRowVersion, request.ExpectedCaseRowVersion, ct);

    /// <summary>REPORT-05 本登録済み報告書の訂正</summary>
    [HttpPatch]
    [ProducesResponseType<CorrectReportResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CorrectReportResult>> Correct(Guid reportId, CorrectReportRequest request, CancellationToken ct) =>
        await reports.CorrectAsync(reportId, request.ToPatch(), request.ExpectedRowVersion, ct);

    /// <summary>REPORT-06 本登録済み報告書の無効化（管理者のみ）</summary>
    [HttpPost("void")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<VoidReportResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<VoidReportResult>> Void(Guid reportId, VoidReportRequest request, CancellationToken ct) =>
        await reports.VoidAsync(reportId, request.ExpectedRowVersion, request.Reason, ct);

    /// <summary>PDF-01 報告書の PDF 出力（下書きは作成者と管理者のみ、DRAFT の透かし付き）</summary>
    [HttpGet("pdf")]
    [Produces("application/pdf", "application/problem+json")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Pdf(Guid reportId, CancellationToken ct)
    {
        var file = await pdfs.GenerateAsync(reportId, ct);
        // 客先情報を含み、毎回最新の内容から生成するため、途中の経路やブラウザーに残さない。
        Response.Headers.CacheControl = "no-store";
        return File(file.Content, "application/pdf", file.FileName);
    }
}
