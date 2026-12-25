using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Application.Validators;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Services;

/// <summary>
/// CASE-01〜06 を実装する。
/// 更新は 存在(404)→権限(403)→状態(409)→rowversion(409) の順に判定する。
/// </summary>
public class CaseService(IAppDbContext db, ICurrentUser currentUser) : ICaseService
{
    // CASE-01: 本登録済みの案件を検索する。参照系のため監査ログは記録しない。
    public async Task<PagedResult<CaseSummaryModel>> SearchAsync(CaseSearchQuery query, CancellationToken ct)
    {
        query = CaseSearchValidator.NormalizeAndValidate(query);
        await EnsurePrefectureExistsAsync(query.PrefectureCode, ct);
        await EnsureWorkTypeExistsAsync(query.WorkTypeCode, ct);

        var cases = db.WorkCases.AsNoTracking()
            .Where(x => !x.IsDeleted && x.Status == RecordStatus.Registered);
        var visible = VisibleReports(query.IncludeVoided);

        if (query.PrefectureCode is { } prefecture)
            cases = cases.Where(x => x.PrefectureCode == prefecture);

        if (query.Keyword is { } keyword)
            cases = cases.Where(c =>
                c.CaseNo!.Contains(keyword) || c.CustomerName!.Contains(keyword) ||
                visible.Any(r => r.CaseId == c.CaseId &&
                    (r.ReportNo!.Contains(keyword) || r.MachineName!.Contains(keyword) || r.SerialNumber!.Contains(keyword))));

        // 子報告書の条件は、同じ 1 件の子がすべて満たす案件に絞る。条件がなければ子が 0 件の案件も残る。
        if (query.Status is not null || query.From is not null || query.To is not null || query.WorkTypeCode is not null)
        {
            var matching = visible;
            if (query.Status is { } status) matching = matching.Where(r => r.Status == status);
            if (query.From is { } from && JstDayStartUtc(from) is { } fromUtc)
                matching = matching.Where(r => r.RegisteredAt >= fromUtc);
            // 終了日は「翌日 0 時 (JST) より前」の半開区間にする。
            if (query.To is { } to && to < DateOnly.MaxValue && JstDayStartUtc(to.AddDays(1)) is { } toUtc)
                matching = matching.Where(r => r.RegisteredAt < toUtc);
            if (query.WorkTypeCode is { } workType)
                matching = matching.Where(r =>
                    db.ReportWorkTypes.Any(w => w.ReportId == r.ReportId && w.WorkTypeCode == workType));

            cases = cases.Where(c => matching.Any(r => r.CaseId == c.CaseId));
        }

        // 検索は案件と子報告書を 1 つの SQL で読むため、親→子の順にロックする更新とデッドロックすることがある。
        return await db.ReadWithDeadlockRetryAsync(() => ReadPageAsync(cases, query, ct), ct);
    }

    private async Task<PagedResult<CaseSummaryModel>> ReadPageAsync(
        IQueryable<WorkCase> cases, CaseSearchQuery query, CancellationToken ct)
    {
        var totalCount = await cases.CountAsync(ct);

        // 末尾の CaseId で順序を一意にし、ページ間の重複と欠落を防ぐ。
        var ordered = query.Sort switch
        {
            "updatedAt_asc" => cases.OrderBy(x => x.UpdatedAt),
            "caseNo_desc" => cases.OrderByDescending(x => x.CaseNo),
            "caseNo_asc" => cases.OrderBy(x => x.CaseNo),
            "customerName_desc" => cases.OrderByDescending(x => x.CustomerName),
            "customerName_asc" => cases.OrderBy(x => x.CustomerName),
            _ => cases.OrderByDescending(x => x.UpdatedAt)
        };

        var rows = await Page(ordered.ThenByDescending(x => x.CaseId), query.Page, query.PageSize)
            .Select(c => new
            {
                c.CaseId, c.CaseNo, c.CustomerName, c.PrefectureCode, c.UpdatedAt,
                ReportCount = db.Reports.Count(r =>
                    r.CaseId == c.CaseId && !r.IsDeleted && r.Status == RecordStatus.Registered)
            })
            .ToListAsync(ct);

        return new PagedResult<CaseSummaryModel>(
            rows.Select(x => new CaseSummaryModel(
                x.CaseId, x.CaseNo, x.CustomerName, x.PrefectureCode, x.ReportCount, Jst.FromUtc(x.UpdatedAt))).ToList(),
            query.Page, query.PageSize, totalCount);
    }

