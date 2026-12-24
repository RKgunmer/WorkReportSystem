using Microsoft.EntityFrameworkCore;
using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Application.Validators;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Services;

public class DraftService(IAppDbContext db, ICurrentUser currentUser) : IDraftService
{
    public const int PageSize = 20;
    public const string CaseKind = "Case";
    public const string ReportKind = "Report";

    // DRAFT-01: 案件と報告書の下書きを 1 つの一覧にする。本人分のみ、管理者は全件。参照系のため監査ログは記録しない。
    public async Task<PagedResult<DraftModel>> ListAsync(int page, CancellationToken ct)
    {
        if (page < 1)
            throw new ValidationFailedException(new Dictionary<string, string[]>
            {
                ["page"] = ["1 以上を指定してください。"]
            });

        var cases = db.WorkCases.AsNoTracking()
            .Where(x => !x.IsDeleted && x.Status == RecordStatus.Draft);
        var reports = db.Reports.AsNoTracking()
            .Where(x => !x.IsDeleted && x.Status == RecordStatus.Draft);
        if (!currentUser.IsAdmin)
        {
            var userId = currentUser.UserId;
            cases = cases.Where(x => x.CreatedBy == userId);
            // 報告書は報告書の作成者で判定する（親案件の作成者ではない）。
            reports = reports.Where(x => x.CreatedBy == userId);
        }

        var users = db.Users.AsNoTracking();
        var caseRows =
            from c in cases
            join u in users on c.CreatedBy equals u.UserId
            select new DraftRow
            {
                Kind = CaseKind, CaseId = c.CaseId, ReportId = null, CustomerName = c.CustomerName,
                CreatedBy = c.CreatedBy, CreatedByName = u.DisplayName, UpdatedAt = c.UpdatedAt
            };
        // 親が論理削除されていれば出さない。客先名は親の値。
        var reportRows =
            from r in reports
            join c in db.WorkCases.AsNoTracking() on r.CaseId equals c.CaseId
            join u in users on r.CreatedBy equals u.UserId
            where !c.IsDeleted
            select new DraftRow
            {
                Kind = ReportKind, CaseId = r.CaseId, ReportId = r.ReportId,
                CustomerName = c.CustomerName, CreatedBy = r.CreatedBy, CreatedByName = u.DisplayName,
                UpdatedAt = r.UpdatedAt
            };
        var drafts = caseRows.Concat(reportRows);

        // 親と子を 1 つの SQL で読むため、親→子の順にロックする更新とデッドロックすることがある。
        return await db.ReadWithDeadlockRetryAsync(() => ReadPageAsync(drafts, page, ct), ct);
    }

    private static async Task<PagedResult<DraftModel>> ReadPageAsync(IQueryable<DraftRow> drafts, int page, CancellationToken ct)
    {
        var totalCount = await drafts.CountAsync(ct);
        var skip = (int)Math.Min((long)(page - 1) * PageSize, int.MaxValue);
        // 末尾の ID で順序を一意にし、ページ間の重複と欠落を防ぐ。
        var rows = await drafts
            .OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.CaseId).ThenByDescending(x => x.ReportId)
            .Skip(skip).Take(PageSize)
            .ToListAsync(ct);

        return new PagedResult<DraftModel>(
            rows.Select(x => new DraftModel(
                x.Kind, x.CaseId, x.ReportId, x.CustomerName,
                x.CreatedBy, x.CreatedByName, Jst.FromUtc(x.UpdatedAt))).ToList(),
            page, PageSize, totalCount);
    }

    // TODO DRAFT-02: 管理者のみ。Draft、UpdatedAt から180日経過、有効な子ゼロを単一トランザクションで再確認し論理削除＋監査。
    public Task DeleteCaseDraftAsync(Guid caseId, CancellationToken ct) =>
        throw new FeatureNotImplementedException("DRAFT-02");

    // TODO DRAFT-03: 管理者のみ。Draft、180日経過を再確認し論理削除＋監査。
    public Task DeleteReportDraftAsync(Guid reportId, CancellationToken ct) =>
        throw new FeatureNotImplementedException("DRAFT-03");

    private sealed class DraftRow
    {
        public required string Kind { get; init; }
        public required Guid CaseId { get; init; }
        public required Guid? ReportId { get; init; }
        public required string? CustomerName { get; init; }
        public required Guid CreatedBy { get; init; }
        public required string CreatedByName { get; init; }
        public required DateTime UpdatedAt { get; init; }
    }
}
