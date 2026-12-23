using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Interfaces;

public interface IDraftService
{
    Task<PagedResult<DraftModel>> ListAsync(int page, CancellationToken ct);   // DRAFT-01
    Task DeleteCaseDraftAsync(Guid caseId, CancellationToken ct);              // DRAFT-02
    Task DeleteReportDraftAsync(Guid reportId, CancellationToken ct);          // DRAFT-03
}