    // CASE-02: 存在(404) → 権限(403) の順に判定する。論理削除済みは全利用者に 404。
    public async Task<CaseDetailModel> GetAsync(Guid caseId, CancellationToken ct)
    {
        var workCase = await db.WorkCases.AsNoTracking()
            .SingleOrDefaultAsync(x => x.CaseId == caseId && !x.IsDeleted, ct)
            ?? throw new NotFoundException();

        // Registered 以外は、作成者と管理者だけに許可する。
        if (workCase.Status != RecordStatus.Registered &&
            workCase.CreatedBy != currentUser.UserId && !currentUser.IsAdmin)
            throw new ForbiddenException();

        return ToDetail(workCase);
    }

    // CASE-03
    public async Task<CaseDetailModel> CreateDraftAsync(CaseInput input, CancellationToken ct)
    {
        input = CaseDraftValidator.NormalizeAndValidate(input);
        await EnsurePrefectureExistsAsync(input.PrefectureCode, ct);

        var userId = currentUser.UserId;
        var now = UtcClock.Now();
        var workCase = new WorkCase
        {
            CaseId = Guid.NewGuid(),
            CaseNo = null,
            CustomerName = input.CustomerName,
            CustomerDepartment = input.CustomerDepartment,
            CustomerPosition = input.CustomerPosition,
            CustomerContactName = input.CustomerContactName,
            PostalCode = input.PostalCode,
            PrefectureCode = input.PrefectureCode,
            CityAddress = input.CityAddress,
            PhoneNumber = input.PhoneNumber,
            FaxNumber = input.FaxNumber,
            EmailAddress = input.EmailAddress,
            Status = RecordStatus.Draft,
            IsDeleted = false,
            CreatedBy = userId,
            CreatedAt = now,
            UpdatedBy = userId,
            UpdatedAt = now
        };

        db.WorkCases.Add(workCase);
        db.AuditLogs.Add(new AuditLog
        {
            TargetType = AuditCodes.TargetWorkCase,
            TargetId = workCase.CaseId,
            ActorUserId = userId,
            Action = AuditCodes.ActionCreate,
            OccurredAt = now,
            DetailsJson = AuditDetails.ChangedFields(input)
        });

        // 1 回の SaveChanges は 1 トランザクションなので、案件と監査ログは一括で確定する。
        await db.SaveChangesAsync(ct);

        return ToDetail(workCase);
    }

    // CASE-04: 存在(404) → 権限(403) → 状態(409) → rowversion(409)。下書き保存は監査対象外。
    public async Task<CaseUpdateResult> UpdateDraftAsync(Guid caseId, CasePatch patch, string? expectedRowVersion, CancellationToken ct)
    {
        var values = CaseDraftValidator.NormalizeAndValidate(patch.Values);
        var expected = RowVersionValidator.Parse(expectedRowVersion);
        await EnsurePrefectureExistsAsync(values.PrefectureCode, ct);

        var workCase = await db.WorkCases.SingleOrDefaultAsync(x => x.CaseId == caseId && !x.IsDeleted, ct);
        EnsureDraftEditable(workCase);
        if (!workCase.RowVersion.AsSpan().SequenceEqual(expected))
            throw new ConcurrencyConflictException();

        // 読み込み後に他の利用者が更新した場合も、UPDATE の条件で検出する。
        db.SetExpectedRowVersion(workCase, expected);
        Apply(workCase, values, patch.Specified);
        workCase.UpdatedBy = currentUser.UserId;
        workCase.UpdatedAt = UtcClock.Now();

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // 更新 0 件の理由を区別する (404 / 403 / 状態エラー / 競合)。
            EnsureDraftEditable(await db.WorkCases.AsNoTracking()
                .SingleOrDefaultAsync(x => x.CaseId == caseId && !x.IsDeleted, ct));
            throw new ConcurrencyConflictException();
        }

