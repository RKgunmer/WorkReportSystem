SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

-- ※ テーブル名・列名・IsActive等の有無は DDL v4 に合わせて調整してください
MERGE dbo.PrefectureMaster AS target
USING (VALUES
    (N'01', N'北海道'),
    (N'02', N'青森県'),
    (N'03', N'岩手県'),
    (N'04', N'宮城県'),
    (N'05', N'秋田県'),
    (N'06', N'山形県'),
    (N'07', N'福島県'),
    (N'08', N'茨城県'),
    (N'09', N'栃木県'),
    (N'10', N'群馬県'),
    (N'11', N'埼玉県'),
    (N'12', N'千葉県'),
    (N'13', N'東京都'),
    (N'14', N'神奈川県'),
    (N'15', N'新潟県'),
    (N'16', N'富山県'),
    (N'17', N'石川県'),
    (N'18', N'福井県'),
    (N'19', N'山梨県'),
    (N'20', N'長野県'),
    (N'21', N'岐阜県'),
    (N'22', N'静岡県'),
    (N'23', N'愛知県'),
    (N'24', N'三重県'),
    (N'25', N'滋賀県'),
    (N'26', N'京都府'),
    (N'27', N'大阪府'),
    (N'28', N'兵庫県'),
    (N'29', N'奈良県'),
    (N'30', N'和歌山県'),
    (N'31', N'鳥取県'),
    (N'32', N'島根県'),
    (N'33', N'岡山県'),
    (N'34', N'広島県'),
    (N'35', N'山口県'),
    (N'36', N'徳島県'),
    (N'37', N'香川県'),
    (N'38', N'愛媛県'),
    (N'39', N'高知県'),
    (N'40', N'福岡県'),
    (N'41', N'佐賀県'),
    (N'42', N'長崎県'),
    (N'43', N'熊本県'),
    (N'44', N'大分県'),
    (N'45', N'宮崎県'),
    (N'46', N'鹿児島県'),
    (N'47', N'沖縄県')
) AS source (PrefectureCode, PrefectureName)
ON target.PrefectureCode = source.PrefectureCode
WHEN MATCHED AND target.PrefectureName <> source.PrefectureName THEN
    UPDATE SET target.PrefectureName = source.PrefectureName
WHEN NOT MATCHED BY TARGET THEN
    INSERT (PrefectureCode, PrefectureName)
    VALUES (source.PrefectureCode, source.PrefectureName);

COMMIT TRANSACTION;