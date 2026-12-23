using Microsoft.AspNetCore.Mvc;
using WorkReportSystem.Api.DTOs;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Api.Controllers;

[Route("api/cases")]
[ProducesResponseType(StatusCodes.Status501NotImplemented)]
public class CasesController(ICaseService cases, IReportService reports) : ApiControllerBase
{
    /// <summary>CASE-01（未実装）</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<CaseSummaryModel>>> Search([FromQuery] int page = 1, CancellationToken ct = default) =>
        await cases.SearchAsync(page, ct);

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

    /// <summary>CASE-05（未実装）</summary>
    [HttpGet("{caseId:guid}/reports")]
    public async Task<ActionResult<IReadOnlyList<ReportSummaryModel>>> Reports(Guid caseId, CancellationToken ct) =>
        Ok(await cases.GetReportsAsync(caseId, ct));

    /// <summary>CASE-06（未実装）</summary>
    [HttpPatch("{caseId:guid}")]
    public async Task<ActionResult<RowVersionResult>> UpdateRegistered(Guid caseId, UpdateCaseRequest request, CancellationToken ct) =>
        await cases.UpdateRegisteredAsync(caseId, request.ToInput(), request.ExpectedRowVersion, ct);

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
