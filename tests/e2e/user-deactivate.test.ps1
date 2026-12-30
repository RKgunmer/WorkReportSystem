# USER-01・02 利用者の無効化と有効化、監査ログとの一括コミット、相互の無効化
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'UserDeactivate' -Server $Server -Port $Port -Body {
  function Deactivate($id, $token) { Call POST "/api/admin/users/$id/deactivate" $token }
  function Activate($id, $token) { Call POST "/api/admin/users/$id/activate" $token }
  function Active($id) { Scalar "SELECT CAST(IsActive AS int) FROM dbo.Users WHERE UserId='$id'" }
  $ownerId = (Api GET '/api/me' $owner).userId
  $otherId = (Api GET '/api/me' $other).userId
  $adminId = (Api GET '/api/me' $admin).userId

  Check 'anonymous' (Deactivate $otherId $null).code 401
  Check 'non-admin' (Deactivate $otherId $owner).code 403
  Check 'non-admin self' (Deactivate $ownerId $owner).code 403
  Check 'missing' (Deactivate ([guid]::NewGuid()) $admin).code 404
  $r = Deactivate $adminId $admin; Check 'self' $r.code 409; Check 'self type' ($r.body -match 'invalid-state') $true
  Check 'no change on refusal' (Scalar "SELECT COUNT(*) FROM dbo.Users WHERE IsActive=0") 0
  Check 'no audit on refusal' (Scalar "SELECT COUNT(*) FROM dbo.AuditLogs WHERE TargetType='User'") 0

  Invoke-Sql "EXEC('CREATE TRIGGER dbo.tr_fail ON dbo.AuditLogs AFTER INSERT AS THROW 50000, ''x'', 1;')"
  Check 'audit failure' (Deactivate $otherId $admin).code 500
  Check 'rolled back' (Active $otherId) 1
  Invoke-Sql "DROP TRIGGER dbo.tr_fail"

  Check 'before' (Status '/api/me' $other) 200
  $r = Deactivate $otherId $admin; Check 'deactivate' $r.code 204; Check 'empty body' $r.body.Length 0
  Check 'inactive' (Active $otherId) 0
  Check 'after' (Status '/api/me' $other) 403
  Check 'others unaffected' (Status '/api/me' $owner) 200
  Check 'again' (Deactivate $otherId $admin).code 409
  Check 'audit' (Scalar "SELECT CONCAT(COUNT(*),'|',MAX(Action),'|',MAX(CONVERT(varchar(36),ActorUserId)),'|',MAX(DetailsJson)) FROM dbo.AuditLogs WHERE TargetType='User' AND TargetId='$otherId'") "1|Deactivate|$($adminId.ToUpper())|{`"changedFields`":[`"isActive`"]}"

  Check 'activate anonymous' (Activate $otherId $null).code 401
  Check 'activate non-admin' (Activate $otherId $owner).code 403
  Check 'activate by inactive self' (Activate $otherId $other).code 403
  Check 'activate missing' (Activate ([guid]::NewGuid()) $admin).code 404
  $r = Activate $ownerId $admin; Check 'activate active' $r.code 409; Check 'activate active type' ($r.body -match 'invalid-state') $true
  Check 'activate self' (Activate $adminId $admin).code 409
  Invoke-Sql "EXEC('CREATE TRIGGER dbo.tr_fail ON dbo.AuditLogs AFTER INSERT AS THROW 50000, ''x'', 1;')"
  Check 'activate audit failure' (Activate $otherId $admin).code 500
  Check 'activate rolled back' (Active $otherId) 0
  Invoke-Sql "DROP TRIGGER dbo.tr_fail"
  Check 'no activate audit on refusal' (Scalar "SELECT COUNT(*) FROM dbo.AuditLogs WHERE Action='Activate'") 0
  $r = Activate $otherId $admin; Check 'activate' $r.code 204; Check 'activate empty body' $r.body.Length 0
  Check 'active again' (Active $otherId) 1
  Check 'access restored' (Status '/api/me' $other) 200
  Check 'activate again' (Activate $otherId $admin).code 409
  Check 'activate audit' (Scalar "SELECT CONCAT(COUNT(*),'|',MAX(TargetType),'|',MAX(CONVERT(varchar(36),ActorUserId)),'|',MAX(DetailsJson)) FROM dbo.AuditLogs WHERE Action='Activate' AND TargetId='$otherId'") "1|User|$($adminId.ToUpper())|{`"changedFields`":[`"isActive`"]}"

  # 管理者どうしが同時に相手を無効化しても、必ず片方だけが成功し、管理者が 1 人残る
  $admin2 = & "$Root\tools\New-LocalJwt.ps1" -Name '管理者2' -Admin
  $admin2Id = (Api GET '/api/me' $admin2).userId
  $bad = 0
  for ($i = 0; $i -lt 50; $i++) {
    $a = Send POST "/api/admin/users/$admin2Id/deactivate" $admin
    $b = Send POST "/api/admin/users/$adminId/deactivate" $admin2
    $codes = @([int]$a.Result.StatusCode, [int]$b.Result.StatusCode) | Sort-Object
    $left = Scalar "SELECT COUNT(*) FROM dbo.Users WHERE UserId IN ('$adminId','$admin2Id') AND IsActive=1"
    if (($codes -join ',') -ne '204,403' -or $left -ne 1) { $bad++; "mutual $($codes -join ',') left=$left" }
    Invoke-Sql "UPDATE dbo.Users SET IsActive=1 WHERE UserId IN ('$adminId','$admin2Id')"
  }
  Check 'mutual deactivation' $bad 0
  Check 'mutual audit' (Scalar "SELECT COUNT(*) FROM dbo.AuditLogs WHERE TargetId IN ('$adminId','$admin2Id') AND Action='Deactivate'") 50
}
