using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Interfaces;

public interface ICaseService
{
    Task<PagedResult<CaseSummaryModel>> SearchAsync(CaseSearchQuery query, CancellationToken ct);         // CASE-01
    Task<CaseDetailModel> GetAsync(Guid caseId, CancellationToken ct);                                    // CASE-02
    Task<CaseDetailModel> CreateDraftAsync(CaseInput input, CancellationToken ct);                        // CASE-03
    Task<CaseUpdateResult> UpdateDraftAsync(Guid caseId, CasePatch patch, string? expectedRowVersion, CancellationToken ct);      // CASE-04
    Task<PagedResult<ReportSummaryModel>> GetReportsAsync(Guid caseId, CaseReportsQuery query, CancellationToken ct); // CASE-05
    Task<CorrectCaseResult> CorrectAsync(Guid caseId, CasePatch patch, string? expectedRowVersion, CancellationToken ct);          // CASE-06
}
