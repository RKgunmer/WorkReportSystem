-- アプリ (API) 用のデータベースロール。API が実行する操作に必要な権限だけを与える。
-- DDLv4.sql と DDLv4.1.void-reason.sql の適用後に、対象のデータベースで実行する。何度実行してもよい。
-- 続けて user.app.sql で、API を動かすアカウントをこのロールに追加する。
--
-- 与えないもの: 業務データの物理削除、スキーマの変更、マスタの更新、監査ログの閲覧・更新・削除、
--               MVP の対象外のテーブル (Photos、Knowledge 系) へのアクセス。
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
IF OBJECT_ID(N'dbo.Reports', N'U') IS NULL
    THROW 50001, N'dbo.Reports がありません。先に DDLv4.sql を適用してください。', 1;

IF DATABASE_PRINCIPAL_ID(N'workreport_app') IS NULL
    CREATE ROLE [workreport_app] AUTHORIZATION [dbo];
GO
BEGIN TRANSACTION;

-- マスタは参照だけ。
GRANT SELECT ON dbo.[WorkTypeMaster]   TO [workreport_app];
GRANT SELECT ON dbo.[PrefectureMaster] TO [workreport_app];

-- 利用者は、初回アクセス時の登録と、有効・無効の切り替えだけ。
GRANT SELECT, INSERT ON dbo.[Users] TO [workreport_app];
GRANT UPDATE ON dbo.[Users] ([IsActive]) TO [workreport_app];

-- 採番。
GRANT SELECT, INSERT, UPDATE ON dbo.[ReportSequences] TO [workreport_app];

-- 案件と報告書の削除は論理削除 (UPDATE) なので、DELETE は不要。
GRANT SELECT, INSERT, UPDATE ON dbo.[WorkCases] TO [workreport_app];
GRANT SELECT, INSERT, UPDATE ON dbo.[Reports]   TO [workreport_app];

-- 作業区分の付け替えでは行を削除する。
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.[ReportWorkTypes] TO [workreport_app];

-- 監査ログは追記だけ。AuditId の SELECT は、EF Core が採番された ID を受け取るために必要。
-- 監査ログ検索 (AUDIT-01) を実装するときは、テーブル全体の SELECT を追加する。
GRANT INSERT ON dbo.[AuditLogs] TO [workreport_app];
GRANT SELECT ON dbo.[AuditLogs] ([AuditId]) TO [workreport_app];

COMMIT TRANSACTION;
GO
