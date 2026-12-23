namespace WorkReportSystem.Application.Exceptions;

/// <summary>404</summary>
public class NotFoundException(string message = "対象が存在しません。") : Exception(message);

/// <summary>403</summary>
public class ForbiddenException(string message = "この操作を行う権限がありません。") : Exception(message);

/// <summary>409 (rowversion 競合)</summary>
public class ConcurrencyConflictException(string message = "他の利用者が更新しました。最新の情報を再取得してください。") : Exception(message);

/// <summary>409 (状態エラー)。Voided の訂正など。</summary>
public class InvalidStateException(string message) : Exception(message);

/// <summary>409。連番が上限を超えるため採番できない。</summary>
public class SequenceExhaustedException(string sequenceKey)
    : Exception($"採番の上限に達したため、登録できません（{sequenceKey}）。");

/// <summary>422</summary>
public class ValidationFailedException(IDictionary<string, string[]> errors) : Exception("入力内容に誤りがあります。")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>501。未実装の処理を正常終了に見せないために送出する。</summary>
public class FeatureNotImplementedException(string apiId) : Exception($"{apiId} は未実装です。")
{
    public string ApiId { get; } = apiId;
}
