-- 開発・検証専用の仮データ。本番には投入しない。
-- WorkTypeCode の正式な値は未確定のため、DEV_ で始まる仮コードを使う。
-- DEV_OTHER は「その他」の仮コード (正式確定前)。選択時は自由入力 (OtherText) が必須で、
-- 対象コードはアプリの構成 OtherWorkTypeCodes で指定する。正式コード確定時は両方を差し替える。
-- 再実行できる (MERGE)。既存行の IsActive は変更しない。
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

MERGE dbo.WorkTypeMaster WITH (HOLDLOCK) AS target
USING (VALUES
    ('DEV_REPAIR',   N'修理（仮）',     10),
    ('DEV_ADJUST',   N'調整（仮）',     20),
    ('DEV_INSPECT',  N'点検（仮）',     30),
    ('DEV_DELIVERY', N'納入立会（仮）', 40),
    ('DEV_OTHER',    N'その他（仮）',   90)
) AS source (WorkTypeCode, WorkTypeName, SortOrder)
ON target.WorkTypeCode = source.WorkTypeCode
WHEN MATCHED AND (target.WorkTypeName <> source.WorkTypeName OR target.SortOrder <> source.SortOrder) THEN
    UPDATE SET target.WorkTypeName = source.WorkTypeName, target.SortOrder = source.SortOrder
WHEN NOT MATCHED BY TARGET THEN
    INSERT (WorkTypeCode, WorkTypeName, SortOrder, IsActive)
    VALUES (source.WorkTypeCode, source.WorkTypeName, source.SortOrder, 1);

COMMIT TRANSACTION;
