namespace WorkReportSystem.Application.Validators;

public static class RowVersionValidator
{
    /// <summary>Base64 の expectedRowVersion を 8 バイトに変換する。不正なら 422。</summary>
    public static byte[] Parse(string? value, string field = "expectedRowVersion")
    {
        var buffer = new byte[8];
        if (value is not null && Convert.TryFromBase64String(value, buffer, out var written) && written == 8)
            return buffer;

        var e = new ValidationErrors();
        e.Add(field, "取得時の rowVersion (Base64) を指定してください。");
        e.ThrowIfAny();
        return buffer;
    }
}
