using Microsoft.Extensions.Configuration;

namespace WorkReportSystem.Infrastructure.Authentication;

public sealed record EntraIdOptions(string Instance, string TenantId, string ClientId, string RequiredScope, string AdminRole)
{
    public string Authority => $"{Instance.TrimEnd('/')}/{TenantId}/v2.0";

    public static EntraIdOptions Load(IConfiguration configuration)
    {
        var section = configuration.GetSection("EntraId");
        var errors = new List<string>();

        string Get(string key, bool mustBeGuid = false)
        {
            var value = section[key]?.Trim() ?? "";
            if (value.Length == 0 || value.StartsWith('<'))
                errors.Add($"EntraId:{key} が未設定です（環境変数 EntraId__{key}）。");
            else if (mustBeGuid && !Guid.TryParse(value, out _))
                errors.Add($"EntraId:{key} は GUID で指定してください。");
            return value;
        }

        var options = new EntraIdOptions(
            Get("Instance"), Get("TenantId", true), Get("ClientId", true), Get("RequiredScope"), Get("AdminRole"));

        if (errors.Count > 0)
            throw new InvalidOperationException("認証設定エラー:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        return options;
    }
}
