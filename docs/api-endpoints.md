# API エンドポイント一覧

すべて認証とスコープが必須です。「管理」は `Admin` アプリロールです。
「本人」の判定（作成者かどうか）は Service で行います（現時点で実装済みなのは CASE-02・04・05、CASE-06、REPORT-01〜06、DRAFT-01、PDF-01）。

| ID | メソッド・URL | 権限（仕様） | 骨格で強制する権限 | 状態 |
|---|---|---|---|---|
| AUTH-01 | GET `/api/me` | 本人 | 認証 | 実装 |
| CASE-01 | GET `/api/cases` | 全員 | 認証 | 実装 |
| CASE-02 | GET `/api/cases/{caseId}` | Registered 全員 / Draft 本人・管理 | **認証 + Draft は本人・管理** | 実装 |
| CASE-03 | POST `/api/cases` | 認証済み | 認証 | 実装（201） |
| CASE-04 | PATCH `/api/cases/{caseId}/draft` | 本人・管理 | **認証 + 本人・管理** | 実装 |
| CASE-05 | GET `/api/cases/{caseId}/reports` | 全員 | **認証 + Draft 親は本人・管理** | 実装 |
| CASE-06 | PATCH `/api/cases/{caseId}` | 本人・管理 | **認証 + 本人・管理** | 実装 |
| REPORT-01 | POST `/api/cases/{caseId}/reports` | 他者の登録済み親にも追加可 | **認証 + Draft 親は本人・管理** | 実装（201） |
| REPORT-02 | GET `/api/reports/{reportId}` | Registered 全員 / Draft 本人・管理 | **認証 + Draft は本人・管理** | 実装 |
| REPORT-03 | PATCH `/api/reports/{reportId}/draft` | 本人・管理 | **認証 + 本人・管理** | 実装 |
| REPORT-04 | POST `/api/reports/{reportId}/register` | 本人・管理 | **認証 + 本人・管理** | 実装 |
| REPORT-05 | PATCH `/api/reports/{reportId}` | 本人・管理 | **認証 + 本人・管理** | 実装 |
| REPORT-06 | POST `/api/reports/{reportId}/void` | 管理のみ | **管理** | 実装 |
| DRAFT-01 | GET `/api/drafts` | 本人分 / 管理は全件 | **認証 + 本人分・管理は全件** | 実装 |
| DRAFT-02 | DELETE `/api/drafts/cases/{caseId}` | 管理のみ | **管理** | 実装（204） |
| DRAFT-03 | DELETE `/api/drafts/reports/{reportId}` | 管理のみ | **管理** | 実装（204） |
| PDF-01 | GET `/api/reports/{reportId}/pdf` | Registered 全員 / Draft 本人・管理 | **認証 + Draft は本人・管理** | 実装 |
| LOOKUP-01 | GET `/api/lookups/work-types` | 認証済み | 認証 | 実装 |
| LOOKUP-02 | GET `/api/lookups/control-box-types` | 認証済み | 認証 | 実装 |
| AUDIT-01 | GET `/api/admin/audit-logs` | 管理のみ | **管理** | 501（後続フェーズ） |
| USER-01 | POST `/api/admin/users/{userId}/deactivate` | 管理のみ | **管理** | 実装（204） |
| USER-02 | POST `/api/admin/users/{userId}/activate` | 管理のみ | **管理** | 実装（204） |

対象外（未作成）: KNOW-01〜03、KSRC-01〜03、PDF-02

匿名: `/health/live`、`/health/ready`、`/openapi/v1.json` と `/swagger`（Development のみ）

## CASE-01（本登録案件の検索・一覧）

`GET /api/cases?keyword=&from=&to=&status=&workTypeCode=&prefectureCode=&includeVoided=&page=&pageSize=&sort=`

すべて省略できます。空の値は指定なしと同じです。対象は本登録済みで論理削除されていない案件です。

| パラメータ | 内容 |
|---|---|
| `keyword` | 部分一致（100 文字以内）。案件番号、顧客名、子報告書の報告書番号・機械名・製造番号のいずれか |
| `from` / `to` | `yyyy-MM-dd`（JST）。子報告書の**本登録日時**が対象。片方だけでも指定できる。`to` はその日の終わりまで |
| `status` | 子報告書の状態。`Registered` / `Voided`（`Voided` は `includeVoided=true` が必要） |
| `workTypeCode` | 子報告書の作業区分（無効化された区分も指定できる） |
| `prefectureCode` | 案件の都道府県コード |
| `includeVoided` | 既定 `false`。無効化された子報告書を検索対象に含める（認証済み全員） |
| `page` / `pageSize` | 既定 1 / 20。`pageSize` は 100 まで |
| `sort` | `updatedAt_desc`（既定）、`updatedAt_asc`、`caseNo_desc`、`caseNo_asc`、`customerName_desc`、`customerName_asc`（案件の値） |

