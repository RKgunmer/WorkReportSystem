-- リストア後、利用を再開する前に、採番を「発行済みの最後の番号」まで進める。
-- 復元した時点より後に発行した番号は、客先に渡した PDF に残っている。進めないと同じ番号をもう一度発行してしまう。
-- 直接更新の禁止の例外。手順と承認は docs/operations.md に従う。
--
-- 環境変数で指定する（sqlcmd が変数として読む）。
--   SequenceKey: CASE-YYYY または R-YYYY    LastNumber: 発行済みの最後の番号
-- 番号を戻す操作はできない。現在の値以下を指定した場合は何も変えない。
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
DECLARE @key varchar(20) = '$(SequenceKey)';
DECLARE @text varchar(20) = '$(LastNumber)';
DECLARE @number int = TRY_CONVERT(int, @text);

IF @key NOT LIKE 'CASE-[0-9][0-9][0-9][0-9]' AND @key NOT LIKE 'R-[0-9][0-9][0-9][0-9]'
    THROW 50001, N'SequenceKey は CASE-YYYY か R-YYYY で指定してください。', 1;
IF @number IS NULL OR @number NOT BETWEEN 1 AND 99999
    THROW 50002, N'LastNumber は 1 から 99999 で指定してください。', 1;

BEGIN TRANSACTION;
DECLARE @before int =
    (SELECT LastNumber FROM dbo.ReportSequences WITH (UPDLOCK, SERIALIZABLE) WHERE SequenceKey = @key);
IF @before IS NULL
    INSERT dbo.ReportSequences (SequenceKey, LastNumber) VALUES (@key, @number);
ELSE IF @before < @number
    UPDATE dbo.ReportSequences SET LastNumber = @number WHERE SequenceKey = @key;
COMMIT TRANSACTION;

-- 作業記録に残す。
SELECT CONCAT(@key, ': ', ISNULL(CONVERT(varchar(10), @before), '(none)'), ' -> ',
    (SELECT LastNumber FROM dbo.ReportSequences WHERE SequenceKey = @key));
GO
