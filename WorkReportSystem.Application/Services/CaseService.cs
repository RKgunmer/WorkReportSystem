using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Application.Validators;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Services;

/// <summary>
/// CASE-02〜04 以外は骨格実装で、入力形式の検証後に 501 を返す。
/// 更新の実装時は 存在(404)→権限(403)→状態(409)→rowversion(409) の順に判定する。
/// </summary>
public class CaseService(IAppDbContext db, ICurrentUser currentUser) : ICaseService
{
    // TODO CASE-01: Registered かつ IsDeleted = 0 を検索。検索条件・ページングは未確定。
    public Task<PagedResult<CaseSummaryModel>> SearchAsync(int page, CancellationToken ct) =>
        throw new FeatureNotImplementedException("CASE-01");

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

    // TODO CASE-05: 本登録の子のみ（Draft / Voided / 削除済みは除外）。
    public Task<IReadOnlyList<ReportSummaryModel>> GetReportsAsync(Guid caseId, CancellationToken ct) =>
        throw new FeatureNotImplementedException("CASE-05");

    // TODO CASE-06: 作成者＋管理者。Registered のみ。RegistrationValidator.ValidateCase と監査ログを同一トランザクションで。
    public Task<RowVersionResult> UpdateRegisteredAsync(Guid caseId, CaseInput input, string? expectedRowVersion, CancellationToken ct)
    {
        CaseDraftValidator.NormalizeAndValidate(input);
        RowVersionValidator.Parse(expectedRowVersion);
        throw new FeatureNotImplementedException("CASE-06");
    }

    private static CaseDetailModel ToDetail(WorkCase x) => new(
        x.CaseId, x.CaseNo, x.Status,
        new CaseInput(
            x.CustomerName, x.CustomerDepartment, x.CustomerPosition, x.CustomerContactName,
            x.PostalCode, x.PrefectureCode, x.CityAddress, x.PhoneNumber, x.FaxNumber, x.EmailAddress),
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
