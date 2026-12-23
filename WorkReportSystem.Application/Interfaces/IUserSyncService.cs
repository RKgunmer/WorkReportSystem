namespace WorkReportSystem.Application.Interfaces;

public interface IUserSyncService
{
    /// <summary>
    /// 認証済み利用者が Users になければ登録する (JIT プロビジョニング)。
    /// IsActive = 0 の場合は ForbiddenException を送出する。
    /// </summary>
    Task EnsureCurrentUserAsync(CancellationToken ct);
}
