using Microsoft.AspNetCore.Mvc;
using WorkReportSystem.Api.DTOs;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Api.Controllers;

[Route("api/cases")]
public class CasesController(ICaseService cases, IReportService reports) : ApiControllerBase
{
    /// <summary>CASE-01 本登録案件の検索・一覧</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<CaseSummaryModel>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResult<CaseSummaryModel>>> Search([FromQuery] CaseSearchRequest request, CancellationToken ct) =>
        await cases.SearchAsync(request.ToQuery(), ct);

    /// <summary>CASE-02 親案件の取得</summary>
    [HttpGet("{caseId:guid}")]
    [ProducesResponseType<CaseDetailModel>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CaseDetailModel>> Get(Guid caseId, CancellationToken ct) =>
        await cases.GetAsync(caseId, ct);

    /// <summary>CASE-03 親案件の下書き作成</summary>
    [HttpPost]
    [ProducesResponseType<CreateCaseResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CreateCaseResponse>> Create(CreateCaseRequest request, CancellationToken ct)
    {
        var created = await cases.CreateDraftAsync(request.ToInput(), ct);
        return CreatedAtAction(nameof(Get), new { caseId = created.CaseId }, CreateCaseResponse.From(created));
    }

    /// <summary>CASE-04 親案件の下書き更新</summary>
    [HttpPatch("{caseId:guid}/draft")]
    [ProducesResponseType<UpdateCaseDraftResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<UpdateCaseDraftResponse>> UpdateDraft(Guid caseId, UpdateCaseDraftRequest request, CancellationToken ct) =>
        UpdateCaseDraftResponse.From(await cases.UpdateDraftAsync(caseId, request.ToPatch(), request.ExpectedRowVersion, ct));

    /// <summary>CASE-05 案件の本登録済み子報告書一覧</summary>
    [HttpGet("{caseId:guid}/reports")]
    [ProducesResponseType<PagedResult<ReportSummaryModel>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResult<ReportSummaryModel>>> Reports(
        Guid caseId, [FromQuery] CaseReportsRequest request, CancellationToken ct) =>
        await cases.GetReportsAsync(caseId, request.ToQuery(), ct);

    /// <summary>CASE-06 本登録済み案件の客先情報の訂正</summary>
    [HttpPatch("{caseId:guid}")]
    [ProducesResponseType<CorrectCaseResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CorrectCaseResult>> Correct(Guid caseId, CorrectCaseRequest request, CancellationToken ct) =>
        await cases.CorrectAsync(caseId, request.ToPatch(), request.ExpectedRowVersion, ct);

    /// <summary>REPORT-01 子報告書の下書き作成</summary>
    [HttpPost("{caseId:guid}/reports")]
    [ProducesResponseType<CreateReportResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CreateReportResponse>> CreateReport(Guid caseId, CreateReportRequest request, CancellationToken ct)
    {
        var created = await reports.CreateDraftAsync(caseId, request.ToInput(), ct);
        return Created($"/api/reports/{created.ReportId}", CreateReportResponse.From(created));
    }
}
