# 認証プロバイダの切り替え

| | EntraId（既定・正式） | LocalJwt（開発・検証専用） |
|---|---|---|
| 署名 | Entra ID の公開鍵 (RS256) | 共有の秘密鍵 (HMAC-SHA256) |
| 必要な設定 | `EntraId:TenantId`、`EntraId:ClientId` | `LocalJwt:SigningKey`（32 バイト以上）、`Issuer`、`Audience` |
| 使える環境 | すべて | `Development` のみ。それ以外は起動に失敗 |
| 利用者 ID | `oid` クレーム | 同じ |
| 権限 | `scp` に `access_as_user`、`roles` に `Admin` | 同じ（名称は `EntraId:RequiredScope`、`EntraId:AdminRole`） |

LocalJwt の署名鍵を持つ人は、任意の利用者や管理者になりすませます。本物の業務データがある DB には使わないでください。

## Entra ID へ戻す手順

1. 環境変数 `Auth__Provider` を削除するか `EntraId` にする
2. 環境変数 `LocalJwt__SigningKey`、`LocalJwt__Issuer`、`LocalJwt__Audience` を削除する
3. `EntraId__TenantId`、`EntraId__ClientId` を設定する（アプリ登録は README の手順 2）
4. API を再起動する

### チェックリスト

- [ ] 起動ログに「認証プロバイダは LocalJwt」の警告が出ていない
- [ ] LocalJwt で発行したトークンが 401 になる
- [ ] Entra ID のトークンで `GET /api/me` が 200 になり、表示名とメールが正しい
- [ ] 管理者ロールを割り当てた利用者だけが管理者 API に到達する
- [ ] LocalJwt で作られた利用者が `Users` に残る DB を、本番に流用していない（検証用 DB は作り直す）
- [ ] `ASPNETCORE_ENVIRONMENT` が本番では `Development` になっていない
- [ ] **（必須）** `OtherWorkTypeCodes` を確定コードへ更新した（`appsettings.json` は空。[本番デプロイ手順](deployment.md)）

## GitHub 公開前チェック

### 秘密情報

- [ ] 署名鍵・接続文字列・テナント ID・クライアント ID をファイルに書いていない（環境変数で渡す）
- [ ] `appsettings*.json` の値がプレースホルダのままである
- [ ] 発行したトークンをログ、Issue、README に貼っていない
- [ ] 一度でもコミットした鍵は、削除ではなく作り直した（履歴に残るため）
- [ ] `appsettings.Local.json`、`*.secret.json`、`.env` などのローカル上書きファイルが除外されている
- [ ] テスト用・サンプル用の署名鍵（`tools/New-LocalJwt.ps1` などの既定値・例示）に固定の文字列が入っていない

### 一時 DB とテスト鍵

- [ ] 検証用 DB（`WorkReportSystem_Verify` など）を削除した。DB ファイル（`.mdf`、`.ldf`、`.bak`）をリポジトリに入れていない
- [ ] 検証コードと実行ログをリポジトリに入れていない（検証はソリューションの外で実施している）
- [ ] テスト用の署名鍵は実行のたびに生成し、使い回していない
- [ ] scratchpad やテスト用のプロジェクト・スクリプトに、接続文字列や本番を想定した `oid`・テナント ID が残っていない

### 公開範囲

- [ ] `bin/`、`obj/`、`.vs/`、`*.user` が除外されている（`.gitignore`）
- [ ] Git ルートは `WorkReportSystem`。その外にある設計資料（定義書、API 一覧）が混入していない。指示書（`CLAUDE.md`）はルートに置いて公開対象になるため、公開してよい内容か確認した
- [ ] `DDLv4.sql` とシード（`seed.dev.sql`、`seed.worktypes.dev.sql`）がルートにあり、README の相対パスと一致している
- [ ] 設計資料（`.xlsx` など）を同梱することにした場合は、作成者名・社内パス・コメント・非公開メモが残っていない
- [ ] `LICENSE`（MIT）の著作権者名が公開する名義になっている
- [ ] Git の `user.name` と `user.email` が公開してよい値になっている（コミット履歴に残る）
- [ ] 実在の利用者名・客先名・メールアドレスが含まれていない
