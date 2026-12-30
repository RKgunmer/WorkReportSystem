using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;

/// <summary>
/// e2e テスト専用。API のプロセスに DOTNET_STARTUP_HOOKS で読み込ませ、
/// 接続ごとに最初の SQL の直前で、制限付きの DB ユーザーに切り替える (元には戻せない)。
/// SQL 認証のログインや別の Windows アカウントを用意せずに、最小権限での動作を確認するために使う。
/// 接続プールは切り替え済みの接続を再利用できないため、接続文字列で Pooling=False にする。
/// </summary>
internal static class StartupHook
{
    public static void Initialize()
    {
        var user = Environment.GetEnvironmentVariable("E2E_DB_USER");
        if (string.IsNullOrEmpty(user)) throw new InvalidOperationException("E2E_DB_USER が未設定です。");
        DiagnosticListener.AllListeners.Subscribe(new ListenerObserver(user));
    }

    private sealed class ListenerObserver(string user) : IObserver<DiagnosticListener>
    {
        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name == "SqlClientDiagnosticListener") listener.Subscribe(new CommandObserver(user));
        }
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }

    private sealed class CommandObserver(string user) : IObserver<KeyValuePair<string, object?>>
    {
        private readonly ConcurrentDictionary<Guid, bool> _switched = new();

        public void OnNext(KeyValuePair<string, object?> e)
        {
            if (e.Key != "Microsoft.Data.SqlClient.WriteCommandBefore" || e.Value is null) return;

            var command = (DbCommand)e.Value.GetType().GetProperty("Command")!.GetValue(e.Value)!;
            var connection = command.Connection!;
            var id = (Guid)connection.GetType().GetProperty("ClientConnectionId")!.GetValue(connection)!;
            // 下の切り替え自身も通知されるため、先に登録して再帰を止める。
            if (!_switched.TryAdd(id, true)) return;

            using var execute = connection.CreateCommand();
            execute.Transaction = command.Transaction;
            execute.CommandText = $"EXECUTE AS USER = N'{user.Replace("'", "''")}' WITH NO REVERT;";
            execute.ExecuteNonQuery();
        }
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }
}
