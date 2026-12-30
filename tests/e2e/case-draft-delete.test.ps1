# DRAFT-02 案件の下書き削除と、子の追加との競合
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'CaseDraftDelete' -Server $Server -Port $Port -Body {
  function Remove-Case($id, $token) { Call DELETE "/api/drafts/cases/$id" $token }
  function AgeCase($id, $days = 181) { Invoke-Sql "UPDATE dbo.WorkCases SET UpdatedAt=DATEADD(minute,-1,DATEADD(day,-$days,SYSUTCDATETIME())) WHERE CaseId='$id'" }
  function NewCase() { $c = Api POST '/api/cases' $owner @{ customerName='c' }; AgeCase $c.caseId; $c.caseId }
  $json = '{"machineName":"race","workTypes":[{"workTypeCode":"REPAIR"}]}'
  function Race-Blocked() {
    $id = NewCase
    # 初回の JIT や利用者登録の時間が混ざらないように、先に 1 回ずつ実行しておく。
    $warm = NewCase
    $null = (Send 'POST' "/api/cases/$warm/reports" $owner $json).Result
    $null = (Send 'DELETE' "/api/drafts/cases/$warm" $admin $null).Result
    # テーブル排他ロックで、REPORT-01 を親の確認の後（作業区分の照合）で止める。
    $lock = Start-Process sqlcmd -PassThru -WindowStyle Hidden -ArgumentList "-S $srv -E -C -b -I -d $db -Q `"BEGIN TRAN; SELECT COUNT(*) FROM dbo.WorkTypeMaster WITH (TABLOCKX, HOLDLOCK); WAITFOR DELAY '00:00:08'; COMMIT`""
    Start-Sleep -Milliseconds 2000
    $post = Send 'POST' "/api/cases/$id/reports" $owner $json
    Start-Sleep -Milliseconds 1500
    $postBlocked = -not $post.IsCompleted
    $del = Send 'DELETE' "/api/drafts/cases/$id" $admin $null
    Start-Sleep -Milliseconds 1500
    $deleteWaited = -not $del.IsCompleted
    $lock.WaitForExit()
    $result = "post=$([int]$post.Result.StatusCode) delete=$([int]$del.Result.StatusCode) postBlocked=$postBlocked deleteWaited=$deleteWaited"
    $orphan = Scalar "SELECT COUNT(*) FROM dbo.WorkCases c JOIN dbo.Reports r ON r.CaseId=c.CaseId WHERE c.CaseId='$id' AND c.IsDeleted=1 AND r.IsDeleted=0"
    "$result orphan=$orphan"
  }

  $id = NewCase
  Check 'anonymous' (Remove-Case $id $null).code 401
  Check 'non-admin creator' (Remove-Case $id $owner).code 403
  Check 'non-admin other' (Remove-Case $id $other).code 403
  Check 'missing' (Remove-Case ([guid]::NewGuid()) $admin).code 404
  AgeCase $id 179
  Check '179 days' (Remove-Case $id $admin).code 409
  AgeCase $id 180
  $r = Remove-Case $id $admin; Check 'exactly 180' $r.code 204; Check 'empty' $r.body.Length 0
  $adminId = (Api GET '/api/me' $admin).userId.ToUpper()
  Check 'columns' (Scalar "SELECT CONCAT(CAST(IsDeleted AS int),'|',DeletedBy,'|',CASE WHEN DeletedAt IS NULL THEN 0 ELSE 1 END,'|',Status) FROM dbo.WorkCases WHERE CaseId='$id'") "1|$adminId|1|Draft"
  Check 'audit' (Scalar "SELECT CONCAT(TargetType,'|',Action,'|',ActorUserId,'|',DetailsJson) FROM dbo.AuditLogs WHERE TargetId='$id' AND Action='Delete'") "WorkCase|Delete|$adminId|{`"changedFields`":[`"isDeleted`",`"deletedAt`",`"deletedBy`"]}"
  Check 'again' (Remove-Case $id $admin).code 404
  Check 'get after' (Status "/api/cases/$id" $admin) 404
  Check 'add child after delete' ([int](Send 'POST' "/api/cases/$id/reports" $owner $json).Result.StatusCode) 404

  $id = NewCase
  $child = Api POST "/api/cases/$id/reports" $owner @{ machineName='x' }
  $r = Remove-Case $id $admin; Check 'active child' $r.code 409; Check 'traceId' ($r.body -match '"traceId"') $true
  Invoke-Sql "UPDATE dbo.Reports SET UpdatedAt=DATEADD(day,-181,SYSUTCDATETIME()) WHERE ReportId='$($child.reportId)'"
  Check 'delete child' (Call DELETE "/api/drafts/reports/$($child.reportId)" $admin).code 204
  Check 'after child deleted' (Remove-Case $id $admin).code 204

  $full = @{ customerName='客先'; customerContactName='担当'; postalCode='100-0001'; prefectureCode='13'; cityAddress='住所' }
  $rep = @{ workStartDate='2026-12-20'; workEndDate='2026-12-21'; machineName='M'; serialNumber='S'; manufactureYearMonth='2020-04'; controlBoxType='Standard'; controlBoxModel='CB'; workConditions='c'; requestDetails='r'; workDetails='w'; symptom='s'; cause='c'; actionTaken='a'; followUp='f'; workTypes=@(@{workTypeCode='REPAIR'}) }
  $case = Api POST '/api/cases' $owner $full
  $x = Api POST "/api/cases/$($case.caseId)/reports" $owner $rep
  $null = Api POST "/api/reports/$($x.reportId)/register" $owner @{ expectedRowVersion=$x.rowVersion; expectedCaseRowVersion=$case.rowVersion }
  AgeCase $case.caseId
  Check 'registered' (Remove-Case $case.caseId $admin).code 409
  Check 'child of registered parent' ([int](Send 'POST' "/api/cases/$($case.caseId)/reports" $other $json).Result.StatusCode) 201
  $mine = NewCase
  Check 'other user on draft parent' ([int](Send 'POST' "/api/cases/$mine/reports" $other $json).Result.StatusCode) 403
  Check 'missing parent' ([int](Send 'POST' "/api/cases/$([guid]::NewGuid())/reports" $owner $json).Result.StatusCode) 404
  Check 'bad work type' ([int](Send 'POST' "/api/cases/$mine/reports" $owner '{"workTypes":[{"workTypeCode":"NOPE"}]}').Result.StatusCode) 422

  $id = NewCase
  Invoke-Sql "EXEC('CREATE TRIGGER dbo.tr_fail ON dbo.AuditLogs AFTER INSERT AS THROW 50000, ''x'', 1;')"
  Check 'audit failure' (Remove-Case $id $admin).code 500
  Check 'rolled back' (Scalar "SELECT CAST(IsDeleted AS int) FROM dbo.WorkCases WHERE CaseId='$id'") 0
  Invoke-Sql "DROP TRIGGER dbo.tr_fail"

  Check 'blocked race' (Race-Blocked) 'post=201 delete=409 postBlocked=True deleteWaited=True orphan=0'

  $pairs = @{}
  1..200 | % {
    $id = NewCase
    if ($_ % 2) { $p = Send 'POST' "/api/cases/$id/reports" $owner $json; $d = Send 'DELETE' "/api/drafts/cases/$id" $admin $null }
    else { $d = Send 'DELETE' "/api/drafts/cases/$id" $admin $null; $p = Send 'POST' "/api/cases/$id/reports" $owner $json }
    $k = "post=$([int]$p.Result.StatusCode) delete=$([int]$d.Result.StatusCode)"; $pairs[$k] = 1 + $pairs[$k]
  }
  $pairs.GetEnumerator() | % { "parallel $($_.Key) : $($_.Value)" }
  Check 'only valid pairs' (@($pairs.Keys | ? { $_ -notin 'post=201 delete=409','post=404 delete=204' }).Count) 0
  Check 'no orphan' (Scalar "SELECT COUNT(*) FROM dbo.WorkCases c JOIN dbo.Reports r ON r.CaseId=c.CaseId WHERE c.IsDeleted=1 AND r.IsDeleted=0") 0
}