- `from` / `to` / `status` / `workTypeCode` は、**同じ 1 件の子報告書**がすべて満たす案件を返す。これらを指定しなければ、子が 0 件の案件も返す
- 応答 200: `items`、`page`、`pageSize`、`totalCount`。`items` は `caseId`、`caseNo`、`customerName`、`prefectureCode`、`reportCount`、`updatedAt`（JST、案件の更新日時）
- `reportCount` は本登録済みの子の件数。`includeVoided=true` でも `Voided` は数えない
- 422: 不正な値（型の誤りを含む）、`from` が `to` より後、`pageSize` の範囲外、未知の `sort`、存在しない都道府県・作業区分コード

## CASE-05（案件の本登録済み子報告書一覧）

`GET /api/cases/{caseId}/reports?includeVoided=&page=&pageSize=&sort=`

- 本登録済みの子だけを返す（下書き・削除済みは含めない）。`includeVoided=true` で `Voided` も返す（認証済み全員）
- `page` / `pageSize` は CASE-01 と同じ。`sort` は `registeredAt_desc`（既定）、`registeredAt_asc`、`reportNo_desc`、`reportNo_asc`
- 応答 200: `items`、`page`、`pageSize`、`totalCount`。`items` は `reportId`、`reportNo`、`status`、`reportVersion`、`workStartDate`、`workEndDate`、`machineName`、`serialNumber`、`registeredAt`、`updatedAt`（日時は JST）。無効化理由と `privateMemo` は含めない
- 403 下書きの案件で作成者・管理者以外 / 404 未存在・論理削除 / 422 不正な値

## REPORT-05（本登録済み報告書の訂正）

```json
{ "expectedRowVersion": "<Base64>", "workDetails": "訂正後の内容", "workTypes": [ { "workTypeCode": "REPAIR" } ] }
```

- 部分更新。指定できる項目は REPORT-03 と同じ。省略した項目は変更せず、`null` か空文字はクリアする。`workTypes` は一覧全体を置き換える
- 訂正後の内容全体が本登録の必須条件を満たさない場合は 422（親の客先情報は対象外）
- 応答 200: `reportId`、`reportNo`（不変）、`status`、`reportVersion`、`updatedAt`（JST）、`rowVersion`
- 400 未知・編集禁止の項目 / 403 作成者・管理者以外 / 404 未存在・論理削除 / 409 `invalid-state`（Draft・Voided）、`concurrency-conflict` / 422 入力・業務検証、`expectedRowVersion` の欠損
- 値が変わらない要求は 200 を返し、`reportVersion`・`rowVersion`・監査ログは変化しない

## REPORT-06（報告書の無効化、管理者のみ）

```json
{ "expectedRowVersion": "<Base64>", "reason": "無効化の理由" }
```

- `reason` は必須（空白のみは不可）、500 文字以内
- `Registered` の報告書を `Voided` にする。`reportNo`・内容・`reportVersion` は変えない。取り消す API はない
- 応答 200: `reportId`、`reportNo`、`status`、`updatedAt`（JST）、`rowVersion`
- 400 未知の項目 / 403 管理者以外 / 404 未存在・論理削除 / 409 `invalid-state`（Draft・Voided）、`concurrency-conflict` / 422 理由・`expectedRowVersion` の不備

## PDF-01（報告書の PDF 出力）

`GET /api/reports/{reportId}/pdf`

- `Registered` は認証済み全員、`Draft` は報告書の作成者と管理者に出力する。`Voided` は出力しない。親の客先情報は出力時点の最新値
- `Draft` には全ページに `DRAFT` の透かしを入れ、番号は「未登録」、版は「下書き」と印字する。未入力の項目は空欄。ファイル名は `DRAFT_内部ID短縮値.pdf`（`reportId` の先頭 8 桁）
- 応答 200: `application/pdf`。`Registered` のファイル名は `R番号_機種名_客先名.pdf`。版（`v1`、`v2` …）と出力日時（JST）を印字する
- 社内メモ（`privateMemo`）と無効化理由は印字しない
- 403 他人の下書き / 404 未存在・論理削除 / 409 `invalid-state`（Voided）
- 出力に成功するたびに監査ログ（`PdfExport`）を記録する。失敗はアプリケーションログに残す

