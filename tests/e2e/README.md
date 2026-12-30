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

## 内容

| ファイル | 対象 |
|---|---|
| `report-pdf.test.ps1` | PDF-01 |
| `draft-list.test.ps1` | DRAFT-01 |
| `case-draft-delete.test.ps1` | DRAFT-02、子の追加との競合 |
| `report-draft-delete.test.ps1` | DRAFT-03 |
| `report-draft-race.test.ps1` | DRAFT-03 と REPORT-03・04 の同時実行 |
| `case-correction.test.ps1` | CASE-06、子の操作との同時実行 |
| `work-types.test.ps1` | 作業区分 |

CASE-01〜05、REPORT-01〜06 の機能全体を網羅するテストではありません。同時実行のテストには数分かかります。
