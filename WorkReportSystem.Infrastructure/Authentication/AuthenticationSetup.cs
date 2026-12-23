using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace WorkReportSystem.Infrastructure.Authentication;

public static class AuthenticationSetup
{
    public static IServiceCollection AddEntraIdAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var entra = EntraIdOptions.Load(configuration);
        services.AddSingleton(entra);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.Authority = entra.Authority;
            o.MapInboundClaims = false;
            o.TokenValidationParameters.ValidAudiences = [entra.ClientId, $"api://{entra.ClientId}"];
            o.TokenValidationParameters.ValidIssuer = entra.Authority;
            o.TokenValidationParameters.NameClaimType = "name";
            o.TokenValidationParameters.RoleClaimType = "roles";
        });

        return services.AddWorkReportPolicies(entra.RequiredScope, entra.AdminRole);
    }

    /// <summary>
    /// Auth:Provider で認証プロバイダを選ぶ。未指定は EntraId。
    /// LocalJwt は開発・検証専用で、Development 以外では起動に失敗させる。
    /// </summary>
    public static IServiceCollection AddWorkReportAuthentication(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var provider = configuration["Auth:Provider"]?.Trim();
        if (string.IsNullOrEmpty(provider) || provider.Equals(AuthProviders.EntraId, StringComparison.OrdinalIgnoreCase))
            return services.AddEntraIdAuthentication(configuration);
        if (!provider.Equals(AuthProviders.LocalJwt, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"認証設定エラー: Auth:Provider は {AuthProviders.EntraId} か {AuthProviders.LocalJwt} を指定してください。");
        if (!environment.IsDevelopment())
            throw new InvalidOperationException(
                $"認証設定エラー: {AuthProviders.LocalJwt} は Development 環境専用です（現在の環境: {environment.EnvironmentName}）。");
        return services.AddLocalJwtAuthentication(configuration);
    }

    private static IServiceCollection AddLocalJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var local = LocalJwtOptions.Load(configuration);
        // CurrentUser と認可が参照する権限名は、Entra ID と同じ設定を使う（テナント等は使わない）。
        var names = new EntraIdOptions("", "", "",
            RequiredSetting(configuration, "EntraId:RequiredScope"), RequiredSetting(configuration, "EntraId:AdminRole"));
        services.AddSingleton(names);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = local.Issuer,
                ValidAudience = local.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(local.SigningKey)),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                RequireExpirationTime = true,
                NameClaimType = "name",
                RoleClaimType = "roles"
            };
        });

        return services.AddWorkReportPolicies(names.RequiredScope, names.AdminRole);
    }

    private static string RequiredSetting(IConfiguration configuration, string key) =>
        configuration[key]?.Trim() is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"認証設定エラー: {key} が未設定です。");

    private static IServiceCollection AddWorkReportPolicies(this IServiceCollection services, string requiredScope, string adminRole)
    {
        var user = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(c => Guid.TryParse(c.User.FindFirstValue("oid"), out _)
                && (c.User.FindFirstValue("scp")?.Split(' ').Contains(requiredScope) ?? false))
            .Build();

        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(user)
            .SetFallbackPolicy(user)
            .AddPolicy(AuthorizationPolicies.AdminOnly, p => p.Combine(user).RequireRole(adminRole));

        return services;
    }
}
