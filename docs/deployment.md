# 本番デプロイ手順

本番は Azure App Service と Azure SQL Database に決めました。Azure の構築とデプロイは [Azure の構成とデプロイ](azure.md)、バックアップと設定は [運用の決まり](operations.md) を参照してください。
このファイルには、環境によらない確認項目をまとめています。

## 必須チェック（1 つでも満たさない場合はデプロイしない）

- [ ] 本番 DB に `seed.worktypes.sql`（確定 5 区分）を適用した
- [ ] `OtherWorkTypeCodes`（`appsettings.json` は `OTHER`）が、本番 DB の有効な作業区分と一致している
- [ ] 本番 DB に以前の仮コード（`DEV_`）が有効なまま残っていない
- [ ] 本番 DB に `DDLv4.1.void-reason.sql` を適用した（未適用だと報告書を読み書きする API がすべて失敗する）
- [ ] QuestPDF の利用条件を確認し、該当するライセンスを `Pdf__License` に指定した（`Community` は年間総収益 100 万 USD 未満などの条件があり、公的機関と上場企業は対象外）
- [ ] `Pdf__CompanyPhone` に拠点の電話番号を設定し、PDF に正しく印字される
- [ ] `ASPNETCORE_ENVIRONMENT` が `Production` で、`Auth:Provider` が `EntraId`（または未設定）である

`OtherWorkTypeCodes` が空でも API は起動し、「その他」の自由入力必須チェックだけが行われません（起動時の警告のみ）。
誤ったコードを設定した場合は警告も出ないため、下の「起動後の確認」で確かめてください。

## 手順

### 1. データベース

1. 空のデータベースに `DDLv4.sql`、続けて `DDLv4.1.void-reason.sql` を適用する（稼働中の DB は下の「列追加の適用」）
2. `seed.dev.sql`（都道府県 47 件）と `seed.worktypes.sql`（作業区分 5 件）でマスタを登録する
3. `role.app.sql` を適用し、環境変数 `AppLogin` に API を動かすアカウントを指定して `user.app.sql` を適用する（コマンドは [README](../README.md) の手順 1）

SQL 認証のログインを使う場合は、先に管理者がログインを作成してください（パスワードをファイルに残さないため、スクリプトでは作成しません）。

#### 列追加の適用（稼働中の DB）

API を更新する**前に**適用します。列は NULL 許可なので、適用後も更新前の API は動きます。

事前確認:

- [ ] 接続先のサーバー名とデータベース名が正しい
- [ ] 適用前のバックアップを取得した
- [ ] 同じ内容を検証用の DB で適用して確認した
- [ ] 適用するアカウントに `dbo.Reports` の `ALTER` 権限がある（アプリ用の DB ユーザーは使わない）
- [ ] 次の結果が 0 行（1 行以上なら列が既にあるので、定義を確認する）

```sql
SELECT name, TYPE_NAME(system_type_id) AS type, max_length, is_nullable
FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Reports') AND name = N'VoidReason';
```

反映:

```powershell
sqlcmd -S "<SERVER>" -E -b -I -f 65001 -d <DATABASE> -i .\DDLv4.1.void-reason.sql
```

反映後の確認:

- [ ] 上の SQL が 1 行（`nvarchar`、`max_length` 1000 = 500 文字、`is_nullable` 1）を返す
- [ ] 新しい API に更新する

列の追加には短時間のテーブルロックが必要です。長いトランザクションがない時間帯に実行してください。
戻す場合は API を以前の版に戻します。列は残して構いません（削除すると保存済みの無効化理由が失われます）。

### 2. 設定（環境変数）

