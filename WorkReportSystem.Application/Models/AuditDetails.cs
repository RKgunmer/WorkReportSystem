using System.Text.Json;

namespace WorkReportSystem.Application.Models;

/// <summary>AuditLogs.DetailsJson の組み立て。</summary>
public static class AuditDetails
{
    /// <summary>個人情報の記録範囲が未確定のため、値は残さず、値のある項目名だけを記録する。</summary>
    public static string ChangedFields<T>(T input) where T : class
    {
        var fields = typeof(T).GetProperties()
            .Where(p => p.GetValue(input) is { } value && value is not System.Collections.ICollection { Count: 0 })
            .Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name));
        return JsonSerializer.Serialize(new { changedFields = fields });
    }
}