# 本番デプロイ手順

ホスティング先、TLS 証明書、配置方法、バックアップは未確定のため、この手順には含みません。

## 必須チェック（1 つでも満たさない場合はデプロイしない）

- [ ] **`OtherWorkTypeCodes` を確定コードへ更新した。** 開発は仮コード `DEV_OTHER` で進めているが、本番では使わない
- [ ] 確定した「その他」コードが本番 DB の `WorkTypeMaster` に有効な状態で登録され、構成の値と一致している
- [ ] 本番 DB に `seed.worktypes.dev.sql`（`DEV_` コード）を適用していない
- [ ] 本番 DB に `DDLv4.1.void-reason.sql` を適用した（未適用だと報告書を読み書きする API がすべて失敗する）
- [ ] `ASPNETCORE_ENVIRONMENT` が `Production` で、`Auth:Provider` が `EntraId`（または未設定）である

`OtherWorkTypeCodes` が未設定でも API は起動し、「その他」の自由入力必須チェックだけが行われません（起動時の警告のみ）。
誤ったコードを設定した場合は警告も出ないため、下の「起動後の確認」で確かめてください。

## 手順

### 1. データベース

1. 空のデータベースに `DDLv4.sql`、続けて `DDLv4.1.void-reason.sql` を適用する（稼働中の DB は下の「列追加の適用」）
2. 都道府県と作業区分の正式なマスタを登録する（作業区分の正式コードと登録方法は未確定）
3. アプリ用の DB ユーザーには必要なデータ操作権限だけを与える（`db_owner` は付与しない）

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
| `OtherWorkTypeCodes__0` | 確定した「その他」コード（複数ある場合は `__1`、`__2` …） |

`LocalJwt__*` は設定しません。Entra ID のアプリ登録は [README](../README.md) を参照してください。

### 3. 起動後の確認

- [ ] 起動ログに「OtherWorkTypeCodes が未設定」と「認証プロバイダは LocalJwt」の警告が出ていない
- [ ] 確定コードの作業区分を `otherText` なしで指定して下書きを作成（REPORT-01）すると 422 になる
- [ ] `/health/ready` が正常を返す
- [ ] [Entra ID の確認項目](auth-switching.md#チェックリスト)を満たしている

### 4. リリース前の実環境スモーク

実際の Entra ID テナントが発行したトークンでの動作は未確認です。リリース前に実環境で確認します。

- [ ] 実トークンで `GET /api/me` が 200 を返し、利用者が登録される
- [ ] `Admin` ロールのない利用者は管理者 API（REPORT-06 など）が 403、ロールのある利用者は実行できる
- [ ] トークンなし、別のクライアント ID 向けのトークンは 401
- [ ] 案件検索（`GET /api/cases`）と子報告書一覧が 200 を返す

## 適用を検討する DB 側の変更（未適用）

### READ_COMMITTED_SNAPSHOT（RCSI）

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

- [ ] 検証用の DB で有効にして、全 API の同時実行の確認をやり直した（通常の読み取りが更新のロックを待たなくなり、直前に確定した値を読むようになる。**この設定での動作は未確認**）
- [ ] 他の接続がない時間帯に実行する（接続が残っていると `ALTER DATABASE` が終わらない）
- [ ] `tempdb` の容量と負荷に余裕がある（行の旧版を保持する）