| 環境変数 | 値 |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__WorkReportDb` | 本番 DB の接続文字列 |
| `EntraId__TenantId` | テナント ID |
| `EntraId__ClientId` | API のクライアント ID |
| `OtherWorkTypeCodes__0` | 通常は不要（`appsettings.json` の `OTHER` を上書きする場合だけ指定） |
| `Pdf__License` | `Community` / `Professional` / `Enterprise` |
| `Pdf__CompanyPhone` | PDF に印字する拠点の電話番号。Entra ID に登録されている拠点の番号を転記する（未設定だと印字されない） |

`LocalJwt__*` は設定しません。Entra ID のアプリ登録は [README](../README.md) を参照してください。

### 3. 起動後の確認

- [ ] 起動ログに「OtherWorkTypeCodes が未設定」と「認証プロバイダは LocalJwt」の警告が出ていない
- [ ] 確定コードの作業区分を `otherText` なしで指定して下書きを作成（REPORT-01）すると 422 になる
- [ ] `/health/ready` が正常を返す
- [ ] API が最小権限のアカウントで接続している（`SELECT DISTINCT login_name FROM sys.dm_exec_sessions WHERE database_id = DB_ID(N'<DATABASE>')` を管理者が実行して確認）
- [ ] 登録済みの報告書の PDF（PDF-01）を出力でき、日本語が正しく表示・検索できる
- [ ] [Entra ID の確認項目](auth-switching.md#チェックリスト)を満たしている

### 4. リリース前の実環境スモーク

検証環境（F1）では、実際の Entra ID のトークンで管理者 API と、案件の作成から無効化までを確認しました（[不一致一覧](discrepancies.md) 第30章）。本番環境でもリリース前に確認します。

- [ ] 実トークンで `GET /api/me` が 200 を返し、利用者が登録される
- [ ] `Admin` ロールのない利用者は管理者 API（REPORT-06 など）が 403、ロールのある利用者は実行できる
- [ ] トークンなし、別のクライアント ID 向けのトークンは 401
- [ ] 案件検索（`GET /api/cases`）と子報告書一覧が 200 を返す

## 適用を検討する DB 側の変更（未適用）

### READ_COMMITTED_SNAPSHOT（RCSI）

**Azure SQL Database では既定で有効です。** この設定での全 e2e テストは成功しています。以下は SQL Server で動かす場合の判断です。

案件検索（CASE-01）は更新と同時に実行するとデッドロックすることがあり、現在は API が最大 5 回まで再試行します。
RCSI を有効にすると、読み取りが更新のロックを待たなくなり、この衝突を減らせます。**負荷試験または本番移行のときに、適用するかを判断します。**

判断の目安は、ログの 1205（デッドロック）の発生頻度と、再試行を使い切った 500 の有無です。

```sql
-- 現在の状態 (1 なら有効)
SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = N'<DATABASE>';
-- 適用 (戻す場合は OFF)
ALTER DATABASE [<DATABASE>] SET READ_COMMITTED_SNAPSHOT ON;
```

適用前に確認すること:

- [x] 検証用の DB で有効にして、全 e2e テスト（同時実行を含む）をやり直した（2026-12-30）
- [ ] 他の接続がない時間帯に実行する（接続が残っていると `ALTER DATABASE` が終わらない）
- [ ] `tempdb` の容量と負荷に余裕がある（行の旧版を保持する）

## 会社で利用する場合のライセンス確認

調査日は 2026-12-24 です。価格と条件は変わるため、利用を始める前に各公式ページで確認し直してください。
現在は個人開発で、QuestPDF は Community ライセンスを使っています。**年間総収益が 100 万 USD 以上の会社は Community の対象外です。**

### 利用前のチェック

- [ ] QuestPDF の有料ライセンスを**本番利用の前に**購入し、`Pdf__License` を変更した
- [ ] SQL Server Express の上限で足りることを確認した
- [ ] Entra ID のロール割り当て方法に必要なプランを確認した
- [x] PDF のフォントは OFL 版の BIZ UDPGothic を同梱した（サーバーのフォントは使わない）
- [ ] 開発ツール（Visual Studio など）のライセンスが会社の条件を満たすことを確認した

### QuestPDF

利用できるライセンスは、開発者個人ではなく、アプリを所有して利益を得る側の条件で決まります。個人で書いたコードを会社で使う場合も同じです。
公的機関と上場企業は、収益にかかわらず Community の対象外です。

| ライセンス | 対象 | 価格（税別） |
|---|---|---|
| Professional | 1 法人 | 1,999 USD / 年 |
| Enterprise | グループ会社を含む | 4,999 USD / 年 |

- どちらも開発者数は無制限。更新をやめても、期間中に公開されたバージョンは使い続けられる
- 購入前の社内評価（本番以外）は 60 日まで
- 対象だった利用者が対象外になった場合は 90 日の移行期間がある。最初から対象外の会社の新規導入には当てにしない

出典: [料金](https://www.questpdf.com/pricing)、NuGet パッケージ同梱の `LICENSE.md`（2026.9.2）

### その他の依存パッケージ

NuGet パッケージ（推移的な依存を含む）で、年間収益などの利用条件が見つかったのは QuestPDF だけです。

| 対象 | ライセンス | 注意 |
|---|---|---|
| Microsoft の各パッケージ（下の 2 つ以外）、`Swashbuckle.AspNetCore.SwaggerUI` | MIT（パッケージの表記） | 配布時は著作権表示が必要 |
| `Microsoft.Data.SqlClient.SNI.runtime` | Microsoft 独自条項 | アプリを社外に配布する場合は配布条件がある |
| `Microsoft.Identity.Client.NativeInterop` | Microsoft 独自条項 | 収益条件の語句検索では該当なし。**全文は未確認** |
| QuestPDF 同梱の描画部品と Lato フォント | MIT、BSD、Apache 2.0、OFL など | 配布時は著作権表示が必要 |

依存パッケージを追加・更新した場合は、確認し直してください。

### ライブラリ以外

| 対象 | 確認すること |
|---|---|
| SQL Server 2025 Express | 無料。DB は 1 つあたり 50 GB まで、CPU は 1 ソケットか 4 コアまでなどの上限がある（[エディション比較](https://learn.microsoft.com/en-us/sql/sql-server/editions-and-components-of-sql-server-2025)） |
| Entra ID | `Admin` ロールの利用者個人への割り当ては無料枠でできる。グループへの割り当ては P1 以上が必要（[割り当ての手順](https://learn.microsoft.com/en-us/entra/identity/enterprise-apps/assign-user-or-group-access-portal)） |
| BIZ UDPGothic | OFL で公開されている版を同梱。Windows 付属の版は使わない。配布するときは `OFL.txt` を付ける |
| Visual Studio Community（使う場合） | 規模の大きい組織（PC 250 台超または年間収益 100 万 USD 超）の業務開発には原則使えない。**今回は公式の条項を確認していない** |
