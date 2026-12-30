# 最小権限の DB ユーザー（role.app.sql）で全 API が動くことと、不要な操作ができないこと
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'LeastPrivilege' -Server $Server -Port $Port -LeastPrivilege -Body {
  # --- すべての API を 1 回ずつ成功させる
  Check 'ready' (Status '/health/ready' $null) 200
  Check 'AUTH-01' (Req GET '/api/me' $owner).code 200
  $otherId = (Req GET '/api/me' $other).json.userId
  Check 'LOOKUP-01' (Req GET '/api/lookups/work-types' $owner).code 200
  Check 'LOOKUP-02' (Req GET '/api/lookups/control-box-types' $owner).code 200

  $c = Req POST '/api/cases' $owner @{ customerName='途中' }; Check 'CASE-03' $c.code 201
  $url = "/api/cases/$($c.json.caseId)"
  $u = Req PATCH "$url/draft" $owner ($full + @{ expectedRowVersion=$c.json.rowVersion }); Check 'CASE-04' $u.code 200
  Check 'CASE-02' (Req GET $url $owner).code 200

  $r = Req POST "$url/reports" $owner $rep; Check 'REPORT-01' $r.code 201
  $rurl = "/api/reports/$($r.json.reportId)"
  # 作業区分の行の追加・更新・削除をすべて通す
  $u1 = Req PATCH "$rurl/draft" $owner @{ expectedRowVersion=$r.json.rowVersion; workTypes=@(@{workTypeCode='OTHER'; otherText='a'}, @{workTypeCode='ADJUST'}) }; Check 'REPORT-03 add/remove' $u1.code 200
  $u2 = Req PATCH "$rurl/draft" $owner @{ expectedRowVersion=$u1.json.rowVersion; workTypes=@(@{workTypeCode='OTHER'; otherText='b'}) }; Check 'REPORT-03 update' $u2.code 200
  Check 'REPORT-02' (Req GET $rurl $owner).code 200
  Check 'DRAFT-01' (Req GET '/api/drafts' $owner).code 200
  Check 'PDF-01 draft' (Status "$rurl/pdf" $owner) 200
  $g = Req POST "$rurl/register" $owner @{ expectedRowVersion=$u2.json.rowVersion; expectedCaseRowVersion=$u.json.rowVersion }; Check 'REPORT-04' $g.code 200
  $k = Req PATCH $rurl $owner @{ expectedRowVersion=$g.json.reportRowVersion; workDetails='訂正' }; Check 'REPORT-05' $k.code 200
  Check 'CASE-06' (Req PATCH $url $owner @{ expectedRowVersion=$g.json.caseRowVersion; customerName='訂正' }).code 200
  Check 'CASE-01' (Req GET '/api/cases?keyword=M&workTypeCode=OTHER&from=2000-01-01' $owner).json.totalCount 1
  Check 'CASE-05' (Req GET "$url/reports?includeVoided=true" $owner).json.totalCount 1
  Check 'PDF-01' (Status "$rurl/pdf" $owner) 200
  Check 'REPORT-06' (Req POST "$rurl/void" $admin @{ expectedRowVersion=$k.json.rowVersion; reason='x' }).code 200

  $dc = (Req POST '/api/cases' $owner $full).json
  $dr = (Req POST "/api/cases/$($dc.caseId)/reports" $owner $rep).json
  Invoke-Sql "UPDATE dbo.WorkCases SET UpdatedAt=DATEADD(day,-181,SYSUTCDATETIME()) WHERE CaseId='$($dc.caseId)'; UPDATE dbo.Reports SET UpdatedAt=DATEADD(day,-181,SYSUTCDATETIME()) WHERE ReportId='$($dr.reportId)'"
  Check 'DRAFT-03' (Req DELETE "/api/drafts/reports/$($dr.reportId)" $admin).code 204
  Check 'DRAFT-02' (Req DELETE "/api/drafts/cases/$($dc.caseId)" $admin).code 204
  Check 'USER-01' (Req POST "/api/admin/users/$otherId/deactivate" $admin).code 204
  Check 'USER-02' (Req POST "/api/admin/users/$otherId/activate" $admin).code 204
  Check 'AUDIT-01' (Req GET '/api/admin/audit-logs' $admin).code 501

  # --- 権限の一覧が意図した内容と一致する（後から広がった場合に気付けるようにする）
  $expected = @(
    'AuditLogs.*:INSERT', 'AuditLogs.AuditId:SELECT', 'PrefectureMaster.*:SELECT',
    'Reports.*:INSERT', 'Reports.*:SELECT', 'Reports.*:UPDATE',
    'ReportSequences.*:INSERT', 'ReportSequences.*:SELECT', 'ReportSequences.*:UPDATE',
    'ReportWorkTypes.*:DELETE', 'ReportWorkTypes.*:INSERT', 'ReportWorkTypes.*:SELECT', 'ReportWorkTypes.*:UPDATE',
    'Users.*:INSERT', 'Users.*:SELECT', 'Users.IsActive:UPDATE',
    'WorkCases.*:INSERT', 'WorkCases.*:SELECT', 'WorkCases.*:UPDATE', 'WorkTypeMaster.*:SELECT') | Sort-Object
  $granted = Invoke-Sql "SELECT CONCAT(OBJECT_NAME(p.major_id) COLLATE DATABASE_DEFAULT,'.',ISNULL(c.name COLLATE DATABASE_DEFAULT,'*'),':',p.permission_name COLLATE DATABASE_DEFAULT) FROM sys.database_permissions p LEFT JOIN sys.columns c ON p.minor_id > 0 AND c.object_id=p.major_id AND c.column_id=p.minor_id WHERE p.grantee_principal_id=DATABASE_PRINCIPAL_ID('workreport_app')" | Sort-Object
  Check 'granted permissions' ($granted -join ' ') ($expected -join ' ')

  # --- 不要な操作は権限エラー（229 / 230 / 262 / 1088）になる
  $denied = [ordered]@{
    'delete case'          = 'DELETE dbo.WorkCases'
    'delete report'        = 'DELETE dbo.Reports'
    'delete user'          = 'DELETE dbo.Users'
    'rename user'          = "UPDATE dbo.Users SET DisplayName=N'x'"
    'read audit'           = 'SELECT DetailsJson FROM dbo.AuditLogs'
    'update audit'         = "UPDATE dbo.AuditLogs SET Action='x'"
    'delete audit'         = 'DELETE dbo.AuditLogs'
    'update work type'     = 'UPDATE dbo.WorkTypeMaster SET IsActive=0'
    'insert prefecture'    = "INSERT dbo.PrefectureMaster VALUES ('99', N'x')"
    'read photos'          = 'SELECT * FROM dbo.Photos'
    'read knowledge'       = 'SELECT * FROM dbo.Knowledge'
    'create table'         = 'CREATE TABLE dbo.x (i int)'
    'alter table'          = 'ALTER TABLE dbo.Reports ADD x int NULL'
    'truncate'             = 'TRUNCATE TABLE dbo.ReportWorkTypes'
  }
  foreach ($name in $denied.Keys) {
    $text = sqlcmd -S $srv -E -C -b -I -d $db -Q "EXECUTE AS USER='$dbUser'; $($denied[$name])" | Out-String
    Check "denied $name" ($text -match '\b(229|230|262|1088)\b') $true
  }

  # --- user.app.sql。ログインの作成はサーバー全体に影響するため、確認後に必ず取り消す
  $wrapper = Join-Path $Out 'user-check.sql'
  $script = "BEGIN TRANSACTION;`r`nGO`r`n:r `"$Root\user.app.sql`"`r`n:r `"$Root\user.app.sql`"`r`n" +
    "SELECT CONCAT('members=', COUNT(*)) FROM sys.database_role_members m WHERE m.role_principal_id=DATABASE_PRINCIPAL_ID('workreport_app') AND m.member_principal_id=(SELECT principal_id FROM sys.database_principals WHERE sid=SUSER_SID(N'`$(AppLogin)'));`r`nGO`r`nROLLBACK TRANSACTION;`r`nGO`r`n"
  [IO.File]::WriteAllText($wrapper, $script, (New-Object Text.UTF8Encoding $true))
  function Add-AppUser($login, $file) {
    $env:AppLogin = $login
    try { sqlcmd -S $srv -E -C -b -I -f 65001 -d $db -h -1 -W -i $file | Out-String } finally { Remove-Item Env:AppLogin }
  }
  $before = Scalar "SELECT COUNT(*) FROM sys.server_principals"
  $text = Add-AppUser 'NT AUTHORITY\LOCAL SERVICE' $wrapper
  Check 'user script twice' ($text -match 'members=1') $true
  Check 'login rolled back' (Scalar "SELECT COUNT(*) FROM sys.server_principals") $before
  $text = Add-AppUser 'no_such_login' "$Root\user.app.sql"
  Check 'unknown sql login refused' ($text -match '50002') $true
  $env:AppIdentity = 'x'
  $text = sqlcmd -S $srv -E -C -b -I -f 65001 -d $db -i "$Root\user.azure.sql" | Out-String; Remove-Item Env:AppIdentity
  Check 'azure script refuses sql server' ($text -match '50001') $true
  $me = Scalar 'SELECT SUSER_SNAME()'
  $text = Add-AppUser $me "$Root\user.app.sql"
  Check 'sysadmin refused' ($text -match '50003') $true
  sqlcmd -S $srv -E -C -b -I -f 65001 -d $db -i "$Root\role.app.sql" | Out-Null; Check 'role script again' $LASTEXITCODE 0

  # --- 対照: 権限を 1 つ外すと API が失敗する（API が本当に制限付きユーザーで動いていることの確認）
  Invoke-Sql "DENY INSERT ON dbo.AuditLogs TO [$dbUser]"
  Check 'control' (Req POST '/api/cases' $owner $full).code 500
}
