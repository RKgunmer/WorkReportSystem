using WorkReportSystem.Application.Exceptions;

namespace WorkReportSystem.Application.Validators;

internal sealed class ValidationErrors
{
    private readonly Dictionary<string, List<string>> _errors = [];

    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var list)) _errors[field] = list = [];
        list.Add(message);
    }

    public void MaxLength(string field, string? value, int max)
    {
        if (value?.Length > max) Add(field, $"{max}文字以内で入力してください。");
    }

    public void Required(string field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) Add(field, "本登録には入力が必須です。");
    }

    public void ThrowIfAny()
    {
        if (_errors.Count > 0)
            throw new ValidationFailedException(_errors.ToDictionary(x => x.Key, x => x.Value.ToArray()));
    }
}
