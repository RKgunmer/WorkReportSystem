using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Services;

public class DraftService : IDraftService
{
    // TODO DRAFT-01: 本人分のみ（管理者は全件）。20件ずつ。IsDeleted = 0。
    public Task<PagedResult<DraftModel>> ListAsync(int page, CancellationToken ct) =>
        throw new FeatureNotImplementedException("DRAFT-01");

    // TODO DRAFT-02: 管理者のみ。Draft、UpdatedAt から180日経過、有効な子ゼロを単一トランザクションで再確認し論理削除＋監査。
    public Task DeleteCaseDraftAsync(Guid caseId, CancellationToken ct) =>
        throw new FeatureNotImplementedException("DRAFT-02");

    // TODO DRAFT-03: 管理者のみ。Draft、180日経過を再確認し論理削除＋監査。
    public Task DeleteReportDraftAsync(Guid reportId, CancellationToken ct) =>
        throw new FeatureNotImplementedException("DRAFT-03");
}
