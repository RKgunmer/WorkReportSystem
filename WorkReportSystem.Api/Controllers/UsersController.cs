using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Infrastructure.Authentication;

namespace WorkReportSystem.Api.Controllers;

[Route("api/admin/users")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public class UsersController(IUserService users) : ApiControllerBase
{
    /// <summary>USER-01 利用者の無効化（管理者のみ）</summary>
    [HttpPost("{userId:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Deactivate(Guid userId, CancellationToken ct)
    {
        await users.DeactivateAsync(userId, ct);
        return NoContent();
    }

    /// <summary>USER-02 無効化した利用者を有効に戻す（管理者のみ）</summary>
    [HttpPost("{userId:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Activate(Guid userId, CancellationToken ct)
    {
        await users.ActivateAsync(userId, ct);
        return NoContent();
    }
}
