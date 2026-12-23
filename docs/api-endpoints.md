# API エンドポイント一覧

すべて認証とスコープが必須です。「管理」は `Admin` アプリロールです。
「本人」の判定（作成者かどうか）は Service で行います（現時点で実装済みなのは CASE-02・04、REPORT-01〜04）。

| ID | メソッド・URL | 権限（仕様） | 骨格で強制する権限 | 状態 |
|---|---|---|---|---|
| AUTH-01 | GET `/api/me` | 本人 | 認証 | 実装 |
| CASE-01 | GET `/api/cases` | 全員 | 認証 | 501 |
| CASE-02 | GET `/api/cases/{caseId}` | Registered 全員 / Draft 本人・管理 | **認証 + Draft は本人・管理** | 実装 |
| CASE-03 | POST `/api/cases` | 認証済み | 認証 | 実装（201） |
| CASE-04 | PATCH `/api/cases/{caseId}/draft` | 本人・管理 | **認証 + 本人・管理** | 実装 |
| CASE-05 | GET `/api/cases/{caseId}/reports` | 全員 | 認証 | 501 |
| CASE-06 | PATCH `/api/cases/{caseId}` | 本人・管理 | 認証 | 501 |
| REPORT-01 | POST `/api/cases/{caseId}/reports` | 他者の登録済み親にも追加可 | **認証 + Draft 親は本人・管理** | 実装（201） |
| REPORT-02 | GET `/api/reports/{reportId}` | Registered 全員 / Draft 本人・管理 | **認証 + Draft は本人・管理** | 実装 |
| REPORT-03 | PATCH `/api/reports/{reportId}/draft` | 本人・管理 | **認証 + 本人・管理** | 実装 |
| REPORT-04 | POST `/api/reports/{reportId}/register` | 本人・管理 | **認証 + 本人・管理** | 実装 |
| REPORT-05 | PATCH `/api/reports/{reportId}` | 本人・管理 | 認証 | 501 |
| REPORT-06 | POST `/api/reports/{reportId}/void` | 管理のみ | **管理** | 501 |
| DRAFT-01 | GET `/api/drafts` | 本人分 / 管理は全件 | 認証 | 501 |
| DRAFT-02 | DELETE `/api/drafts/cases/{caseId}` | 管理のみ | **管理** | 501 |
| DRAFT-03 | DELETE `/api/drafts/reports/{reportId}` | 管理のみ | **管理** | 501 |
| PDF-01 | GET `/api/reports/{reportId}/pdf` | Registered 全員 / Draft 本人・管理 | 認証 | 501 |
| LOOKUP-01 | GET `/api/lookups/work-types` | 認証済み | 認証 | 実装 |
| LOOKUP-02 | GET `/api/lookups/control-box-types` | 認証済み | 認証 | 実装 |
| AUDIT-01 | GET `/api/admin/audit-logs` | 管理のみ | **管理** | 501 |

対象外（未作成）: KNOW-01〜03、KSRC-01〜03、PDF-02

匿名: `/health/live`、`/health/ready`、`/openapi/v1.json` と `/swagger`（Development のみ）
