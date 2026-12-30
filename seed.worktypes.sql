-- 作業区分マスタ（確定 5 区分）。開発・本番の共通。
-- OTHER は「その他」。選択時は自由記述 (OtherText) が必須で、対象コードはアプリの構成 OtherWorkTypeCodes で指定する。
-- 再実行できる (MERGE)。登録済みの区分の IsActive は変更しない。
-- 以前の開発用仮コード (DEV_) が残っている場合は、新規に選べないように無効化する（参照があるため削除しない）。
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

MERGE dbo.WorkTypeMaster WITH (HOLDLOCK) AS target
USING (VALUES
    ('REPAIR',   N'修理',     10),
    ('ADJUST',   N'調整',     20),
    ('INSPECT',  N'点検',     30),
    ('DELIVERY', N'納入立会', 40),
    ('OTHER',    N'その他',   90)
) AS source (WorkTypeCode, WorkTypeName, SortOrder)
ON target.WorkTypeCode = source.WorkTypeCode
WHEN MATCHED AND (target.WorkTypeName <> source.WorkTypeName OR target.SortOrder <> source.SortOrder) THEN
    UPDATE SET target.WorkTypeName = source.WorkTypeName, target.SortOrder = source.SortOrder
WHEN NOT MATCHED BY TARGET THEN
    INSERT (WorkTypeCode, WorkTypeName, SortOrder, IsActive)
    VALUES (source.WorkTypeCode, source.WorkTypeName, source.SortOrder, 1);

UPDATE dbo.WorkTypeMaster SET IsActive = 0
WHERE WorkTypeCode IN ('DEV_REPAIR', 'DEV_ADJUST', 'DEV_INSPECT', 'DEV_DELIVERY', 'DEV_OTHER') AND IsActive = 1;

COMMIT TRANSACTION;
