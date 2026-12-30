# REPORT-01〜06 の回帰テスト
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'ReportApi' -Server $Server -Port $Port -Body {
  $ownerId = (Req GET '/api/me' $owner).json.userId
  function Remove-Row($table, $key, $id) { Invoke-Sql "UPDATE dbo.$table SET IsDeleted=1, DeletedAt=SYSUTCDATETIME(), DeletedBy=CreatedBy WHERE $key='$id'" }
  function New-Case { (Req POST '/api/cases' $owner $full).json }
  function New-Draft($caseId, $token = $owner, $body = $rep) { (Req POST "/api/cases/$caseId/reports" $token $body).json }
  function Get-Version($id) { (Req GET "/api/reports/$id" $admin).json.rowVersion }
  function Register($id, $token, $caseVersion) {
    $b = @{ expectedRowVersion=(Get-Version $id) }; if ($caseVersion) { $b.expectedCaseRowVersion = $caseVersion }
    Req POST "/api/reports/$id/register" $token $b
  }
  function Audits($id) { Scalar "SELECT STRING_AGG(CONCAT(Action,':',ISNULL(CONVERT(varchar(9),ReportVersion),'NULL')),',') WITHIN GROUP (ORDER BY AuditId) FROM dbo.AuditLogs WHERE TargetId='$id'" }
  function With($h) { $x = $rep.Clone(); foreach ($k in $h.Keys) { $x[$k] = $h[$k] }; $x }
  $conflict = '409|urn:workreport:concurrency-conflict'; $state = '409|urn:workreport:invalid-state'
  function Kind($r) { "$($r.code)|$($r.json.type)" }

  # ---------- REPORT-01 下書き作成
  $case = New-Case; $url = "/api/cases/$($case.caseId)/reports"
  Check '01 anonymous' (Req POST $url $null $rep).code 401
  Check '01 missing parent' (Req POST "/api/cases/$([guid]::NewGuid())/reports" $owner $rep).code 404
  Check '01 other draft parent' (Req POST $url $other $rep).code 403
  foreach ($x in @(
      @('reportNo', @{ reportNo='R-1' }, 400), @('status', @{ status='Registered' }, 400), @('date format', @{ workStartDate='2026/12/20' }, 400), @('malformed', '{', 400),
      @('work type field', @{ workTypes=@(@{ workTypeCode='REPAIR'; name='x' }) }, 400),
      @('date order', @{ workStartDate='2026-12-22'; workEndDate='2026-12-21' }, 422), @('year month', @{ manufactureYearMonth='2026-13' }, 422),
      @('control box', @{ controlBoxType='standard' }, 422), @('machine 151', @{ machineName=('a' * 151) }, 422),
      @('duplicate type', @{ workTypes=@(@{ workTypeCode='REPAIR' }, @{ workTypeCode='repair' }) }, 422), @('unknown type', @{ workTypes=@(@{ workTypeCode='NOPE' }) }, 422))) {
    Check "01 $($x[0])" (Req POST $url $owner $x[1]).code $x[2]
  }
  Check '01 nothing saved' (Scalar 'SELECT COUNT(*) FROM dbo.Reports') 0
  $r = Req POST $url $owner @{ workStartDate=''; workEndDate=' '; machineName='  ' }
  Check '01 blanks' "$($r.code)|$(Scalar "SELECT COUNT(*) FROM dbo.Reports WHERE ReportId='$($r.json.reportId)' AND WorkStartDate IS NULL AND WorkEndDate IS NULL AND MachineName IS NULL")" '201|1'
  Check '01 same day' (Req POST $url $owner @{ workStartDate='2026-12-20'; workEndDate='2026-12-20' }).code 201
  Check '01 admin' (Req POST $url $admin '{}').code 201
  $r = Req POST $url $owner (With @{ privateMemo='メモ' }); $d = $r.json; $rurl = "/api/reports/$($d.reportId)"
  Check '01 created' "$($r.code)|$($d.status)|$($d.reportNo)|$($d.reportVersion)|$($r.location)" "201|Draft||1|$rurl"
  Check '01 audit' (Audits $d.reportId) 'Create:NULL'
  Check '01 audit has no values' (Scalar "SELECT COUNT(*) FROM dbo.AuditLogs WHERE DetailsJson LIKE N'%メモ%'") 0
  Check '01 parent untouched' (Req GET "/api/cases/$($case.caseId)" $owner).json.rowVersion $case.rowVersion

  # ---------- REPORT-02 取得（下書き）
  Check '02 anonymous' (Req GET $rurl $null).code 401
  $g = Req GET $rurl $owner
  Check '02 values' "$($g.code)|$($g.json.content.workStartDate)|$($g.json.content.machineName)|$($g.json.content.privateMemo)|$($g.json.content.workTypes[0].workTypeCode)|$($g.json.registeredAt)" '200|2026-12-20|M|メモ|REPAIR|'
  Check '02 jst' ($g.body -match '"updatedAt":"[^"]+\+09:00"') $true
  Check '02 other draft' (Req GET $rurl $other).code 403
  Check '02 admin draft' (Req GET $rurl $admin).code 200
  Check '02 missing' (Req GET "/api/reports/$([guid]::NewGuid())" $owner).code 404

  # ---------- REPORT-03 下書き更新
  $v = $d.rowVersion
  Check '03 anonymous' (Req PATCH "$rurl/draft" $null @{ expectedRowVersion=$v }).code 401
  Check '03 other' (Req PATCH "$rurl/draft" $other @{ expectedRowVersion=$v }).code 403
  Check '03 no version' (Req PATCH "$rurl/draft" $owner @{ machineName='x' }).code 422
  Check '03 reportVersion' (Req PATCH "$rurl/draft" $owner @{ expectedRowVersion=$v; reportVersion=5 }).code 400
  Check '03 date order with saved' (Req PATCH "$rurl/draft" $owner @{ expectedRowVersion=$v; workStartDate='2026-12-22' }).code 422
  $u = Req PATCH "$rurl/draft" $owner @{ expectedRowVersion=$v; machineName='N'; serialNumber=$null; workEndDate='' }
  $x = (Req GET $rurl $owner).json.content
  Check '03 partial' "$($u.code)|$($x.machineName)|$($x.serialNumber)|$($x.workEndDate)|$($x.workDetails)|$(@($x.workTypes).Count)" '200|N|||w|1'
  Check '03 stale' (Kind (Req PATCH "$rurl/draft" $owner @{ expectedRowVersion=$v; machineName='z' })) $conflict
  $u = Req PATCH "$rurl/draft" $owner @{ expectedRowVersion=$u.json.rowVersion; workTypes=@(@{ workTypeCode='ADJUST' }, @{ workTypeCode='INSPECT' }) }
  Check '03 replace types' (@((Req GET $rurl $owner).json.content.workTypes | ForEach-Object { $_.workTypeCode }) -join ',') 'ADJUST,INSPECT'
  Invoke-Sql "UPDATE dbo.WorkTypeMaster SET IsActive=0 WHERE WorkTypeCode IN ('ADJUST','DELIVERY')"
  $u = Req PATCH "$rurl/draft" $owner @{ expectedRowVersion=$u.json.rowVersion; workTypes=@(@{ workTypeCode='ADJUST' }) }; Check '03 keep inactive type' $u.code 200
  Check '03 add inactive type' (Req PATCH "$rurl/draft" $owner @{ expectedRowVersion=$u.json.rowVersion; workTypes=@(@{ workTypeCode='DELIVERY' }) }).code 422
  Invoke-Sql 'UPDATE dbo.WorkTypeMaster SET IsActive=1'
  $u = Req PATCH "$rurl/draft" $admin @{ expectedRowVersion=$u.json.rowVersion; workTypes=@() }; Check '03 admin clears types' "$($u.code)|$(Scalar "SELECT COUNT(*) FROM dbo.ReportWorkTypes WHERE ReportId='$($d.reportId)'")" '200|0'
  Check '03 not audited' (Audits $d.reportId) 'Create:NULL'
  $bad = 0; $v = $u.json.rowVersion
  1..10 | ForEach-Object {
    $round = $_
    $tasks = 1..10 | ForEach-Object { Send PATCH "$rurl/draft" $owner (Json @{ expectedRowVersion=$v; machineName="p$round-$_" }) }
    $codes = @($tasks | ForEach-Object { [int]$_.Result.StatusCode })
    if (@($codes -eq 200).Count -ne 1 -or @($codes -eq 409).Count -ne 9) { $bad++; "03 parallel $($codes -join ',')" }
    $v = Get-Version $d.reportId
  }
  Check '03 parallel single winner' $bad 0

  # ---------- REPORT-04 本登録
  $r = Register $d.reportId $owner $case.rowVersion
  $fields = @($r.json.errors.PSObject.Properties.Name | Sort-Object) -join ','
  Check '04 required' "$($r.code)|$fields" '422|serialNumber,workEndDate,workTypes'
  $empty = (Req POST '/api/cases' $owner '{}').json; $ed = New-Draft $empty.caseId
  $r = Register $ed.reportId $owner $empty.rowVersion
  $fields = @($r.json.errors.PSObject.Properties.Name | Sort-Object) -join ','
  Check '04 parent required' "$($r.code)|$fields" '422|cityAddress,customerContactName,customerName,postalCode,prefectureCode'
  Check '04 no number used' (Scalar 'SELECT COUNT(*) FROM dbo.ReportSequences') 0

  $case = New-Case; $d = New-Draft $case.caseId; $rurl = "/api/reports/$($d.reportId)"
  Check '04 anonymous' (Req POST "$rurl/register" $null @{ expectedRowVersion=$d.rowVersion }).code 401
  Check '04 other' (Register $d.reportId $other $case.rowVersion).code 403
  Check '04 no version' (Req POST "$rurl/register" $owner @{ expectedCaseRowVersion=$case.rowVersion }).code 422
  Check '04 no case version' (Register $d.reportId $owner $null).code 422
  Check '04 stale' (Kind (Req POST "$rurl/register" $owner @{ expectedRowVersion='AAAAAAAAAAE='; expectedCaseRowVersion=$case.rowVersion })) $conflict
  Check '04 stale case' (Kind (Register $d.reportId $owner 'AAAAAAAAAAE=')) $conflict
  Check '04 unknown field' (Req POST "$rurl/register" $owner @{ expectedRowVersion=$d.rowVersion; reportNo='R-1' }).code 400
  Check '04 missing' (Req POST "/api/reports/$([guid]::NewGuid())/register" $owner @{ expectedRowVersion=$d.rowVersion }).code 404
  $r = Register $d.reportId $owner $case.rowVersion; $g = $r.json
  # 番号の年は、応答に含まれる JST の本登録日時の年
  $year = [regex]::Match($r.body, '"registeredAt":"(\d{4})').Groups[1].Value
  Check '04 registered' "$($r.code)|$($g.status)|$($g.caseNo)|$($g.reportNo)" "200|Registered|CASE-$year-00001|R-$year-00001"
  Check '04 parent registered' (Scalar "SELECT CONCAT(Status,'|',CaseNo) FROM dbo.WorkCases WHERE CaseId='$($case.caseId)'") "Registered|CASE-$year-00001"
  Check '04 audit' "$(Audits $case.caseId) $(Audits $d.reportId)" 'Create:NULL,Register:NULL Create:NULL,Register:1'
  Check '04 again' (Kind (Register $d.reportId $owner $null)) $state
  Check '03 registered' (Kind (Req PATCH "$rurl/draft" $owner @{ expectedRowVersion=$g.reportRowVersion; machineName='x' })) $state
  Check '02 other registered' (Req GET $rurl $other).code 200

  # 他者が登録済みの案件に追加した報告書。親の作成者でも、子の下書きは操作できない
  $od = New-Draft $case.caseId $other
  Check '02 parent owner' (Req GET "/api/reports/$($od.reportId)" $owner).code 403
  Check '04 parent owner' (Register $od.reportId $owner $null).code 403
  $r = Register $od.reportId $other $null
  Check '04 second child' "$($r.code)|$($r.json.caseNo)|$($r.json.reportNo)" "200|CASE-$year-00001|R-$year-00002"

  # 同時の本登録で番号が重複も欠番もしない（同じ案件の 10 件と、別々の下書き案件の 10 件）
  $jobs = @(1..10 | ForEach-Object { $x = New-Draft $case.caseId; @{ id=$x.reportId; body=@{ expectedRowVersion=$x.rowVersion } } })
  $jobs += @(1..10 | ForEach-Object { $nc = New-Case; $x = New-Draft $nc.caseId; @{ id=$x.reportId; body=@{ expectedRowVersion=$x.rowVersion; expectedCaseRowVersion=$nc.rowVersion } } })
  $tasks = $jobs | ForEach-Object { Send POST "/api/reports/$($_.id)/register" $owner (Json $_.body) }
  Check '04 parallel all succeed' (@($tasks | Where-Object { [int]$_.Result.StatusCode -eq 200 }).Count) 20
  Check '04 parallel report numbers' (Scalar "SELECT CONCAT(COUNT(DISTINCT ReportNo),'|',MAX(ReportNo)) FROM dbo.Reports WHERE ReportNo IS NOT NULL") "22|R-$year-00022"
  Check '04 parallel case numbers' (Scalar "SELECT CONCAT(COUNT(DISTINCT CaseNo),'|',MAX(CaseNo)) FROM dbo.WorkCases WHERE CaseNo IS NOT NULL") "11|CASE-$year-00011"

  # 採番の上限。親の本登録と CASE の採番も取り消される
  Invoke-Sql "UPDATE dbo.ReportSequences SET LastNumber=99999 WHERE SequenceKey='R-$year'"
  $nc = New-Case; $nd = New-Draft $nc.caseId
  Check '04 exhausted' (Kind (Register $nd.reportId $owner $nc.rowVersion)) '409|urn:workreport:sequence-exhausted'
  Check '04 exhausted rolled back' (Scalar "SELECT CONCAT(Status,'|',(SELECT LastNumber FROM dbo.ReportSequences WHERE SequenceKey='CASE-$year')) FROM dbo.WorkCases WHERE CaseId='$($nc.caseId)'") 'Draft|11'
  Invoke-Sql "UPDATE dbo.ReportSequences SET LastNumber=22 WHERE SequenceKey='R-$year'"

  # ---------- REPORT-05 訂正
  $v = $g.reportRowVersion
  Check '05 anonymous' (Req PATCH $rurl $null @{ expectedRowVersion=$v }).code 401
  Check '05 other' (Req PATCH $rurl $other @{ expectedRowVersion=$v; workDetails='x' }).code 403
  Check '05 reportNo' (Req PATCH $rurl $owner @{ expectedRowVersion=$v; reportNo='R-9' }).code 400
  Check '05 required' (Req PATCH $rurl $owner @{ expectedRowVersion=$v; workDetails='' }).code 422
  Check '05 types required' (Req PATCH $rurl $owner @{ expectedRowVersion=$v; workTypes=@() }).code 422
  Check '05 stale' (Kind (Req PATCH $rurl $owner @{ expectedRowVersion='AAAAAAAAAAE='; workDetails='x' })) $conflict
  Check '05 draft' (Kind (Req PATCH "/api/reports/$($nd.reportId)" $owner @{ expectedRowVersion=$nd.rowVersion; workDetails='x' })) $state
  $r = Req PATCH $rurl $owner @{ expectedRowVersion=$v; workDetails='w' }
  Check '05 no change' "$($r.code)|$($r.json.reportVersion)|$($r.json.rowVersion -eq $v)" '200|1|True'
  $r = Req PATCH $rurl $owner @{ expectedRowVersion=$v; workDetails='訂正'; workTypes=@(@{ workTypeCode='INSPECT' }) }
  Check '05 corrected' "$($r.code)|$($r.json.reportNo)|$($r.json.status)|$($r.json.reportVersion)" "200|R-$year-00001|Registered|2"
  $r = Req PATCH $rurl $admin @{ expectedRowVersion=$r.json.rowVersion; cause=$null }
  Check '05 admin' "$($r.code)|$($r.json.reportVersion)" '200|3'
  $x = (Req GET $rurl $other).json
  Check '05 saved' "$($x.content.workDetails)|$($x.content.cause)|$($x.content.workTypes[0].workTypeCode)" '訂正||INSPECT'
  Check '05 audit' (Audits $d.reportId) 'Create:NULL,Register:1,Update:2,Update:3'
  Check '05 audit details' (Scalar "SELECT DetailsJson FROM dbo.AuditLogs WHERE TargetId='$($d.reportId)' AND ReportVersion=2") '{"changedFields":["workDetails","workTypes"]}'

  # ---------- REPORT-06 無効化
  $v = $r.json.rowVersion
  Check '06 anonymous' (Req POST "$rurl/void" $null @{ expectedRowVersion=$v; reason='x' }).code 401
  Check '06 owner' (Req POST "$rurl/void" $owner @{ expectedRowVersion=$v; reason='x' }).code 403
  Check '06 blank reason' (Req POST "$rurl/void" $admin @{ expectedRowVersion=$v; reason=' ' }).code 422
  Check '06 reason 501' (Req POST "$rurl/void" $admin @{ expectedRowVersion=$v; reason=('a' * 501) }).code 422
  Check '06 voidReason' (Req POST "$rurl/void" $admin @{ expectedRowVersion=$v; voidReason='x' }).code 400
  Check '06 stale' (Kind (Req POST "$rurl/void" $admin @{ expectedRowVersion='AAAAAAAAAAE='; reason='x' })) $conflict
  Check '06 draft' (Kind (Req POST "/api/reports/$($nd.reportId)/void" $admin @{ expectedRowVersion=$nd.rowVersion; reason='x' })) $state
  Check '06 missing' (Req POST "/api/reports/$([guid]::NewGuid())/void" $admin @{ expectedRowVersion=$v; reason='x' }).code 404
  $r = Req POST "$rurl/void" $admin @{ expectedRowVersion=$v; reason='無効化の理由' }
  Check '06 voided' "$($r.code)|$($r.json.reportNo)|$($r.json.status)" "200|R-$year-00001|Voided"
  Check '06 saved' (Scalar "SELECT CONCAT(VoidReason,'|',ReportVersion) FROM dbo.Reports WHERE ReportId='$($d.reportId)'") '無効化の理由|3'
  Check '06 audit' (Scalar "SELECT CONCAT(ReportVersion,'|',DetailsJson) FROM dbo.AuditLogs WHERE TargetId='$($d.reportId)' AND Action='Void'") '3|{"changedFields":["status","voidReason"]}'
  $x = Req GET $rurl $other
  Check '02 voided other' "$($x.code)|$($x.json.status)|$($x.body -match '無効化の理由')" '200|Voided|False'
  $v = $r.json.rowVersion
  Check '06 again' (Kind (Req POST "$rurl/void" $admin @{ expectedRowVersion=$v; reason='x' })) $state
  Check '05 voided' (Kind (Req PATCH $rurl $owner @{ expectedRowVersion=$v; workDetails='x' })) $state
  Check '06 parent stays' (Scalar "SELECT Status FROM dbo.WorkCases WHERE CaseId='$($case.caseId)'") 'Registered'

  # 訂正と無効化を同じ rowVersion で同時に送ると、必ず片方だけが成功する
  $bad = 0
  foreach ($job in $jobs) {
    $v = Get-Version $job.id
    $a = Send PATCH "/api/reports/$($job.id)" $owner (Json @{ expectedRowVersion=$v; workDetails='race' })
    $b = Send POST "/api/reports/$($job.id)/void" $admin (Json @{ expectedRowVersion=$v; reason='race' })
    $codes = @([int]$a.Result.StatusCode, [int]$b.Result.StatusCode) | Sort-Object
    if (($codes -join ',') -ne '200,409') { $bad++; "race $($codes -join ',')" }
  }
  Check '05/06 race' $bad 0

  # ---------- 論理削除済み（子、または親）はどの操作も 404
  $x1 = New-Draft $nc.caseId; Remove-Row Reports ReportId $x1.reportId
  $pc = New-Case; $x2 = New-Draft $pc.caseId; Remove-Row WorkCases CaseId $pc.caseId
  foreach ($x in @(@('child', $x1), @('parent', $x2))) {
    $u = "/api/reports/$($x[1].reportId)"; $b = @{ expectedRowVersion=$x[1].rowVersion }
    Check "deleted $($x[0])" ((@(
      (Req GET $u $admin), (Req PATCH "$u/draft" $owner $b), (Req POST "$u/register" $owner $b),
      (Req PATCH $u $owner $b), (Req POST "$u/void" $admin ($b + @{ reason='x' }))) | ForEach-Object { $_.code }) -join ',') '404,404,404,404,404'
  }
  Check '01 deleted parent' (Req POST "/api/cases/$($pc.caseId)/reports" $owner $rep).code 404
}