        return new CaseUpdateResult(
            workCase.CaseId, workCase.Status, Jst.FromUtc(workCase.UpdatedAt),
            Convert.ToBase64String(workCase.RowVersion));
    }

    // CASE-05: 案件の存在(404) → 権限(403)。子の Draft と削除済みは返さない。Voided は指定時だけ返す。
    public async Task<PagedResult<ReportSummaryModel>> GetReportsAsync(Guid caseId, CaseReportsQuery query, CancellationToken ct)
    {
        query = CaseSearchValidator.NormalizeAndValidate(query);

        var parent = await db.WorkCases.AsNoTracking()
            .Where(x => x.CaseId == caseId && !x.IsDeleted)
            .Select(x => new { x.Status, x.CreatedBy })
            .SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException();
        // 親の閲覧ルールは CASE-02 と同じ。
        if (parent.Status != RecordStatus.Registered &&
            parent.CreatedBy != currentUser.UserId && !currentUser.IsAdmin)
            throw new ForbiddenException();

        var reports = VisibleReports(query.IncludeVoided).Where(x => x.CaseId == caseId);
        var totalCount = await reports.CountAsync(ct);

        var ordered = query.Sort switch
        {
            "registeredAt_asc" => reports.OrderBy(x => x.RegisteredAt),
            "reportNo_desc" => reports.OrderByDescending(x => x.ReportNo),
            "reportNo_asc" => reports.OrderBy(x => x.ReportNo),
            _ => reports.OrderByDescending(x => x.RegisteredAt)
        };

        var rows = await Page(ordered.ThenByDescending(x => x.ReportId), query.Page, query.PageSize)
            .Select(x => new
            {
                x.ReportId, x.ReportNo, x.Status, x.ReportVersion, x.WorkStartDate, x.WorkEndDate,
                x.MachineName, x.SerialNumber, x.RegisteredAt, x.UpdatedAt
            })
            .ToListAsync(ct);

        return new PagedResult<ReportSummaryModel>(
            rows.Select(x => new ReportSummaryModel(
                x.ReportId, x.ReportNo, x.Status, x.ReportVersion, x.WorkStartDate, x.WorkEndDate,
                x.MachineName, x.SerialNumber,
                x.RegisteredAt is { } registeredAt ? Jst.FromUtc(registeredAt) : null,
                Jst.FromUtc(x.UpdatedAt))).ToList(),
            query.Page, query.PageSize, totalCount);
    }

    // CASE-06: 存在(404) → 権限(403) → 状態(409) → rowversion(409) → 業務検証(422)。
    // 親案件を排他ロックし、判定はすべてロックを取得した後の値で行う。子報告書は変更しないためロックしない。
    public async Task<CorrectCaseResult> CorrectAsync(Guid caseId, CasePatch patch, string? expectedRowVersion, CancellationToken ct)
    {
        var values = CaseDraftValidator.NormalizeAndValidate(patch.Values);
        var expected = RowVersionValidator.Parse(expectedRowVersion);

        // 例外で抜けた場合はコミットせずに破棄されるため、すべて取り消される。
        await using var transaction = await db.BeginTransactionAsync(ct);
        var workCase = await db.LockWorkCaseAsync(caseId, ct);

        if (workCase is null || workCase.IsDeleted) throw new NotFoundException();
        if (workCase.CreatedBy != currentUser.UserId && !currentUser.IsAdmin) throw new ForbiddenException();
        if (workCase.Status != RecordStatus.Registered)
            throw new InvalidStateException("本登録済みの案件だけを訂正できます。");
        if (!workCase.RowVersion.AsSpan().SequenceEqual(expected))
            throw new ConcurrencyConflictException();

        var before = ContentOf(workCase);
        Apply(workCase, values, patch.Specified);
        // 訂正後の内容全体が、本登録の必須条件を満たすことを確認する。
        RegistrationValidator.ValidateCase(workCase);
        await EnsurePrefectureExistsAsync(workCase.PrefectureCode, ct);

        var changed = ChangedFields(before, ContentOf(workCase));
        // 値が何も変わらない場合は、監査ログを増やさず現在の状態を返す（REPORT-05 と同じ暫定方針）。
        if (changed.Count > 0)
        {
            var userId = currentUser.UserId;
            var now = UtcClock.Now();
            workCase.UpdatedBy = userId;
            workCase.UpdatedAt = now;
            db.AuditLogs.Add(new AuditLog
            {
                TargetType = AuditCodes.TargetWorkCase,
                TargetId = caseId,
                ActorUserId = userId,
                Action = AuditCodes.ActionUpdate,
                OccurredAt = now,
                // 客先情報は記録せず、変更した項目名だけを残す。
                DetailsJson = JsonSerializer.Serialize(new { changedFields = changed })
            });

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return new CorrectCaseResult(
            workCase.CaseId, workCase.CaseNo!, workCase.Status, Jst.FromUtc(workCase.UpdatedAt),
            Convert.ToBase64String(workCase.RowVersion));
    }

    private static CaseInput ContentOf(WorkCase x) => new(
        x.CustomerName, x.CustomerDepartment, x.CustomerPosition, x.CustomerContactName,
        x.PostalCode, x.PrefectureCode, x.CityAddress, x.PhoneNumber, x.FaxNumber, x.EmailAddress);

    /// <summary>値が変わった項目の名前（camelCase）。</summary>
    private static List<string> ChangedFields(CaseInput before, CaseInput after) => typeof(CaseInput).GetProperties()
        .Where(p => !Equals(p.GetValue(before), p.GetValue(after)))
        .Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name))
        .ToList();

    private static CaseDetailModel ToDetail(WorkCase x) => new(
        x.CaseId, x.CaseNo, x.Status,
        ContentOf(x),
        x.CreatedBy, Jst.FromUtc(x.CreatedAt),
        x.UpdatedBy, Jst.FromUtc(x.UpdatedAt),
        Convert.ToBase64String(x.RowVersion));

    private async Task EnsurePrefectureExistsAsync(string? prefectureCode, CancellationToken ct)
    {
        if (prefectureCode is null) return;
        if (await db.Prefectures.AnyAsync(x => x.PrefectureCode == prefectureCode, ct)) return;

        throw new ValidationFailedException(new Dictionary<string, string[]>
        {
            ["prefectureCode"] = ["存在しない都道府県コードです。"]
        });
    }

    // 一覧に出す子報告書。下書きは含めず、Voided は指定された場合だけ含める。
    private IQueryable<Report> VisibleReports(bool includeVoided)
    {
        var reports = db.Reports.AsNoTracking().Where(x => !x.IsDeleted);
        return includeVoided
            ? reports.Where(x => x.Status == RecordStatus.Registered || x.Status == RecordStatus.Voided)
            : reports.Where(x => x.Status == RecordStatus.Registered);
    }

    // 指定した JST の日の 0 時を UTC にする。表現できる範囲より前なら下限なし（null）。
    private static DateTime? JstDayStartUtc(DateOnly date)
    {
        var local = date.ToDateTime(TimeOnly.MinValue);
        return local.Ticks < TimeSpan.FromHours(9).Ticks ? null : local.AddHours(-9);
    }

    private static IQueryable<T> Page<T>(IQueryable<T> source, int page, int pageSize)
    {
        var skip = (long)(page - 1) * pageSize;
        return source.Skip((int)Math.Min(skip, int.MaxValue)).Take(pageSize);
    }

    private async Task EnsureWorkTypeExistsAsync(string? workTypeCode, CancellationToken ct)
    {
        if (workTypeCode is null) return;
        // 無効化された区分も、登録済みの報告書を検索できるように受け付ける。
        if (await db.WorkTypes.AnyAsync(x => x.WorkTypeCode == workTypeCode, ct)) return;

        throw new ValidationFailedException(new Dictionary<string, string[]>
        {
            ["workTypeCode"] = ["存在しない作業区分コードです。"]
        });
    }

    private void EnsureDraftEditable([NotNull] WorkCase? workCase)
    {
        if (workCase is null) throw new NotFoundException();
        if (workCase.CreatedBy != currentUser.UserId && !currentUser.IsAdmin) throw new ForbiddenException();
        if (workCase.Status != RecordStatus.Draft)
            throw new InvalidStateException("下書き状態の案件だけを更新できます。");
    }

    private static void Apply(WorkCase target, CaseInput values, IReadOnlySet<string> specified)
    {
        if (specified.Contains(nameof(CaseInput.CustomerName))) target.CustomerName = values.CustomerName;
        if (specified.Contains(nameof(CaseInput.CustomerDepartment))) target.CustomerDepartment = values.CustomerDepartment;
        if (specified.Contains(nameof(CaseInput.CustomerPosition))) target.CustomerPosition = values.CustomerPosition;
        if (specified.Contains(nameof(CaseInput.CustomerContactName))) target.CustomerContactName = values.CustomerContactName;
        if (specified.Contains(nameof(CaseInput.PostalCode))) target.PostalCode = values.PostalCode;
        if (specified.Contains(nameof(CaseInput.PrefectureCode))) target.PrefectureCode = values.PrefectureCode;
        if (specified.Contains(nameof(CaseInput.CityAddress))) target.CityAddress = values.CityAddress;
        if (specified.Contains(nameof(CaseInput.PhoneNumber))) target.PhoneNumber = values.PhoneNumber;
        if (specified.Contains(nameof(CaseInput.FaxNumber))) target.FaxNumber = values.FaxNumber;
        if (specified.Contains(nameof(CaseInput.EmailAddress))) target.EmailAddress = values.EmailAddress;
    }


}
