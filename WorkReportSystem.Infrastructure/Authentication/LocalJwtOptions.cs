using System.Text;
using Microsoft.Extensions.Configuration;

namespace WorkReportSystem.Infrastructure.Authentication;

public static class AuthProviders
{
    public const string EntraId = "EntraId";
    public const string LocalJwt = "LocalJwt";
}

/// <summary>開発・検証専用の HMAC-SHA256 JWT 設定。署名鍵はリポジトリに置かず、環境変数で渡す。</summary>
public sealed record LocalJwtOptions(string SigningKey, string Issuer, string Audience)
{
    private const int MinKeyBytes = 32;

    public static LocalJwtOptions Load(IConfiguration configuration)
    {
        var section = configuration.GetSection("LocalJwt");
        var errors = new List<string>();

        string Get(string key)
        {
            var value = section[key]?.Trim() ?? "";
            if (value.Length == 0 || value.StartsWith('<'))
                errors.Add($"LocalJwt:{key} が未設定です（環境変数 LocalJwt__{key}）。");
            return value;
        }

        var options = new LocalJwtOptions(Get("SigningKey"), Get("Issuer"), Get("Audience"));
        if (errors.Count == 0 && Encoding.UTF8.GetByteCount(options.SigningKey) < MinKeyBytes)
            errors.Add($"LocalJwt:SigningKey は {MinKeyBytes} バイト以上にしてください。");

        if (errors.Count > 0)
            throw new InvalidOperationException("認証設定エラー:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        return options;
    }

    // record の既定の ToString は鍵を出力するため置き換える。
    public override string ToString() => $"LocalJwtOptions {{ Issuer = {Issuer}, Audience = {Audience} }}";
}
