using System.Data;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Services;

/// <summary>
/// PDF-01。Registered は認証済みの全員、Draft は作成者と管理者だけに透かし付きで出力する。Voided は出力しない。
/// 存在・論理削除 (404) → Draft の権限 (403) → 状態 (409) の順に判定する。ファイルは保存しない。
/// 成功は監査ログ、失敗はアプリケーションログに記録する。
/// </summary>
public class PdfService(
    IAppDbContext db, ICurrentUser currentUser, TimeProvider clock, IReportPdfRenderer renderer,
    ILogger<PdfService> logger) : IPdfService
{
    private const int FileNamePartLength = 50;

    public async Task<PdfFile> GenerateAsync(Guid reportId, CancellationToken ct)
    {
        try
        {
            return await GenerateCoreAsync(reportId, ct);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            // 想定外の例外の詳細は、共通の例外処理が同じ TraceId で記録する。ここでは客先情報を残さない。
            logger.LogWarning("PdfExport failed. ReportId={ReportId} UserId={UserId} Reason={Reason} TraceId={TraceId}",
                reportId, currentUser.UserId, ex.GetType().Name, Activity.Current?.Id);
            throw;
        }
    }

    private async Task<PdfFile> GenerateCoreAsync(Guid reportId, CancellationToken ct)
    {
        var (model, now) = await LoadAsync(reportId, ct);

        // 描画は時間がかかるため、読み取りのトランザクション（ロック）を閉じてから行う。
        var content = renderer.Render(model);

        // 出力できたことを記録してから返す。記録に失敗した場合は PDF も返さない。
        db.AuditLogs.Add(new AuditLog
        {
            TargetType = AuditCodes.TargetReport,
            TargetId = reportId,
            ActorUserId = currentUser.UserId,
            Action = AuditCodes.ActionPdfExport,
            OccurredAt = now,
            // 下書きには確定した版がないため NULL にする。
            ReportVersion = model.IsDraft ? null : model.ReportVersion,
            DetailsJson = JsonSerializer.Serialize(new { result = "Success" })
        });
        await db.SaveChangesAsync(ct);

        return new PdfFile(FileName(reportId, model), content);
    }

    /// <summary>
    /// 本文・作業区分・版が同じ時点の内容になるように、親 → 子の順で読み、コミットまで行を保護する。
    /// </summary>
    private async Task<(ReportPdfModel Model, DateTime Now)> LoadAsync(Guid reportId, CancellationToken ct)
    {
        var caseId = await db.Reports.AsNoTracking()
            .Where(x => x.ReportId == reportId).Select(x => (Guid?)x.CaseId).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException();

        await using var transaction = await db.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var workCase = await db.WorkCases.AsNoTracking()
            .SingleOrDefaultAsync(x => x.CaseId == caseId && !x.IsDeleted, ct)
            ?? throw new NotFoundException();
        var report = await db.Reports.AsNoTracking()
            .SingleOrDefaultAsync(x => x.ReportId == reportId && !x.IsDeleted, ct)
            ?? throw new NotFoundException();

        // 客先情報も印字するため、親が下書きなら親の閲覧権限（CASE-02）も満たす必要がある。
        if (!currentUser.IsAdmin &&
            ((report.Status == RecordStatus.Draft && report.CreatedBy != currentUser.UserId) ||
             (workCase.Status == RecordStatus.Draft && workCase.CreatedBy != currentUser.UserId)))
            throw new ForbiddenException();
        if (report.Status is not (RecordStatus.Draft or RecordStatus.Registered))
            throw new InvalidStateException("無効化された報告書は PDF 出力できません。");

        // 選択欄として並べるため、有効な区分をすべて読む。無効化された区分は、この報告書に付いている場合だけ含める。
        var selected = await db.ReportWorkTypes.AsNoTracking()
            .Where(x => x.ReportId == reportId)
            .ToDictionaryAsync(x => x.WorkTypeCode, x => x.OtherText, StringComparer.OrdinalIgnoreCase, ct);
        var workTypes = (await db.WorkTypes.AsNoTracking()
                .OrderBy(x => x.SortOrder).ThenBy(x => x.WorkTypeCode).ToListAsync(ct))
            .Where(x => x.IsActive || selected.ContainsKey(x.WorkTypeCode))
            .Select(x => new PdfWorkType(
                x.WorkTypeName, selected.ContainsKey(x.WorkTypeCode), selected.GetValueOrDefault(x.WorkTypeCode)))
            .ToList();
        var prefecture = await db.Prefectures.AsNoTracking()
            .Where(x => x.PrefectureCode == workCase.PrefectureCode)
            .Select(x => x.PrefectureName).SingleOrDefaultAsync(ct);
        var worker = await db.Users.AsNoTracking()
            .Where(x => x.UserId == report.CreatedBy)
            .Select(x => x.DisplayName).SingleAsync(ct);
        await transaction.CommitAsync(ct);

        // 印字する出力日時と監査ログの日時は同じ値にする。
        var now = UtcClock.Now(clock);
        var model = new ReportPdfModel(
            report.Status == RecordStatus.Draft, report.ReportNo, report.ReportVersion, Jst.FromUtc(now),
            DateOnly.FromDateTime(Jst.FromUtc(report.CreatedAt).DateTime),
            workCase.CaseNo, worker,
            new PdfCustomer(
                workCase.CustomerName, workCase.CustomerDepartment, workCase.CustomerPosition,
                workCase.CustomerContactName, workCase.PostalCode, prefecture, workCase.CityAddress,
                workCase.PhoneNumber, workCase.FaxNumber, workCase.EmailAddress),
            report.WorkStartDate, report.WorkEndDate, report.MachineName, report.SerialNumber,
            report.ManufactureYearMonth, report.ControlBoxType, report.ControlBoxModel, workTypes,
            report.WorkConditions, report.RequestDetails, report.WorkDetails, report.Symptom,
            report.Cause, report.ActionTaken, report.FollowUp);
        return (model, now);
    }

    /// <summary>
    /// 定義書 v8 の名前。本登録は R番号_機種名_客先名.pdf、番号のない下書きは DRAFT_内部ID短縮値.pdf。
    /// </summary>
    private static string FileName(Guid reportId, ReportPdfModel model)
    {
        if (model.IsDraft) return $"DRAFT_{reportId.ToString("N")[..8]}.pdf";

        var parts = new[] { model.ReportNo!, Sanitize(model.MachineName), Sanitize(model.Customer.Name) };
        return string.Join('_', parts.Where(x => x.Length > 0)) + ".pdf";
    }

    // 実行環境の OS にかかわらず、Windows で使えない文字を取り除く。
    private static string Sanitize(string? value)
    {
        var result = new StringBuilder();
        var length = 0;
        // サロゲートペアを途中で切らないように、文字 (Rune) 単位で数える。
        foreach (var rune in (value ?? string.Empty).EnumerateRunes())
        {
            if (Rune.IsControl(rune) || (rune.IsAscii && "\\/:*?\"<>|".Contains((char)rune.Value))) continue;
            result.Append(rune.ToString());
            if (++length == FileNamePartLength) break;
        }
        return result.ToString().Trim(' ', '.');
    }
}
