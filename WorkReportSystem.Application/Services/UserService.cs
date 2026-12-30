using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Services;

public class UserService(IAppDbContext db, ICurrentUser currentUser, TimeProvider clock) : IUserService
{
    public async Task<MeModel> GetMeAsync(CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == currentUser.UserId, ct);

        // 登録と IsActive の確認は、前段の UserSyncService で実施済み。
        return new MeModel(
            currentUser.UserId,
            user?.DisplayName ?? currentUser.DisplayName,
            user?.Email ?? currentUser.Email,
            currentUser.IsAdmin,
            user is not null,
            user?.IsActive);
    }

    // USER-01: 自分を無効化できず、SetActiveAsync の再確認で相互の無効化も防ぐため、
    // 操作できる管理者が必ず 1 人は残る。
    public Task DeactivateAsync(Guid userId, CancellationToken ct) => SetActiveAsync(userId, false, ct);

    // USER-02
    public Task ActivateAsync(Guid userId, CancellationToken ct) => SetActiveAsync(userId, true, ct);

    // 管理者のみ(403)。自分自身の無効化(409) → 存在(404) → 状態(409)。
    private async Task SetActiveAsync(Guid userId, bool isActive, CancellationToken ct)
    {
        // コントローラーの AdminOnly ポリシーに加えて、ここでも確認する。
        if (!currentUser.IsAdmin) throw new ForbiddenException();
        var actorId = currentUser.UserId;
        if (!isActive && userId == actorId) throw new InvalidStateException("自分自身は無効化できません。");

        await using var transaction = await db.BeginTransactionAsync(ct);
        // 互いを同時に無効化する要求がデッドロックしないように、ロックの順序を固定する。
        var locked = new Dictionary<Guid, User?>();
        foreach (var id in new[] { actorId, userId }.Distinct().Order())
            locked[id] = await db.LockUserAsync(id, ct);

        // 要求の受付後に、他の管理者が操作者を無効化した場合。
        if (locked[actorId] is not { IsActive: true }) throw new ForbiddenException("この利用者は無効化されています。");
        var user = locked[userId] ?? throw new NotFoundException();
        if (user.IsActive == isActive)
            throw new InvalidStateException(isActive ? "この利用者は既に有効です。" : "この利用者は既に無効化されています。");

        user.IsActive = isActive;
        db.AuditLogs.Add(new AuditLog
        {
            TargetType = AuditCodes.TargetUser,
            TargetId = userId,
            ActorUserId = actorId,
            Action = isActive ? AuditCodes.ActionActivate : AuditCodes.ActionDeactivate,
            OccurredAt = UtcClock.Now(clock),
            DetailsJson = JsonSerializer.Serialize(new { changedFields = new[] { "isActive" } })
        });

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
