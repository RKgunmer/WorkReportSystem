using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using WorkReportSystem.Application.Interfaces;

namespace WorkReportSystem.Infrastructure.Authentication;

public class CurrentUser(IHttpContextAccessor accessor, EntraIdOptions options) : ICurrentUser
{
    private ClaimsPrincipal Principal => accessor.HttpContext?.User
        ?? throw new InvalidOperationException("HTTP コンテキストがありません。");

    public Guid UserId => Guid.Parse(Principal.FindFirstValue("oid")
        ?? throw new InvalidOperationException("oid クレームがありません。"));

    public string? DisplayName => Principal.FindFirstValue("name");
    public string? Email => Principal.FindFirstValue("email") ?? Principal.FindFirstValue("preferred_username");
    public bool IsAdmin => Principal.IsInRole(options.AdminRole);
}
