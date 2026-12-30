-- Azure SQL Database 用。App Service のマネージド ID を、role.app.sql で作ったロールに追加する。何度実行してもよい。
-- 対象のデータベースに、Microsoft Entra 管理者で接続して実行する（SQL Server では user.app.sql を使う）。
-- 名前は環境変数 AppIdentity で指定する（sqlcmd が変数として読む）。
--   運用スロット: <アプリ名>    ステージングスロット: <アプリ名>/slots/staging
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
DECLARE @name sysname = N'$(AppIdentity)';
DECLARE @sql nvarchar(max);

IF CONVERT(int, SERVERPROPERTY('EngineEdition')) <> 5
    THROW 50001, N'Azure SQL Database ではありません。SQL Server では user.app.sql を使ってください。', 1;
IF DATABASE_PRINCIPAL_ID(N'workreport_app') IS NULL
    THROW 50002, N'ロール workreport_app がありません。先に role.app.sql を適用してください。', 1;

IF DATABASE_PRINCIPAL_ID(@name) IS NULL
BEGIN
    SET @sql = N'CREATE USER ' + QUOTENAME(@name) + N' FROM EXTERNAL PROVIDER;';
    EXEC (@sql);
END;

IF EXISTS (
    SELECT 1 FROM sys.database_role_members m
    JOIN sys.database_principals r ON r.principal_id = m.role_principal_id
    WHERE m.member_principal_id = DATABASE_PRINCIPAL_ID(@name) AND r.name <> N'workreport_app')
    THROW 50003, N'この ID は他のデータベースロールのメンバーです。最小権限にするため、先に外してください。', 1;

SET @sql = N'ALTER ROLE [workreport_app] ADD MEMBER ' + QUOTENAME(@name) + N';';
EXEC (@sql);
GO
