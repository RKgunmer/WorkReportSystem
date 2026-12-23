-- DDL v4 への追加差分（案B）: 報告書の無効化理由 (REPORT-06)。
-- DDLv4.sql の適用後に実行する。新規 DB と稼働中の DB で共通。何度実行してもよい。
-- 既存の行は変更しない（列は NULL 許可で、既存の無効化済み報告書の理由は NULL のまま）。
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
IF OBJECT_ID(N'dbo.Reports', N'U') IS NULL
    THROW 50001, N'dbo.Reports がありません。先に DDLv4.sql を適用してください。', 1;

IF COL_LENGTH(N'dbo.Reports', N'VoidReason') IS NULL
    ALTER TABLE dbo.[Reports] ADD [VoidReason] nvarchar(500) NULL;
ELSE IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.Reports') AND name = N'VoidReason'
      AND system_type_id = TYPE_ID(N'nvarchar') AND max_length = 1000 AND is_nullable = 1)
    THROW 50002, N'Reports.VoidReason が想定と異なる定義で存在します。内容を確認してください。', 1;
GO
