# e2e テスト

実際の API プロセスと SQL Server を使う確認です。テストごとに一時 DB を作成し、終了時に削除します。認証は LocalJwt で、署名鍵は実行のたびに作ります。

## 必要なもの

- Windows PowerShell 5.1、.NET 10 SDK、`sqlcmd`
- Windows 認証で接続でき、DB を作成・削除できる SQL Server（既定は `.\SQLEXPRESS`）。**開発用の環境でだけ実行してください**
- PDF のテストには `appsettings.Development.json` の `Pdf:License` を使う（[利用条件](../../docs/deployment.md)を確認）

## 実行

```powershell
powershell -ExecutionPolicy Bypass -File .\tests\e2e\run-all.ps1
```

1 件だけ実行する場合は、先に `dotnet build WorkReportSystem.slnx` を実行してから、対象の `*.test.ps1` を指定します。
`-Server` と `-Port` で接続先と待ち受けポートを変更できます。API のログと PDF は `%TEMP%\WorkReportSystem-e2e\<テスト名>` に残ります。

一時 DB は、Azure SQL Database の既定に合わせて RCSI（`READ_COMMITTED_SNAPSHOT`）を有効にします。SQL Server の既定（無効）で確認する場合は、環境変数 `E2E_RCSI` に `0` を設定してください。
`dotnet publish` の結果（F1 用の 32 ビット版など）を確認する場合は、`E2E_API_EXE` に exe の絶対パスを設定してください。

## 内容

| ファイル | 対象 |
|---|---|
| `case-api.test.ps1` | CASE-01〜05 |
| `report-api.test.ps1` | REPORT-01〜06、採番、訂正と無効化の競合 |
| `least-privilege.test.ps1` | 最小権限の DB ユーザーでの全 API と、権限の範囲 |
| `restore-sequences.test.ps1` | リストア後の採番の調整（`restore.sequences.sql`） |
| `report-pdf.test.ps1` | PDF-01 |
| `draft-list.test.ps1` | DRAFT-01 |
| `case-draft-delete.test.ps1` | DRAFT-02、子の追加との競合 |
| `report-draft-delete.test.ps1` | DRAFT-03 |
| `report-draft-race.test.ps1` | DRAFT-03 と REPORT-03・04 の同時実行。`-Shard 0`〜`3` で 4 分割でき、ポートを変えて並列に実行できる |
| `case-correction.test.ps1` | CASE-06、子の操作との同時実行 |
| `case-correction-delete-race.test.ps1` | CASE-06 と DRAFT-02 の同時実行 |
| `work-types.test.ps1` | 作業区分 |
| `user-deactivate.test.ps1` | 利用者の無効化と有効化（USER-01・02） |

`least-privilege.test.ps1` は、テスト専用の `RestrictedDbHook` を API のプロセスに読み込ませ、すべての SQL を制限付きの DB ユーザーで実行します（`EXECUTE AS`）。製品のコードには影響しません。
ログインの作成も確認しますが、トランザクションを取り消すためサーバーには残りません。

同時実行のテストには数分かかります。
