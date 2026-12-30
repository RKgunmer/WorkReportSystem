# WorkReportSystem バックエンド (MVP 骨格)

作業報告書管理システムの ASP.NET Core Web API (.NET 10 / EF Core 10 / SQL Server / Microsoft Entra ID) です。
認証は、開発・検証用に LocalJwt へ切り替えられます（既定は Entra ID）。
**一部の業務 API は未実装で、HTTP 501 を返します。** 詳細は [docs/unimplemented.md](docs/unimplemented.md) を参照してください。

## 構成

| プロジェクト | 役割 |
|---|---|
| WorkReportSystem.Api | Controller、リクエスト DTO、例外処理、OpenAPI、ヘルスチェック |
| WorkReportSystem.Application | Service、`IAppDbContext`、応答モデル、検証 |
| WorkReportSystem.Infrastructure | `AppDbContext`、Fluent API 構成、Entra ID 認証、PDF の描画（QuestPDF） |
| WorkReportSystem.Domain | 12 テーブルのエンティティ |

独自の Repository 層はありません。Service が `IAppDbContext` を直接使います。

## 準備

### 1. データベース

空のデータベースに `DDLv4.sql`、続けて追加差分の `DDLv4.1.void-reason.sql`（`Reports.VoidReason` 列）を適用します。アプリはスキーマを変更しません（Migration と `EnsureCreated()` は未使用）。
`sqlcmd` で適用する場合は `-I`（`QUOTED_IDENTIFIER ON`、フィルター付きインデックスに必要）を付けてください。

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -b -I -f 65001 -d <DATABASE> -i .\DDLv4.sql
sqlcmd -S ".\SQLEXPRESS" -E -b -I -f 65001 -d <DATABASE> -i .\DDLv4.1.void-reason.sql
```

リポジトリのルートに、次のシードがあります。`-i` のファイル名を変えて、同じ方法で適用します。採番（ReportSequences）のシードはありません。

| ファイル | 内容 |
|---|---|
| `seed.dev.sql` | 都道府県 47 件 |
| `seed.worktypes.sql` | 作業区分の確定 5 区分（開発・本番の共通） |

アプリ用の DB ユーザーには最小限の権限だけを与えます。`role.app.sql` が権限をまとめたロール `workreport_app` を作り、`user.app.sql` が API を動かすアカウントをそのロールに追加します。

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -b -I -f 65001 -d <DATABASE> -i .\role.app.sql
$env:AppLogin = "<DOMAIN\ACCOUNT>"   # 例: IIS APPPOOL\WorkReportSystem
sqlcmd -S ".\SQLEXPRESS" -E -b -I -f 65001 -d <DATABASE> -i .\user.app.sql
```

`db_owner` などの他のロールや `sysadmin` のアカウントは、`user.app.sql` が拒否します。

### 2. Entra ID のアプリ登録 (API 側)

- 「API の公開」でスコープ `access_as_user` を追加する
- アプリロール `Admin` を追加し、管理者に割り当てる
- マニフェストの `requestedAccessTokenVersion` を `2` にする（v1 トークンは受け付けません）

スコープ名とロール名は `EntraId:RequiredScope`、`EntraId:AdminRole` で変更できます。

### 3. 設定

`appsettings.Development.json` はプレースホルダのみのサンプルです。実際の値は環境変数で上書きしてください。

```powershell
$env:ConnectionStrings__WorkReportDb = "Server=<SERVER>\SQLEXPRESS;Database=<DATABASE>;Integrated Security=True;Encrypt=True"
$env:EntraId__TenantId = "<TENANT-ID>"
$env:EntraId__ClientId = "<API-CLIENT-ID>"
```

ローカルの SQL Server Express が自己署名証明書の場合は、開発環境に限り `TrustServerCertificate=True` が必要です。
不足している設定があると、起動時に設定キー名を示して失敗します。認証を無効にする手段はありません。

