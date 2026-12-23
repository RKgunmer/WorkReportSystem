using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Interfaces;

public interface IReportService
{
    Task<ReportDetailModel> CreateDraftAsync(Guid caseId, ReportInput input, CancellationToken ct);       // REPORT-01
    Task<ReportDetailModel> GetAsync(Guid reportId, CancellationToken ct);                                // REPORT-02
    Task<ReportUpdateResult> UpdateDraftAsync(Guid reportId, ReportPatch patch, string? expectedRowVersion, CancellationToken ct);  // REPORT-03
    Task<RegisterResult> RegisterAsync(Guid reportId, string? expectedRowVersion, string? expectedCaseRowVersion, CancellationToken ct); // REPORT-04
    Task<CorrectReportResult> CorrectAsync(Guid reportId, ReportPatch patch, string? expectedRowVersion, CancellationToken ct);      // REPORT-05
    Task<VoidReportResult> VoidAsync(Guid reportId, string? expectedRowVersion, string? reason, CancellationToken ct);            // REPORT-06
}
