using Microsoft.EntityFrameworkCore;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Services;

public class UserService(IAppDbContext db, ICurrentUser currentUser) : IUserService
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
}