| 設定キー | 内容 |
|---|---|
| `Auth:Provider` | `EntraId`（既定）か `LocalJwt` |
| `OtherWorkTypeCodes` | 「その他」の作業区分コードの配列。選択時は `otherText` が必須。`appsettings.json` で `OTHER` を指定済み。空にするとこの検証は行われない（起動時に警告） |
| `Pdf:License` | QuestPDF のライセンス種別（`Community` / `Professional` / `Enterprise`）。未設定だと PDF 出力は失敗する（起動時に警告）。[利用条件](https://www.questpdf.com/pricing)を確認して指定する |
| `Pdf:CompanyPhone` | PDF に印字する拠点の電話番号。未設定なら印字しない |

## Entra ID なしで動かす（LocalJwt、開発・検証専用）

手順 1 のデータベースを用意し、手順 2 と `EntraId__*` の設定を省略して、次を実行します。
`Development` 以外の環境では起動に失敗します。

```powershell
$env:ConnectionStrings__WorkReportDb = "Server=.\SQLEXPRESS;Database=<DATABASE>;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
$env:Auth__Provider = "LocalJwt"
$env:LocalJwt__SigningKey = .\tools\New-LocalJwt.ps1 -NewKey   # 鍵はファイルに保存しない
dotnet run --project WorkReportSystem.Api --launch-profile https

# 別のウィンドウで実行する場合は、同じ LocalJwt__SigningKey を設定してからトークンを発行する
$token = .\tools\New-LocalJwt.ps1 -Name "dev user" -Email "dev@example.com"   # -Admin で管理者
Invoke-RestMethod https://localhost:7108/api/me -Headers @{ Authorization = "Bearer $token" }
```

`-UserId` を指定しないと、発行のたびに別の利用者になります。同じ利用者として使う場合は固定の GUID を指定してください。
スクリプトの実行が拒否される場合は `powershell -ExecutionPolicy Bypass` で実行してください。
Entra ID へ戻す手順と公開前のチェックは [docs/auth-switching.md](docs/auth-switching.md) にあります。

## 利用者の登録

認証と認可を通過した利用者は、初回アクセス時に Users へ自動登録します（`oid` を `UserId` に使用）。
`Users.IsActive = 0` の利用者は、すべての API が 403 になります。

## ビルドと実行

```powershell
dotnet build WorkReportSystem.slnx
dotnet dev-certs https --trust   # 初回のみ
dotnet run --project WorkReportSystem.Api --launch-profile https
```

- Swagger UI: <https://localhost:7108/swagger> （Development のみ）
- OpenAPI: `/openapi/v1.json` （Development のみ）
- ヘルスチェック: `/health/live`（プロセス）、`/health/ready`（DB 接続）。どちらも匿名

## テスト

実プロセスと一時 DB を使う e2e テストは [tests/e2e](tests/e2e/README.md) にあります。

## 共通仕様

| 状況 | 応答 |
|---|---|
| JSON が壊れている、未知の項目がある | 400 |
| 未認証 | 401 |
| 権限なし、スコープなし | 403 |
| 対象なし | 404 |
| rowversion 競合 | 409 `urn:workreport:concurrency-conflict` |
| 状態エラー | 409 `urn:workreport:invalid-state` |
| 入力検証エラー | 422 `urn:workreport:validation` |
| 未実装 | 501 `urn:workreport:not-implemented` |

エラー本文は ProblemDetails です。`rowVersion` は Base64 文字列です。日時は DB に UTC で保存し、応答は JST (`+09:00`) で返す方針です（`Jst.FromUtc`）。

## 資料

- [本番デプロイ手順](docs/deployment.md)
- [Azure の構成とデプロイ](docs/azure.md)
- [運用の決まり（バックアップ、リストア、設定、監査ログ）](docs/operations.md)
- [認証の切り替えと公開前チェック](docs/auth-switching.md)
- [API エンドポイント一覧](docs/api-endpoints.md)
- [未実装機能一覧](docs/unimplemented.md)
- [設計資料との不一致一覧・DDL 照合・ビルド結果](docs/discrepancies.md)

定義書と API 一覧（`.xlsx`）は、このリポジトリに含めていません。

## ライセンス

[MIT License](LICENSE)

同梱しているフォント BIZ UDPGothic は [SIL Open Font License 1.1](WorkReportSystem.Infrastructure/Pdf/Fonts/OFL.txt) です。
