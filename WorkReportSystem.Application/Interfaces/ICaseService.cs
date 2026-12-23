using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Interfaces;

public interface ICaseService
{
    Task<PagedResult<CaseSummaryModel>> SearchAsync(int page, CancellationToken ct);                      // CASE-01
    Task<CaseDetailModel> GetAsync(Guid caseId, CancellationToken ct);                                    // CASE-02
    Task<CaseDetailModel> CreateDraftAsync(CaseInput input, CancellationToken ct);                        // CASE-03
    Task<CaseUpdateResult> UpdateDraftAsync(Guid caseId, CasePatch patch, string? expectedRowVersion, CancellationToken ct);      // CASE-04
    Task<IReadOnlyList<ReportSummaryModel>> GetReportsAsync(Guid caseId, CancellationToken ct);           // CASE-05
    Task<RowVersionResult> UpdateRegisteredAsync(Guid caseId, CaseInput input, string? expectedRowVersion, CancellationToken ct); // CASE-06
}
