using Microsoft.EntityFrameworkCore;
using WorkReportSystem.Application.Exceptions;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Services;

public class UserSyncService(IAppDbContext db, ICurrentUser currentUser) : IUserSyncService
{
    // DDL v4: DisplayName nvarchar(100) NOT NULL、Email nvarchar(256) NULL
    private const int DisplayNameMaxLength = 100;
    private const int EmailMaxLength = 256;

    public async Task EnsureCurrentUserAsync(CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var isActive = await FindIsActiveAsync(userId, ct) ?? await RegisterAsync(userId, ct);

        if (!isActive) throw new ForbiddenException("この利用者は無効化されています。");
    }

    private Task<bool?> FindIsActiveAsync(Guid userId, CancellationToken ct) =>
        db.Users.AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => (bool?)x.IsActive)
            .SingleOrDefaultAsync(ct);

    /// <summary>新規登録だけを行う。既存レコードは一切更新しない。</summary>
    private async Task<bool> RegisterAsync(Guid userId, CancellationToken ct)
    {
        var user = new User
        {
            UserId = userId,
            DisplayName = ToDisplayName(userId),
            // 切り詰めると別のアドレスになるため、長すぎる場合は保存しない。
            Email = currentUser.Email is { Length: <= EmailMaxLength } email ? email : null,
            IsActive = true
        };
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            // 同時初回アクセスで他の要求が先に登録した場合は、その行を使って継続する。
            // 後続処理の SaveChanges で再送されないように、追跡対象から外す。
            db.Users.Entry(user).State = EntityState.Detached;
            var existing = await FindIsActiveAsync(userId, ct);
            if (existing is null) throw; // 主キー競合以外の失敗
            return existing.Value;
        }
    }

    private string ToDisplayName(Guid userId)
    {
        var name = new[] { currentUser.DisplayName, currentUser.Email }
            .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))?.Trim() ?? userId.ToString();
        if (name.Length <= DisplayNameMaxLength) return name;

        // サロゲートペアの途中で切らない。
        var length = char.IsHighSurrogate(name[DisplayNameMaxLength - 1]) ? DisplayNameMaxLength - 1 : DisplayNameMaxLength;
        return name[..length];
    }
}
