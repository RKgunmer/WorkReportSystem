using Microsoft.AspNetCore.Mvc.Controllers;
using WorkReportSystem.Application.Interfaces;

namespace WorkReportSystem.Api.Middleware;

/// <summary>
/// UseAuthorization の後に置く。認証・認可を通過した Controller への要求だけを対象にするため、
/// 401 / 403 になる要求では Users に登録しない。ヘルスチェックと OpenAPI は対象外。
/// </summary>
public class UserSyncMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IUserSyncService userSync)
    {
        if (context.User.Identity?.IsAuthenticated == true &&
            context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
        {
            await userSync.EnsureCurrentUserAsync(context.RequestAborted);
        }

        await next(context);
    }
}
