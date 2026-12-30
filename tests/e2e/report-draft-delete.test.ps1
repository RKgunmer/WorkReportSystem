# DRAFT-03 報告書の下書き削除
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'ReportDraftDelete' -Server $Server -Port $Port -Body {
  function Remove-Draft($id, $token) { Call DELETE "/api/drafts/reports/$id" $token }
  function Scalar($q) { "$(Invoke-Sql $q)".Trim() }
  function Age($id, $days) { Invoke-Sql "UPDATE dbo.Reports SET UpdatedAt=DATEADD(minute,-1,DATEADD(day,-$days,SYSUTCDATETIME())) WHERE ReportId='$id'" }
  $full = @{ customerName='客先'; customerContactName='担当'; postalCode='100-0001'; prefectureCode='13'; cityAddress='住所' }
  $rep = @{ workStartDate='2026-12-20'; workEndDate='2026-12-21'; machineName='M'; serialNumber='S'; manufactureYearMonth='2020-04'; controlBoxType='Standard'; controlBoxModel='CB'; workConditions='c'; requestDetails='r'; workDetails='w'; symptom='s'; cause='c'; actionTaken='a'; followUp='f'; privateMemo='SECRET-MEMO'; workTypes=@(@{workTypeCode='REPAIR'}) }
  $case = Api POST '/api/cases' $owner $full
  $first = Api POST "/api/cases/$($case.caseId)/reports" $owner $rep
  $reg = Api POST "/api/reports/$($first.reportId)/register" $owner @{ expectedRowVersion=$first.rowVersion; expectedCaseRowVersion=$case.rowVersion }
  $v = Api POST "/api/cases/$($case.caseId)/reports" $owner $rep
  $vr = Api POST "/api/reports/$($v.reportId)/register" $owner @{ expectedRowVersion=$v.rowVersion }
  $null = Api POST "/api/reports/$($v.reportId)/void" $admin @{ expectedRowVersion=$vr.reportRowVersion; reason='x' }
  $d = Api POST "/api/cases/$($case.caseId)/reports" $owner $rep
  $young = Api POST "/api/cases/$($case.caseId)/reports" $owner $rep
  $exact = Api POST "/api/cases/$($case.caseId)/reports" $owner $rep
  $rb = Api POST "/api/cases/$($case.caseId)/reports" $owner $rep
  $dcase = Api POST '/api/cases' $owner @{ customerName='削除親' }
  $orphan = Api POST "/api/cases/$($dcase.caseId)/reports" $owner @{ machineName='x' }
  foreach ($x in $first,$v,$d,$exact,$rb,$orphan) { Age $x.reportId 181 }
  Age $exact.reportId 180
  Age $young.reportId 179

  $r = Remove-Draft $d.reportId $null; Check 'anonymous' $r.code 401
  Check 'non-admin other' (Remove-Draft $d.reportId $other).code 403
  $r = Remove-Draft $d.reportId $owner; Check 'non-admin creator' $r.code 403; Check '403 traceId' ($r.body -match '"traceId"') $true
  $r = Remove-Draft ([guid]::NewGuid()) $admin; Check 'missing' $r.code 404; Check '404 traceId' ($r.body -match '"traceId"') $true
  Check 'non-admin missing' (Remove-Draft ([guid]::NewGuid()) $other).code 403
  $r = Remove-Draft $first.reportId $admin; Check 'registered' $r.code 409; Check '409 type' ($r.body -match 'invalid-state') $true; Check '409 traceId' ($r.body -match '"traceId"') $true
  Check 'voided' (Remove-Draft $v.reportId $admin).code 409
  Check '179 days' (Remove-Draft $young.reportId $admin).code 409
  Check 'fresh state unchanged' (Scalar "SELECT CAST(IsDeleted AS int) FROM dbo.Reports WHERE ReportId='$($young.reportId)'") 0
  Check 'no audit on refusal' (Scalar "SELECT COUNT(*) FROM dbo.AuditLogs WHERE Action='Delete'") 0

  $before = Scalar "SELECT CONVERT(varchar(30),UpdatedAt,126) FROM dbo.Reports WHERE ReportId='$($d.reportId)'"
  $r = Remove-Draft $d.reportId $admin; Check 'delete' $r.code 204; Check 'empty body' $r.body.Length 0
  $adminId = (Api GET '/api/me' $admin).userId
  Check 'columns' (Scalar "SELECT CONCAT(CAST(IsDeleted AS int),'|',DeletedBy,'|',CASE WHEN DeletedAt IS NULL THEN 0 ELSE 1 END,'|',Status) FROM dbo.Reports WHERE ReportId='$($d.reportId)'") "1|$($adminId.ToUpper())|1|Draft"
  Check 'updatedAt kept' (Scalar "SELECT CONVERT(varchar(30),UpdatedAt,126) FROM dbo.Reports WHERE ReportId='$($d.reportId)'") $before
  Check 'audit' (Scalar "SELECT CONCAT(TargetType,'|',Action,'|',ActorUserId,'|',DetailsJson) FROM dbo.AuditLogs WHERE TargetId='$($d.reportId)' AND Action='Delete'") "Report|Delete|$($adminId.ToUpper())|{`"changedFields`":[`"isDeleted`",`"deletedAt`",`"deletedBy`"]}"
  Check 'parent untouched' (Scalar "SELECT CAST(IsDeleted AS int) FROM dbo.WorkCases WHERE CaseId='$($case.caseId)'") 0
  Check 'again' (Remove-Draft $d.reportId $admin).code 404
  Check 'get after' (Status "/api/reports/$($d.reportId)" $admin) 404
  Check 'list after' (@((Api GET '/api/drafts' $admin).items | ? { $_.reportId -eq $d.reportId }).Count) 0
  Check 'exactly 180' (Remove-Draft $exact.reportId $admin).code 204

  Invoke-Sql "UPDATE dbo.WorkCases SET IsDeleted=1, DeletedAt=SYSUTCDATETIME(), DeletedBy=CreatedBy WHERE CaseId='$($dcase.caseId)'"
  Check 'parent deleted' (Remove-Draft $orphan.reportId $admin).code 404

  Invoke-Sql "EXEC('CREATE TRIGGER dbo.tr_fail ON dbo.AuditLogs AFTER INSERT AS THROW 50000, ''x'', 1;')"
  $r = Remove-Draft $rb.reportId $admin; Check 'audit failure' $r.code 500; Check '500 traceId' ($r.body -match '"traceId"') $true
  Check 'rolled back' (Scalar "SELECT CAST(IsDeleted AS int) FROM dbo.Reports WHERE ReportId='$($rb.reportId)'") 0
  Invoke-Sql "DROP TRIGGER dbo.tr_fail"
}
