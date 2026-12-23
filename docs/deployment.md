# 本番デプロイ手順

ホスティング先、TLS 証明書、配置方法、バックアップは未確定のため、この手順には含みません。

## 必須チェック（1 つでも満たさない場合はデプロイしない）

- [ ] **`OtherWorkTypeCodes` を確定コードへ更新した。** 開発は仮コード `DEV_OTHER` で進めているが、本番では使わない
- [ ] 確定した「その他」コードが本番 DB の `WorkTypeMaster` に有効な状態で登録され、構成の値と一致している
- [ ] 本番 DB に `seed.worktypes.dev.sql`（`DEV_` コード）を適用していない
- [ ] `ASPNETCORE_ENVIRONMENT` が `Production` で、`Auth:Provider` が `EntraId`（または未設定）である

`OtherWorkTypeCodes` が未設定でも API は起動し、「その他」の自由入力必須チェックだけが行われません（起動時の警告のみ）。
誤ったコードを設定した場合は警告も出ないため、下の「起動後の確認」で確かめてください。

## 手順

### 1. データベース

1. 空のデータベースに `DDLv4.sql` を適用する
2. 都道府県と作業区分の正式なマスタを登録する（作業区分の正式コードと登録方法は未確定）
3. アプリ用の DB ユーザーには必要なデータ操作権限だけを与える（`db_owner` は付与しない）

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
