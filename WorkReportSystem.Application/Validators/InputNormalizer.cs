namespace WorkReportSystem.Application.Validators;

internal static class InputNormalizer
{
    /// <summary>空文字・空白のみは未入力 (NULL) とする。それ以外は変更しない。</summary>
    public static string? BlankToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
