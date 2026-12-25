using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Application.Validators;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Services;

public class DraftService(IAppDbContext db, ICurrentUser currentUser, TimeProvider clock) : IDraftService
{
    public const int PageSize = 20;
    /// <summary>手動削除できるのは、最終更新からこの日数が経過した下書き。</summary>
    public const int DeletableAfterDays = 180;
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

    // DRAFT-02: 管理者のみ(403)。存在・論理削除(404) → 状態・経過日数・有効な子(409)。
    // 親を排他ロックしてから子を数える。子の追加（REPORT-01）も親を読み取りロックするため、数えた後に子は増えない。
    public async Task DeleteCaseDraftAsync(Guid caseId, CancellationToken ct)
    {
        if (!currentUser.IsAdmin) throw new ForbiddenException();

        await using var transaction = await db.BeginTransactionAsync(ct);
        var workCase = await db.LockWorkCaseAsync(caseId, ct);

        if (workCase is null || workCase.IsDeleted) throw new NotFoundException();
        if (workCase.Status != RecordStatus.Draft)
            throw new InvalidStateException("下書き状態の案件だけを削除できます。");

        var now = UtcClock.Now(clock);
        EnsureOldEnough(workCase.UpdatedAt, now);
        if (await db.Reports.AsNoTracking().AnyAsync(x => x.CaseId == caseId && !x.IsDeleted, ct))
            throw new InvalidStateException("報告書が残っている案件は削除できません。先に報告書の下書きを削除してください。");

        var userId = currentUser.UserId;
        workCase.IsDeleted = true;
        workCase.DeletedAt = now;
        workCase.DeletedBy = userId;
        db.AuditLogs.Add(DeleteAudit(AuditCodes.TargetWorkCase, caseId, userId, now));

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    // DRAFT-03: 管理者のみ(403)。存在・論理削除(404) → 状態・経過日数(409)。
    // ロックは 親案件 → 子報告書 の順。判定はすべてロックを取得した後の値で行う。
    public async Task DeleteReportDraftAsync(Guid reportId, CancellationToken ct)
    {
        // コントローラーの AdminOnly ポリシーに加えて、ここでも確認する。
        if (!currentUser.IsAdmin) throw new ForbiddenException();

        var caseId = await db.Reports.AsNoTracking()
            .Where(x => x.ReportId == reportId).Select(x => (Guid?)x.CaseId).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException();

        await using var transaction = await db.BeginTransactionAsync(ct);
        var workCase = await db.LockWorkCaseAsync(caseId, ct);
        var report = await db.LockReportAsync(reportId, ct);

        if (workCase is null || workCase.IsDeleted || report is null || report.IsDeleted)
            throw new NotFoundException();
        if (report.Status != RecordStatus.Draft)
            throw new InvalidStateException("下書き状態の報告書だけを削除できます。");

        var now = UtcClock.Now(clock);
        EnsureOldEnough(report.UpdatedAt, now);

        // 削除の日時と実行者は専用列に記録し、最終更新の日時と利用者は残す。
        var userId = currentUser.UserId;
        report.IsDeleted = true;
        report.DeletedAt = now;
        report.DeletedBy = userId;
        db.AuditLogs.Add(DeleteAudit(AuditCodes.TargetReport, reportId, userId, now));

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static void EnsureOldEnough(DateTime updatedAt, DateTime now)
    {
        if (updatedAt > now.AddDays(-DeletableAfterDays))
            throw new InvalidStateException($"最終更新から{DeletableAfterDays}日が経過していない下書きは削除できません。");
    }

    /// <summary>本文は記録せず、変更した項目名だけを残す。</summary>
    private static AuditLog DeleteAudit(string targetType, Guid targetId, Guid actor, DateTime occurredAt) => new()
    {
        TargetType = targetType,
        TargetId = targetId,
        ActorUserId = actor,
        Action = AuditCodes.ActionDelete,
        OccurredAt = occurredAt,
        DetailsJson = JsonSerializer.Serialize(new { changedFields = new[] { "isDeleted", "deletedAt", "deletedBy" } })
    };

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
