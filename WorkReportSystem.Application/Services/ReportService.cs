using System.Data;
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
/// REPORT-01〜06 を実装する。
/// 更新の実装時は 存在(404)→権限(403)→状態(409)→rowversion(409) の順に判定し、
/// SetExpectedRowVersion の後の SaveChanges で 0 件なら再取得して 404 と 409 を区別する。
/// </summary>
public class ReportService(
    IAppDbContext db, ICurrentUser currentUser, TimeProvider clock, OtherWorkTypeRule otherRule) : IReportService
{
    // REPORT-01: Registered の親には誰でも追加できる。Draft の親は作成者＋管理者のみ（暫定）。
    public async Task<ReportDetailModel> CreateDraftAsync(Guid caseId, ReportInput input, CancellationToken ct)
    {
        input = ReportDraftValidator.NormalizeAndValidate(input);

        var userId = currentUser.UserId;
        // 親の確認から子の保存までの間に、親が削除（DRAFT-02）されないようにする。
        // RepeatableRead により、読んだ親はコミットまで他の接続から更新できない。子の追加どうしは妨げない。
        await using var transaction = await db.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var parent = await db.WorkCases.AsNoTracking()
            .Where(x => x.CaseId == caseId && !x.IsDeleted)
            .Select(x => new { x.Status, x.CreatedBy })
            .SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException();
        if (parent.Status != RecordStatus.Registered && parent.CreatedBy != userId && !currentUser.IsAdmin)
            throw new ForbiddenException();

        input = input with { WorkTypes = await ResolveWorkTypesAsync(input.WorkTypes, ct) };
        otherRule.Ensure(input.WorkTypes);

        var now = UtcClock.Now();
        var report = new Report
        {
            ReportId = Guid.NewGuid(),
            CaseId = caseId,
            ReportNo = null,
            Status = RecordStatus.Draft,
            ReportVersion = 1,
            WorkStartDate = input.WorkStartDate,
            WorkEndDate = input.WorkEndDate,
            MachineName = input.MachineName,
            SerialNumber = input.SerialNumber,
            ManufactureYearMonth = input.ManufactureYearMonth,
            ControlBoxType = input.ControlBoxType,
            ControlBoxModel = input.ControlBoxModel,
            WorkConditions = input.WorkConditions,
            RequestDetails = input.RequestDetails,
            WorkDetails = input.WorkDetails,
            Symptom = input.Symptom,
            Cause = input.Cause,
            ActionTaken = input.ActionTaken,
            FollowUp = input.FollowUp,
            PrivateMemo = input.PrivateMemo,
            IsDeleted = false,
            CreatedBy = userId,
            CreatedAt = now,
            UpdatedBy = userId,
            UpdatedAt = now
        };

        db.Reports.Add(report);
        db.ReportWorkTypes.AddRange((input.WorkTypes ?? []).Select(x => new ReportWorkType
        {
            ReportId = report.ReportId,
            WorkTypeCode = x.WorkTypeCode!,
            OtherText = x.OtherText
        }));
        db.AuditLogs.Add(new AuditLog
        {
            TargetType = AuditCodes.TargetReport,
            TargetId = report.ReportId,
            ActorUserId = userId,
            Action = AuditCodes.ActionCreate,
            OccurredAt = now,
            DetailsJson = AuditDetails.ChangedFields(input)
        });

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return ToDetail(report, input);
    }

    // REPORT-02: 存在・論理削除(404) → 権限(403) の順に判定する。参照系のため監査ログは記録しない。
    public async Task<ReportDetailModel> GetAsync(Guid reportId, CancellationToken ct)
    {
        // 子・親のどちらかが論理削除済みなら、全利用者に対して存在しない扱いにする。
        var report = await FindActiveReportAsync(db.Reports.AsNoTracking(), reportId, ct)
            ?? throw new NotFoundException();

        // Draft は子報告書の作成者と管理者だけ。Registered は全員。Voided を全員に許可するのは暫定方針。
        if (report.Status == RecordStatus.Draft &&
            report.CreatedBy != currentUser.UserId && !currentUser.IsAdmin)
            throw new ForbiddenException();

        // 無効化されたマスタの区分も、登録済みの値はそのまま返す。並び順はマスタの SortOrder。
        var workTypes = await (
            from x in db.ReportWorkTypes.AsNoTracking()
            join m in db.WorkTypes on x.WorkTypeCode equals m.WorkTypeCode
            where x.ReportId == reportId
            orderby m.SortOrder, x.WorkTypeCode
            select new WorkTypeInput(x.WorkTypeCode, x.OtherText))
            .ToListAsync(ct);

        return ToDetail(report, new ReportInput(
            report.WorkStartDate, report.WorkEndDate, report.MachineName, report.SerialNumber,
            report.ManufactureYearMonth, report.ControlBoxType, report.ControlBoxModel, report.WorkConditions,
            report.RequestDetails, report.WorkDetails, report.Symptom, report.Cause, report.ActionTaken,
            report.FollowUp, report.PrivateMemo, workTypes));
    }

    // REPORT-03: 存在(404) → 権限(403) → 状態(409) → rowversion(409)。下書き保存は監査対象外。
    public async Task<ReportUpdateResult> UpdateDraftAsync(Guid reportId, ReportPatch patch, string? expectedRowVersion, CancellationToken ct)
    {
        var values = ReportDraftValidator.NormalizeAndValidate(patch.Values);
        var expected = RowVersionValidator.Parse(expectedRowVersion);

        var report = await FindActiveReportAsync(db.Reports, reportId, ct);
        EnsureDraftEditable(report);
        if (!report.RowVersion.AsSpan().SequenceEqual(expected))
            throw new ConcurrencyConflictException();

        var replaceWorkTypes = patch.Specified.Contains(nameof(ReportInput.WorkTypes));
        IReadOnlyList<WorkTypeInput> workTypes = [];
        if (replaceWorkTypes)
        {
            // この報告書に登録済みの区分は、マスタで無効化されていても維持できる（暫定）。
            var attached = await db.ReportWorkTypes.AsNoTracking()
                .Where(x => x.ReportId == reportId).Select(x => x.WorkTypeCode).ToListAsync(ct);
            workTypes = await ResolveWorkTypesAsync(values.WorkTypes, ct, attached) ?? [];
            otherRule.Ensure(workTypes);
        }

        // ロックは「親案件 → 子報告書」の順に取得する（デッドロック回避の共通ルール）。
        // 親の論理削除は子の rowversion を変えないため、先に親を読んで確認する。
        // RepeatableRead により、確認した親はコミットまで他の接続から論理削除できない。
        await using var transaction = await db.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        if (!await db.WorkCases.AsNoTracking().AnyAsync(x => x.CaseId == report.CaseId && !x.IsDeleted, ct))
            throw new NotFoundException();

        db.SetExpectedRowVersion(report, expected);
        Apply(report, values, patch.Specified);
        // 省略された項目は現在値なので、開始日と終了日の前後は適用後の値で確認する。
        if (report.WorkStartDate > report.WorkEndDate)
            throw new ValidationFailedException(new Dictionary<string, string[]>
            {
                ["workEndDate"] = ["作業終了日は開始日以降にしてください。"]
            });
        report.UpdatedBy = currentUser.UserId;
        report.UpdatedAt = UtcClock.Now();

        try
        {
            // 先に報告書の行を更新してロックし、同じ rowVersion の後続要求をここで競合にする。
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // 更新 0 件の理由を区別する (404 / 403 / 状態エラー / 競合)。
            await transaction.RollbackAsync(ct);
            EnsureDraftEditable(await FindActiveReportAsync(db.Reports.AsNoTracking(), reportId, ct));
            throw new ConcurrencyConflictException();
        }


        if (replaceWorkTypes)
        {
            await ReplaceWorkTypesAsync(reportId, workTypes, ct);
            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);

        return new ReportUpdateResult(
            report.ReportId, report.Status, Jst.FromUtc(report.UpdatedAt),
            Convert.ToBase64String(report.RowVersion));
    }

    // REPORT-04: 存在(404) → 権限(403) → 状態(409) → rowversion(409) → 必須項目(422)。
    // ロックは親案件 → 子報告書 → 採番の順。判定はすべてロックを取得した後の値で行う。
    public async Task<RegisterResult> RegisterAsync(Guid reportId, string? expectedRowVersion, string? expectedCaseRowVersion, CancellationToken ct)
    {
        var expected = RowVersionValidator.Parse(expectedRowVersion);
        var expectedCase = expectedCaseRowVersion is null
            ? null
            : RowVersionValidator.Parse(expectedCaseRowVersion, "expectedCaseRowVersion");

        // 親を先にロックするため、CaseId（変更されない）だけをロックなしで調べる。
        var caseId = await db.Reports.AsNoTracking()
            .Where(x => x.ReportId == reportId).Select(x => (Guid?)x.CaseId).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException();

        await using var transaction = await db.BeginTransactionAsync(ct);
        var workCase = await db.LockWorkCaseAsync(caseId, ct);
        var report = await db.LockReportAsync(reportId, ct);

        if (workCase is null || workCase.IsDeleted || report is null || report.IsDeleted)
            throw new NotFoundException();
        if (report.CreatedBy != currentUser.UserId && !currentUser.IsAdmin)
            throw new ForbiddenException();
        if (report.Status != RecordStatus.Draft)
            throw new InvalidStateException("下書き状態の報告書だけを本登録できます。");
        if (!report.RowVersion.AsSpan().SequenceEqual(expected))
            throw new ConcurrencyConflictException();

        // 親が Draft の場合は親も本登録するため、親の rowVersion も照合する。
        var registerCase = workCase.Status == RecordStatus.Draft;
        if (registerCase)
        {
            var caseVersion = expectedCase ?? RowVersionValidator.Parse(null, "expectedCaseRowVersion");
            if (!workCase.RowVersion.AsSpan().SequenceEqual(caseVersion))
                throw new ConcurrencyConflictException();
        }

        // 登録済みの作業区分は、マスタで無効化されていてもそのまま登録する（REPORT-03 と同じ暫定方針）。
        var workTypes = await db.ReportWorkTypes.AsNoTracking()
            .Where(x => x.ReportId == reportId).ToListAsync(ct);
        if (registerCase) RegistrationValidator.Validate(workCase, report, workTypes, otherRule);
        else RegistrationValidator.ValidateReport(report, workTypes, otherRule);

        var userId = currentUser.UserId;
        var now = UtcClock.Now(clock);
        var year = Jst.FromUtc(now).Year;

        if (registerCase)
        {
            workCase.CaseNo = await NextNumberAsync("CASE", year, ct);
            workCase.Status = RecordStatus.Registered;
            workCase.UpdatedBy = userId;
            workCase.UpdatedAt = now;
            db.AuditLogs.Add(RegisterAudit(AuditCodes.TargetWorkCase, workCase.CaseId, userId, now, null,
                ["caseNo", "status"]));
        }

        report.ReportNo = await NextNumberAsync("R", year, ct);
        report.Status = RecordStatus.Registered;
        report.RegisteredAt = now;
        report.UpdatedBy = userId;
        report.UpdatedAt = now;
        db.AuditLogs.Add(RegisterAudit(AuditCodes.TargetReport, report.ReportId, userId, now, report.ReportVersion,
            ["reportNo", "status", "registeredAt"]));

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new RegisterResult(
            report.ReportId, workCase.CaseId, workCase.CaseNo!, report.ReportNo, report.Status,
            Jst.FromUtc(now), Jst.FromUtc(report.UpdatedAt),
            Convert.ToBase64String(workCase.RowVersion), Convert.ToBase64String(report.RowVersion));
    }

    /// <summary>「種別-西暦4桁」ごとに採番する。上限超過は例外とし、トランザクションごと取り消す。</summary>
    private async Task<string> NextNumberAsync(string kind, int year, CancellationToken ct)
    {
        const int Max = 99999;
        var key = $"{kind}-{year:D4}";
        var number = await db.NextSequenceNumberAsync(key, ct);
        if (number > Max) throw new SequenceExhaustedException(key);
        return $"{key}-{number:D5}";
    }

    /// <summary>顧客情報や本文は記録せず、変更した項目名だけを残す。</summary>
    private static AuditLog RegisterAudit(
        string targetType, Guid targetId, Guid actor, DateTime occurredAt, int? reportVersion, string[] changedFields) => new()
    {
        TargetType = targetType,
        TargetId = targetId,
        ActorUserId = actor,
        Action = AuditCodes.ActionRegister,
        OccurredAt = occurredAt,
        ReportVersion = reportVersion,
        DetailsJson = JsonSerializer.Serialize(new { changedFields })
    };

    // REPORT-05: 存在(404) → 権限(403) → 状態(409) → rowversion(409) → 業務検証(422)。
    // ロックは REPORT-04 と同じ 親案件 → 子報告書の順。判定はすべてロックを取得した後の値で行う。
    public async Task<CorrectReportResult> CorrectAsync(Guid reportId, ReportPatch patch, string? expectedRowVersion, CancellationToken ct)
    {
        var values = ReportDraftValidator.NormalizeAndValidate(patch.Values);
        var expected = RowVersionValidator.Parse(expectedRowVersion);

        var caseId = await db.Reports.AsNoTracking()
            .Where(x => x.ReportId == reportId).Select(x => (Guid?)x.CaseId).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException();

        // 例外で抜けた場合はコミットせずに破棄されるため、すべて取り消される。
        await using var transaction = await db.BeginTransactionAsync(ct);
        var workCase = await db.LockWorkCaseAsync(caseId, ct);
        var report = await db.LockReportAsync(reportId, ct);

        if (workCase is null || workCase.IsDeleted || report is null || report.IsDeleted)
            throw new NotFoundException();
        if (report.CreatedBy != currentUser.UserId && !currentUser.IsAdmin)
            throw new ForbiddenException();
        if (report.Status != RecordStatus.Registered)
            throw new InvalidStateException("本登録済みの報告書だけを訂正できます。");
        if (!report.RowVersion.AsSpan().SequenceEqual(expected))
            throw new ConcurrencyConflictException();

        var currentWorkTypes = await db.ReportWorkTypes.AsNoTracking()
            .Where(x => x.ReportId == reportId).ToListAsync(ct);
        var replaceWorkTypes = patch.Specified.Contains(nameof(ReportInput.WorkTypes));
        var workTypes = currentWorkTypes;
        if (replaceWorkTypes)
        {
            // この報告書に登録済みの区分は、マスタで無効化されていても維持できる（REPORT-03・04 と同じ暫定方針）。
            var attached = currentWorkTypes.Select(x => x.WorkTypeCode).ToList();
            workTypes = (await ResolveWorkTypesAsync(values.WorkTypes, ct, attached) ?? [])
                .Select(x => new ReportWorkType { ReportId = reportId, WorkTypeCode = x.WorkTypeCode!, OtherText = x.OtherText })
                .ToList();
        }

        var before = ContentOf(report);
        Apply(report, values, patch.Specified);
        // 訂正後の内容全体が、本登録の必須条件を満たすことを確認する。
        RegistrationValidator.ValidateReport(report, workTypes, otherRule);

        var changed = ChangedFields(before, ContentOf(report));
        if (replaceWorkTypes && !SameWorkTypes(currentWorkTypes, workTypes))
            changed.Add("workTypes");

        // 値が何も変わらない場合は、版も監査ログも増やさず現在の状態を返す（暫定）。
        if (changed.Count > 0)
        {
            var now = UtcClock.Now(clock);
            report.ReportVersion++;
            report.UpdatedBy = currentUser.UserId;
            report.UpdatedAt = now;
            if (changed.Contains("workTypes"))
                await ReplaceWorkTypesAsync(reportId,
                    workTypes.Select(x => new WorkTypeInput(x.WorkTypeCode, x.OtherText)).ToList(), ct);
            db.AuditLogs.Add(new AuditLog
            {
                TargetType = AuditCodes.TargetReport,
                TargetId = reportId,
                ActorUserId = currentUser.UserId,
                Action = AuditCodes.ActionUpdate,
                OccurredAt = now,
                ReportVersion = report.ReportVersion,
                DetailsJson = JsonSerializer.Serialize(new { changedFields = changed })
            });

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return new CorrectReportResult(
            report.ReportId, report.ReportNo!, report.Status, report.ReportVersion,
            Jst.FromUtc(report.UpdatedAt), Convert.ToBase64String(report.RowVersion));
    }

    private static ReportInput ContentOf(Report x) => new(
        x.WorkStartDate, x.WorkEndDate, x.MachineName, x.SerialNumber,
        x.ManufactureYearMonth, x.ControlBoxType, x.ControlBoxModel, x.WorkConditions,
        x.RequestDetails, x.WorkDetails, x.Symptom, x.Cause, x.ActionTaken,
        x.FollowUp, x.PrivateMemo, null);

    /// <summary>値が変わった項目の名前（camelCase）。値そのものは監査ログに残さない。</summary>
    private static List<string> ChangedFields(ReportInput before, ReportInput after) => typeof(ReportInput).GetProperties()
        .Where(p => !Equals(p.GetValue(before), p.GetValue(after)))
        .Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name))
        .ToList();

    private static bool SameWorkTypes(IEnumerable<ReportWorkType> a, IEnumerable<ReportWorkType> b) =>
        a.Select(x => (x.WorkTypeCode.ToUpperInvariant(), x.OtherText)).ToHashSet()
            .SetEquals(b.Select(x => (x.WorkTypeCode.ToUpperInvariant(), x.OtherText)));

    // REPORT-06: 管理者のみ(403)。入力(422) → 存在(404) → 状態(409) → rowversion(409)。
    // ロックは 親案件 → 子報告書 の順。ReportNo と内容は変えないため、ReportVersion も増やさない。
    public async Task<VoidReportResult> VoidAsync(Guid reportId, string? expectedRowVersion, string? reason, CancellationToken ct)
    {
        // コントローラーの AdminOnly ポリシーに加えて、ここでも確認する。
        if (!currentUser.IsAdmin) throw new ForbiddenException();
        var expected = RowVersionValidator.Parse(expectedRowVersion);
        var voidReason = VoidReasonValidator.Validate(reason);

        var caseId = await db.Reports.AsNoTracking()
            .Where(x => x.ReportId == reportId).Select(x => (Guid?)x.CaseId).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException();

        await using var transaction = await db.BeginTransactionAsync(ct);
        var workCase = await db.LockWorkCaseAsync(caseId, ct);
        var report = await db.LockReportAsync(reportId, ct);

        if (workCase is null || workCase.IsDeleted || report is null || report.IsDeleted)
            throw new NotFoundException();
        if (report.Status != RecordStatus.Registered)
            throw new InvalidStateException("本登録済みの報告書だけを無効化できます。");
        if (!report.RowVersion.AsSpan().SequenceEqual(expected))
            throw new ConcurrencyConflictException();

        // 無効化の日時と実行者の専用列はないため、UpdatedAt / UpdatedBy と監査ログに記録する。
        var userId = currentUser.UserId;
        var now = UtcClock.Now(clock);
        report.Status = RecordStatus.Voided;
        report.VoidReason = voidReason;
        report.UpdatedBy = userId;
        report.UpdatedAt = now;
        db.AuditLogs.Add(new AuditLog
        {
            TargetType = AuditCodes.TargetReport,
            TargetId = reportId,
            ActorUserId = userId,
            Action = AuditCodes.ActionVoid,
            OccurredAt = now,
            ReportVersion = report.ReportVersion,
            // 理由の本文は監査ログに複製しない（Reports.VoidReason に保存する）。
            DetailsJson = JsonSerializer.Serialize(new { changedFields = new[] { "status", "voidReason" } })
        });

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new VoidReportResult(
            report.ReportId, report.ReportNo!, report.Status,
            Jst.FromUtc(report.UpdatedAt), Convert.ToBase64String(report.RowVersion));
    }

    private static ReportDetailModel ToDetail(Report x, ReportInput content) => new(
        x.ReportId, x.CaseId, x.ReportNo, x.Status, x.ReportVersion, content,
        x.CreatedBy, Jst.FromUtc(x.CreatedAt),
        x.UpdatedBy, Jst.FromUtc(x.UpdatedAt),
        x.RegisteredAt is { } registeredAt ? Jst.FromUtc(registeredAt) : null,
        Convert.ToBase64String(x.RowVersion));

    /// <summary>
    /// 子・親のどちらも論理削除されていない報告書を返す。
    /// 1 つの SQL で結合すると子→親の順にロックされ、親→子の順で更新する処理とデッドロックするため、別々に読む。
    /// </summary>
    private async Task<Report?> FindActiveReportAsync(IQueryable<Report> reports, Guid reportId, CancellationToken ct)
    {
        var report = await reports.SingleOrDefaultAsync(x => x.ReportId == reportId && !x.IsDeleted, ct);
        if (report is null) return null;
        return await db.WorkCases.AnyAsync(x => x.CaseId == report.CaseId && !x.IsDeleted, ct) ? report : null;
    }

    private void EnsureDraftEditable([NotNull] Report? report)
    {
        if (report is null) throw new NotFoundException();
        if (report.CreatedBy != currentUser.UserId && !currentUser.IsAdmin) throw new ForbiddenException();
        if (report.Status != RecordStatus.Draft)
            throw new InvalidStateException("下書き状態の報告書だけを更新できます。");
    }

    private static void Apply(Report target, ReportInput values, IReadOnlySet<string> specified)
    {
        if (specified.Contains(nameof(ReportInput.WorkStartDate))) target.WorkStartDate = values.WorkStartDate;
        if (specified.Contains(nameof(ReportInput.WorkEndDate))) target.WorkEndDate = values.WorkEndDate;
        if (specified.Contains(nameof(ReportInput.MachineName))) target.MachineName = values.MachineName;
        if (specified.Contains(nameof(ReportInput.SerialNumber))) target.SerialNumber = values.SerialNumber;
        if (specified.Contains(nameof(ReportInput.ManufactureYearMonth))) target.ManufactureYearMonth = values.ManufactureYearMonth;
        if (specified.Contains(nameof(ReportInput.ControlBoxType))) target.ControlBoxType = values.ControlBoxType;
        if (specified.Contains(nameof(ReportInput.ControlBoxModel))) target.ControlBoxModel = values.ControlBoxModel;
        if (specified.Contains(nameof(ReportInput.WorkConditions))) target.WorkConditions = values.WorkConditions;
        if (specified.Contains(nameof(ReportInput.RequestDetails))) target.RequestDetails = values.RequestDetails;
        if (specified.Contains(nameof(ReportInput.WorkDetails))) target.WorkDetails = values.WorkDetails;
        if (specified.Contains(nameof(ReportInput.Symptom))) target.Symptom = values.Symptom;
        if (specified.Contains(nameof(ReportInput.Cause))) target.Cause = values.Cause;
        if (specified.Contains(nameof(ReportInput.ActionTaken))) target.ActionTaken = values.ActionTaken;
        if (specified.Contains(nameof(ReportInput.FollowUp))) target.FollowUp = values.FollowUp;
        if (specified.Contains(nameof(ReportInput.PrivateMemo))) target.PrivateMemo = values.PrivateMemo;
    }

    /// <summary>作業区分は指定された一覧に置き換える。残る区分は OtherText だけを更新する。</summary>
    private async Task ReplaceWorkTypesAsync(Guid reportId, IReadOnlyList<WorkTypeInput> workTypes, CancellationToken ct)
    {
        var current = await db.ReportWorkTypes.Where(x => x.ReportId == reportId).ToListAsync(ct);
        var remaining = current.ToDictionary(x => x.WorkTypeCode, StringComparer.OrdinalIgnoreCase);
        foreach (var input in workTypes)
        {
            if (remaining.Remove(input.WorkTypeCode!, out var existing))
                existing.OtherText = input.OtherText;
            else
                db.ReportWorkTypes.Add(new ReportWorkType
                {
                    ReportId = reportId, WorkTypeCode = input.WorkTypeCode!, OtherText = input.OtherText
                });
        }
        db.ReportWorkTypes.RemoveRange(remaining.Values);
    }

    /// <summary>有効な作業区分（と retained で指定した区分）だけを許可し、大文字・小文字をマスタの表記にそろえる。</summary>
    private async Task<IReadOnlyList<WorkTypeInput>?> ResolveWorkTypesAsync(
        IReadOnlyList<WorkTypeInput>? inputs, CancellationToken ct, IReadOnlyCollection<string>? retained = null)
    {
        if (inputs is null || inputs.Count == 0) return inputs;

        var master = await db.WorkTypes.AsNoTracking()
            .Where(x => x.IsActive || (retained != null && retained.Contains(x.WorkTypeCode)))
            .Select(x => x.WorkTypeCode).ToListAsync(ct);
        var codes = master.ToDictionary(x => x, StringComparer.OrdinalIgnoreCase);
        if (inputs.Any(x => !codes.ContainsKey(x.WorkTypeCode!)))
            throw new ValidationFailedException(new Dictionary<string, string[]>
            {
                ["workTypes"] = ["存在しないか、使用できない作業区分コードです。"]
            });

        return inputs.Select(x => x with { WorkTypeCode = codes[x.WorkTypeCode!] }).ToList();
    }
}