## DRAFT-01（下書き一覧）

`GET /api/drafts?page=`

- 案件と報告書の下書きを 1 つの一覧で返す。本人が作成した分のみ、管理者は全件
- 1 ページ 20 件固定。`page` の既定は 1。更新日時の新しい順
- 応答 200: `items`、`page`、`pageSize`、`totalCount`。`items` は `kind`（`Case` / `Report`）、`caseId`、`reportId`（案件は `null`）、`customerName`（親の値）、`createdBy`（作成者の利用者 ID）、`createdByName`（作成者の表示名）、`updatedAt`（JST）
- 論理削除済み（親が削除された報告書を含む）、`Registered`、`Voided` は含めない
- 422: `page` が 1 未満、または数値でない

## DRAFT-03（子報告書の下書きの削除、管理者のみ）

`DELETE /api/drafts/reports/{reportId}`（本文なし）

- 最終更新（`updatedAt`）から 180 日が経過した `Draft` の報告書を論理削除する。復元する API はない
- 応答 204。監査ログ（`Report` / `Delete`）を同じトランザクションで記録する
- 401 未認証 / 403 管理者以外 / 404 未存在・論理削除済み（親案件の削除を含む） / 409 `invalid-state`（`Registered`、`Voided`、180 日未満）
- エラー応答（ProblemDetails）には `traceId` が入る

## DRAFT-02（案件の下書きの削除、管理者のみ）

`DELETE /api/drafts/cases/{caseId}`（本文なし）

- 最終更新（`updatedAt`）から 180 日が経過し、有効な報告書がない `Draft` の案件を論理削除する。復元する API はない
- 報告書が残っている場合は、先に DRAFT-03 で削除する（子 → 親の順）
- 応答 204。監査ログ（`WorkCase` / `Delete`）を同じトランザクションで記録する
- 401 未認証 / 403 管理者以外 / 404 未存在・論理削除済み / 409 `invalid-state`（`Registered`、180 日未満、有効な報告書がある）

## CASE-06（本登録済み案件の客先情報の訂正）

```json
{ "expectedRowVersion": "<Base64>", "customerName": "訂正後の客先名" }
```

- 部分更新。指定できる項目は CASE-04 と同じ。省略した項目は変更せず、`null` か空文字はクリアする
- 訂正後の内容全体が本登録の必須条件を満たさない場合は 422
- 応答 200: `caseId`、`caseNo`（不変）、`status`、`updatedAt`（JST）、`rowVersion`
- 400 未知・編集禁止の項目 / 403 作成者・管理者以外 / 404 未存在・論理削除 / 409 `invalid-state`（Draft）、`concurrency-conflict` / 422 入力・業務検証、`expectedRowVersion` の欠損
- 値が変わらない要求は 200 を返し、`rowVersion` と監査ログは変化しない
- 子報告書の `reportVersion` は変えない。以後の PDF は訂正後の客先情報で出力する

## USER-01（利用者の無効化、管理者のみ）

`POST /api/admin/users/{userId}/deactivate`（本文なし）

- 対象の `IsActive` を 0 にする。以後、その利用者の要求はすべて 403 になる。`userId` は Entra ID のオブジェクト ID
- 応答 204。監査ログ（`User` / `Deactivate`）を同じトランザクションで記録する
- 401 未認証 / 403 管理者以外 / 404 一度もアクセスしていない利用者 / 409 `invalid-state`（自分自身、無効化済み）
- 利用者一覧の API はない

## USER-02（無効化した利用者を有効に戻す、管理者のみ）

`POST /api/admin/users/{userId}/activate`（本文なし）

- 対象の `IsActive` を 1 に戻す。以後、その利用者は再びアクセスできる
- 応答 204。監査ログ（`User` / `Activate`）を同じトランザクションで記録する
- 401 未認証 / 403 管理者以外 / 404 一度もアクセスしていない利用者 / 409 `invalid-state`（既に有効）

## 作業区分

| `workTypeCode` | 名称 |
|---|---|
| `REPAIR` | 修理 |
| `ADJUST` | 調整 |
| `INSPECT` | 点検 |
| `DELIVERY` | 納入立会 |
| `OTHER` | その他（`otherText` が必須。100 文字以内） |

- REPORT-01・03・05 の `workTypes` に、未定義または無効な区分を新しく指定すると 422
- `OTHER` の `otherText` が未入力・空白のみの場合は 422（REPORT-01・03・04・05）
- LOOKUP-01 はコードと名称を返す。報告書の取得はコードと `otherText` を返し、PDF は名称を印字する（その他は `その他（内容）`）

