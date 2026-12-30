-- API を動かすアカウントを、role.app.sql で作ったロールに追加する。何度実行してもよい。
-- アカウントは環境変数 AppLogin で指定する（sqlcmd が変数として読む。-v は空白を含む名前を渡しにくい）。
--   Windows アカウント (DOMAIN\name): ログインがなければ作成する。
--   SQL 認証のログイン: パスワードをファイルに残さないため、ここでは作成しない。先に管理者が作成しておく。
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
DECLARE @login sysname = N'$(AppLogin)';
DECLARE @sql nvarchar(max);

IF DATABASE_PRINCIPAL_ID(N'workreport_app') IS NULL
    THROW 50001, N'ロール workreport_app がありません。先に role.app.sql を適用してください。', 1;

IF SUSER_ID(@login) IS NULL
BEGIN
    IF CHARINDEX(N'\', @login) = 0
        THROW 50002, N'ログインがありません。SQL 認証のログインは、先に管理者が作成してください。', 1;
    SET @sql = N'CREATE LOGIN ' + QUOTENAME(@login) + N' FROM WINDOWS;';
    EXEC (@sql);
END;

-- sysadmin は権限の確認を受けないため、ロールで制限できない。
IF IS_SRVROLEMEMBER(N'sysadmin', @login) = 1
    THROW 50003, N'sysadmin のアカウントは、アプリ用に使えません。', 1;

-- 名前ではなく SID で照合する (別名のユーザーに対応付け済みの場合があるため)。
DECLARE @user sysname =
    (SELECT name FROM sys.database_principals WHERE sid = SUSER_SID(@login) AND type IN ('S', 'U', 'G'));
IF @user IS NULL
BEGIN
    SET @sql = N'CREATE USER ' + QUOTENAME(@login) + N' FOR LOGIN ' + QUOTENAME(@login) + N';';
    EXEC (@sql);
    SET @user = @login;
END;

IF @user = N'dbo' OR EXISTS (
    SELECT 1 FROM sys.database_role_members m
    JOIN sys.database_principals r ON r.principal_id = m.role_principal_id
    WHERE m.member_principal_id = DATABASE_PRINCIPAL_ID(@user) AND r.name <> N'workreport_app')
    THROW 50004, N'このアカウントは dbo か、他のデータベースロールのメンバーです。最小権限にするため、先に外してください。', 1;

SET @sql = N'ALTER ROLE [workreport_app] ADD MEMBER ' + QUOTENAME(@user) + N';';
EXEC (@sql);
GO
