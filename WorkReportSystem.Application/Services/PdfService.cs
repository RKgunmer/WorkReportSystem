using System.Data;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Services;

/// <summary>
/// PDF-01。Registered の報告書だけを、認証済みの全員に出力する。
/// 存在・論理削除 (404) → 状態 (409) の順に判定する。ファイルは保存しない。
/// </summary>
public class PdfService(
    IAppDbContext db, ICurrentUser currentUser, TimeProvider clock, IReportPdfRenderer renderer) : IPdfService
{
    private const int FileNamePartLength = 50;

    public async Task<PdfFile> GenerateAsync(Guid reportId, CancellationToken ct)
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
            ReportVersion = model.ReportVersion,
            DetailsJson = JsonSerializer.Serialize(new { result = "Success" })
        });
        await db.SaveChangesAsync(ct);

        return new PdfFile(FileName(model), content);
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

        if (report.Status != RecordStatus.Registered)
            throw new InvalidStateException("本登録済みの報告書だけを PDF 出力できます。");

        var workTypes = await (
            from x in db.ReportWorkTypes.AsNoTracking()
            join m in db.WorkTypes on x.WorkTypeCode equals m.WorkTypeCode
            where x.ReportId == reportId
            orderby m.SortOrder, x.WorkTypeCode
            select new PdfWorkType(m.WorkTypeName, x.OtherText))
            .ToListAsync(ct);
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
            report.ReportNo!, report.ReportVersion, Jst.FromUtc(now),
            DateOnly.FromDateTime(Jst.FromUtc(report.CreatedAt).DateTime),
            workCase.CaseNo!, worker,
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

    /// <summary>R番号_機種名_客先名.pdf（定義書 v8）。R番号は一意なので、別の報告書とは重複しない。</summary>
    private static string FileName(ReportPdfModel model)
    {
        var parts = new[] { model.ReportNo, Sanitize(model.MachineName), Sanitize(model.Customer.Name) };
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
