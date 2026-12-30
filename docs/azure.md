# Azure の構成とデプロイ

2026-12-30 に、Azure App Service と Azure SQL Database を使うことに決めました。無料の [F1 プランでの検証](#f1-プランでの検証)は 2026-12-31 に一通り終えました（結果は[不一致一覧](discrepancies.md) 第30章）。
本番は Standard 以上でスロットを使います。**本番のリソースは未作成で、スロットを使う手順は未確認です。**

## 本番の構成

| 項目 | 内容 |
|---|---|
| App Service | Windows、64 ビット、.NET 10。**Standard (S1) 以上**（デプロイスロットの条件。Free・Basic では使えない） |
| スロット | 運用と `staging`。DB も分ける（`staging` から本番 DB に接続しない） |
| TLS | 独自ドメインは使わない。`*.azurewebsites.net` の証明書は Azure が用意するため、マネージド証明書の作成は不要 |
| DB | Azure SQL Database。照合順序は `Japanese_CI_AS`（検証環境と同じ。**作成後は変更できない**） |
| DB への接続 | マネージド ID。パスワードは使わない |
| デプロイ | GitHub Actions（[deploy.yml](../.github/workflows/deploy.yml)）。Azure へのログインは OIDC で、鍵を保存しない |

料金はスロットと DB の構成で変わります。作成前に[料金計算ツール](https://azure.microsoft.com/pricing/calculator/)で確認してください。

## F1 プランでの検証

本番とは別に、検証用の App Service (Free F1) と DB を作ります。**実際の客先情報は入れません。**

| 項目 | F1 での扱い |
|---|---|
| スロット | 使えない。検証用アプリへ直接配置する（`deploy` の `target` に `verify` を選ぶ） |
| プロセス | 32 ビットのみ。ワークフローが `win-x86` で発行する |
| CPU | 1 日 60 分、5 分ごとに 3 分まで。メモリとストレージは 1 GB。負荷試験はしない |
| 常時接続 | 使えない。しばらく使わないと停止し、次の最初の要求が遅い |
| DB への経路 | プライベートエンドポイントと VNet 統合は使えない。アプリの送信 IP アドレスをファイアウォールで許可する |
| DB | Azure SQL Database の無料枠を使える。15 分使わないと一時停止し、再開中の要求は失敗することがある。月の上限に達したときは「翌月まで一時停止」を選ぶ（追加料金を防ぐ） |

準備は下の「初回の準備」のうち、次のように読み替えます。

- DB とアプリは検証用の 1 組だけ作る。DB のユーザーは `$env:AppIdentity = "<VERIFY_APP>"`
- 64 ビットと「常時接続」の設定は行わない
- `ASPNETCORE_ENVIRONMENT` は `Staging` にする（`LocalJwt` は使えない。Entra ID で検証する）
- GitHub に environment `verify` を作り、フェデレーション資格情報と secrets を登録する。variables は `AZURE_VERIFY_RESOURCE_GROUP` と `AZURE_VERIFY_WEBAPP_NAME`

| F1 で確認できること | 本番のプランで確認すること |
|---|---|
| OIDC でのログインと配置 | スロットへの配置、承認、入れ替えと切り戻し |
| 実際の Entra ID トークンでの認証とロール | スロット固定の設定が入れ替わらないこと |
| マネージド ID での DB 接続と最小権限 | スロットごとのマネージド ID での接続 |
| PDF の出力（32 ビット） | PDF の出力（64 ビット）、性能 |
| DDL とマスタの適用、RCSI での動作 | リストア訓練 |

右の列は、本番のリソースを作った後、利用を始める前に確認します。

## 初回の準備

### 1. データベース

1. 照合順序 `Japanese_CI_AS` を指定して（Azure の既定は `SQL_Latin1_General_CP1_CI_AS`。無料枠の画面から作ると見落としやすいため、`az sql db create --collation Japanese_CI_AS` を勧める）、本番用と `staging` 用のデータベースを作る
2. SQL サーバーに Microsoft Entra 管理者を設定し、認証を Microsoft Entra のみにする
3. App Service からの接続を許可する（可能ならプライベートエンドポイント。難しければファイアウォール規則）
4. それぞれのデータベースに、Entra 管理者で次の順に適用する

```powershell
$server = "<SERVER>.database.windows.net"
$admin = "<ENTRA_ADMIN>"   # Entra 管理者のユーザー名。-P を付けないと、ログイン画面が開く (MFA 可)
foreach ($f in 'DDLv4.sql','DDLv4.1.void-reason.sql','seed.dev.sql','seed.worktypes.sql','role.app.sql') {
  sqlcmd -S $server -d <DATABASE> -G -U $admin -b -I -f 65001 -i .\$f
  if ($LASTEXITCODE) { throw $f }
}
# マネージド ID を有効にした後（手順 2）に実行する。staging の DB では "<APP>/slots/staging"
$env:AppIdentity = "<APP>"
sqlcmd -S $server -d <DATABASE> -G -U $admin -b -I -f 65001 -i .\user.azure.sql
```

`user.azure.sql` は Azure SQL Database 専用です。Cloud Shell には `sqlcmd` が入っていないため、使う場合は [go-sqlcmd](https://github.com/microsoft/go-sqlcmd) を追加します（`-G` だけでログインでき、`-f` と環境変数 `AppIdentity` は使わず、`$(AppIdentity)` を名前に置き換えて実行する）。

### 2. App Service

CLI でプランを作る場合は、Windows にするため `az appservice plan create` に `--is-linux false` を付ける。API 用のアプリ登録は、マニフェストの `requestedAccessTokenVersion` が `2` であることを確認する。

- [ ] プラットフォームを 64 ビットにする（本番は `win-x64` で発行するため）
- [ ] 「HTTPS のみ」を有効、最小 TLS バージョンを 1.2 以上にする
- [ ] 「常時接続」を有効にする
- [ ] 運用と `staging` の**両方**で、システム割り当てマネージド ID を有効にする（ID はスロットごとに別で、入れ替えても移動しない）
- [ ] FTP と基本認証による発行を無効にする
- [ ] アプリケーション設定を登録する。値は [運用の決まり](operations.md#アプリケーション設定) の表に従い、「スロット設定」の指定も合わせる

### 3. GitHub

- [ ] デプロイ用の Entra ID アプリに、フェデレーション資格情報を 2 つ登録する（environment の `staging` と `production`）。API 用のアプリ登録とは分ける
  - サブジェクトの形式は `repo:<所有者>@<所有者 ID>/<リポジトリ>@<リポジトリ ID>:environment:<環境名>`（[2026 年 7 月 15 日以降に作られたリポジトリの形式](https://github.blog/changelog/2026-04-23-immutable-subject-claims-for-github-actions-oidc-tokens/)）。数値の ID は `https://api.github.com/repos/<所有者>/<リポジトリ>` の `owner.id` と `id`
- [ ] そのアプリに、App Service の「Web サイト共同作成者」だけを割り当てる（サブスクリプション全体には付けない）
- [ ] environment `staging` と `production` を作り、`production` に承認者を設定する
- [ ] それぞれの environment に secrets を登録する: `AZURE_CLIENT_ID`、`AZURE_TENANT_ID`、`AZURE_SUBSCRIPTION_ID`
- [ ] リポジトリの variables を登録する: `AZURE_RESOURCE_GROUP`、`AZURE_WEBAPP_NAME`

## デプロイ

1. DB の変更がある場合は、先に `staging`、次に本番の DB へ適用する。入れ替えの前後で新旧どちらの API も動く変更（列の追加など）に限る
2. GitHub の Actions で `deploy` を `main` から、`target` に `production` を選んで実行する
3. `staging` のヘルスチェックが通ったら、[起動後の確認](deployment.md#3-起動後の確認)を `staging` で行う
4. `production` を承認する。スロットが入れ替わり、運用に反映される

**元に戻す場合:** 直後なら `staging` に以前の版が残っているので、もう一度入れ替えます。

```powershell
az webapp deployment slot swap -g <RESOURCE_GROUP> -n <APP> --slot staging --target-slot production
```

## Azure SQL Database での違い

| 項目 | 内容 |
|---|---|
| RCSI | 既定で有効。この設定で全 e2e テストを実行し、成功した（[不一致一覧](discrepancies.md) 第30章） |
| バックアップ | 自動で取得される。`BACKUP DATABASE` でファイルに取る運用はしない（[運用の決まり](operations.md)） |
| 一時的な接続エラー | 保守や拡張のときに接続が切れることがある。更新処理は明示的なトランザクションを使うため、EF Core の自動再試行（`EnableRetryOnFailure`）は**有効にしていない**。その場合は 500 になり、利用者の再操作が必要 |
| 自動一時停止 | サーバーレスの自動一時停止を使うと、再開中の最初の要求が失敗しやすい。本番では使わない |

## 参考

- [スロットの要件と、入れ替わる設定](https://learn.microsoft.com/en-us/azure/app-service/deploy-staging-slots)
- [App Service のプランごとの上限](https://learn.microsoft.com/en-us/azure/azure-resource-manager/management/azure-subscription-service-limits)
- [Azure SQL Database の無料枠](https://learn.microsoft.com/en-us/azure/azure-sql/database/free-offer?view=azuresql)
- [マネージド ID での DB 接続](https://learn.microsoft.com/en-us/azure/app-service/tutorial-connect-msi-sql-database)
- [GitHub Actions でのデプロイ](https://learn.microsoft.com/en-us/azure/app-service/deploy-github-actions)
- [行のバージョン管理と RCSI](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-transaction-locking-and-row-versioning-guide?view=azuresqldb-current)
