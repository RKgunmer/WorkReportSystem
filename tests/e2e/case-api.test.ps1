# CASE-01〜05 の回帰テスト
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'CaseApi' -Server $Server -Port $Port -Body {
  $ownerId = (Req GET '/api/me' $owner).json.userId
  function Remove-Row($table, $key, $id) { Invoke-Sql "UPDATE dbo.$table SET IsDeleted=1, DeletedAt=SYSUTCDATETIME(), DeletedBy=CreatedBy WHERE $key='$id'" }

  # ---------- CASE-03 下書き作成
  Check '03 anonymous' (Req POST '/api/cases' $null $full).code 401
  foreach ($x in @(
      @('malformed', '{', 400), @('null body', 'null', 422), @('type mismatch', '{"customerName":1}', 400),
      @('caseNo', @{ caseNo='CASE-1' }, 400), @('status', @{ status='Registered' }, 400), @('registeredAt', @{ registeredAt='2026-01-01' }, 400),
      @('name 201', @{ customerName=('a' * 201) }, 422), @('postal 9', @{ postalCode='123-45678' }, 422), @('postal fullwidth', @{ postalCode='１００' }, 422),
      @('prefecture unknown', @{ prefectureCode='99' }, 422), @('phone', @{ phoneNumber='03(1111)2222' }, 422), @('fax', @{ faxNumber='abc' }, 422),
      @('email', @{ emailAddress='not-mail' }, 422))) {
    Check "03 $($x[0])" (Req POST '/api/cases' $owner $x[1]).code $x[2]
  }
  Check '03 nothing saved' (Scalar 'SELECT (SELECT COUNT(*) FROM dbo.WorkCases) + (SELECT COUNT(*) FROM dbo.AuditLogs)') 0

  $r = Req POST '/api/cases' $owner ($full + @{ customerName2=$null }); Check '03 unknown null field' $r.code 400
  $r = Req POST '/api/cases' $owner '{}'; Check '03 empty' $r.code 201
  $r = Req POST '/api/cases' $owner @{ customerName='  '; prefectureCode=''; phoneNumber='' }; Check '03 blanks' $r.code 201
  Check '03 blanks are null' (Scalar "SELECT COUNT(*) FROM dbo.WorkCases WHERE CaseId='$($r.json.caseId)' AND CustomerName IS NULL AND PrefectureCode IS NULL AND PhoneNumber IS NULL") 1
  Check '03 name 200' (Req POST '/api/cases' $owner @{ customerName=('a' * 200) }).code 201

  $r = Req POST '/api/cases' $owner $full; $c = $r.json; $url = "/api/cases/$($c.caseId)"
  Check '03 created' "$($r.code)|$($c.status)|$($c.caseNo)" '201|Draft|'
  Check '03 location' ($r.location -like "*$url") $true
  Check '03 jst' ($r.body -match '"createdAt":"[^"]+\+09:00"') $true
  Check '03 utc in db' (Scalar "SELECT CASE WHEN ABS(DATEDIFF(second,CreatedAt,SYSUTCDATETIME()))<60 THEN 1 ELSE 0 END FROM dbo.WorkCases WHERE CaseId='$($c.caseId)'") 1
  Check '03 audit' (Scalar "SELECT CONCAT(TargetType,'|',Action,'|',ActorUserId,'|',DetailsJson) FROM dbo.AuditLogs WHERE TargetId='$($c.caseId)'") "WorkCase|Create|$($ownerId.ToUpper())|{`"changedFields`":[`"customerName`",`"customerContactName`",`"postalCode`",`"prefectureCode`",`"cityAddress`"]}"
  $count = Scalar 'SELECT COUNT(*) FROM dbo.WorkCases'
  Invoke-Sql "EXEC('CREATE TRIGGER dbo.tr_fail ON dbo.AuditLogs AFTER INSERT AS THROW 50000, ''x'', 1;')"
  Check '03 audit failure' (Req POST '/api/cases' $owner $full).code 500
  Invoke-Sql 'DROP TRIGGER dbo.tr_fail'
  Check '03 rolled back' (Scalar 'SELECT COUNT(*) FROM dbo.WorkCases') $count

  # ---------- CASE-02 取得
  Check '02 anonymous' (Req GET $url $null).code 401
  $g = Req GET $url $owner; Check '02 owner' $g.code 200
  Check '02 values' "$($g.json.customer.customerName)|$($g.json.customer.prefectureCode)|$($g.json.customer.phoneNumber)" '客先|13|'
  Check '02 version' $g.json.rowVersion $c.rowVersion
  Check '02 no delete columns' ($g.body -match 'isDeleted|deletedAt|deletedBy') $false
  Check '02 admin' (Req GET $url $admin).code 200
  Check '02 other draft' (Req GET $url $other).code 403
  Check '02 missing' (Req GET "/api/cases/$([guid]::NewGuid())" $owner).code 404

  # ---------- CASE-04 下書き更新
  $v = $c.rowVersion
  Check '04 anonymous' (Req PATCH "$url/draft" $null @{ expectedRowVersion=$v }).code 401
  Check '04 other' (Req PATCH "$url/draft" $other @{ expectedRowVersion=$v; customerName='x' }).code 403
  Check '04 missing' (Req PATCH "/api/cases/$([guid]::NewGuid())/draft" $owner @{ expectedRowVersion=$v }).code 404
  Check '04 no version' (Req PATCH "$url/draft" $owner @{ customerName='x' }).code 422
  Check '04 bad version' (Req PATCH "$url/draft" $owner @{ expectedRowVersion='zz' }).code 422
  Check '04 createdBy' (Req PATCH "$url/draft" $owner @{ expectedRowVersion=$v; createdBy=$ownerId }).code 400
  Check '04 prefecture' (Req PATCH "$url/draft" $owner @{ expectedRowVersion=$v; prefectureCode='99' }).code 422
  $u = Req PATCH "$url/draft" $owner @{ expectedRowVersion=$v; customerName='更新'; cityAddress=$null; postalCode='' }
  Check '04 update' "$($u.code)|$($u.json.status)|$($u.json.rowVersion -ne $v)" '200|Draft|True'
  $x = (Req GET $url $owner).json.customer
  Check '04 partial' "$($x.customerName)|$($x.cityAddress)|$($x.postalCode)|$($x.customerContactName)|$($x.prefectureCode)" '更新|||担当|13'
  $r = Req PATCH "$url/draft" $owner @{ expectedRowVersion=$v; customerName='y' }
  Check '04 stale' "$($r.code)|$($r.json.type)" '409|urn:workreport:concurrency-conflict'
  $u = Req PATCH "$url/draft" $admin @{ expectedRowVersion=$u.json.rowVersion; customerName='管理者' }; Check '04 admin' $u.code 200
  Check '04 not audited' (Scalar "SELECT COUNT(*) FROM dbo.AuditLogs WHERE TargetId='$($c.caseId)' AND Action<>'Create'") 0
  $bad = 0; $v = $u.json.rowVersion
  1..10 | ForEach-Object {
    $round = $_
    $tasks = 1..10 | ForEach-Object { Send PATCH "$url/draft" $owner (Json @{ expectedRowVersion=$v; customerName="p$round-$_" }) }
    $codes = @($tasks | ForEach-Object { [int]$_.Result.StatusCode })
    if (@($codes -eq 200).Count -ne 1 -or @($codes -eq 409).Count -ne 9) { $bad++; "04 parallel $($codes -join ',')" }
    $v = (Req GET $url $owner).json.rowVersion
  }
  Check '04 parallel single winner' $bad 0
  $del = (Req POST '/api/cases' $owner $full).json; Remove-Row WorkCases CaseId $del.caseId
  Check '02 deleted' (Req GET "/api/cases/$($del.caseId)" $admin).code 404
  Check '04 deleted' (Req PATCH "/api/cases/$($del.caseId)/draft" $owner @{ expectedRowVersion=$del.rowVersion }).code 404

  # ---------- 検索用のデータ
  function New-Case($name, $pref) { $h = $full.Clone(); $h.customerName = $name; $h.prefectureCode = $pref; (Req POST '/api/cases' $owner $h).json }
  function New-Report($case, $code, $machine) {
    $h = $rep.Clone(); $h.machineName = $machine; $h.serialNumber = "SN-$machine"; $h.workTypes = @(@{ workTypeCode=$code }); $h.privateMemo = 'SECRET-MEMO'
    $d = (Req POST "/api/cases/$($case.caseId)/reports" $owner $h).json
    $cv = (Req GET "/api/cases/$($case.caseId)" $owner).json.rowVersion
    (Req POST "/api/reports/$($d.reportId)/register" $owner @{ expectedRowVersion=$d.rowVersion; expectedCaseRowVersion=$cv }).json
  }
  function Undo-Report($r) { $null = Req POST "/api/reports/$($r.reportId)/void" $admin @{ expectedRowVersion=$r.reportRowVersion; reason='VOID-REASON' } }
  $alpha = New-Case 'Alpha' '13'
  $a1 = New-Report $alpha 'REPAIR' 'Press-A'
  $a2 = New-Report $alpha 'ADJUST' 'Lathe-A'
  $a3 = New-Report $alpha 'INSPECT' 'VoidedOnly'; Undo-Report $a3
  $null = Req POST "/api/cases/$($alpha.caseId)/reports" $owner @{ machineName='DraftOnly' }
  $beta = New-Case 'Beta' '27'; $b1 = New-Report $beta 'REPAIR' 'Press-B'
  $echo = New-Case 'Echo' '27'; $e1 = New-Report $echo 'DELIVERY' 'Echo-1'; Undo-Report $e1
  $gone = New-Case 'Gone' '13'; $null = New-Report $gone 'REPAIR' 'Gone-1'; Remove-Row WorkCases CaseId $gone.caseId
  $null = New-Case 'DraftCase' '13'
  # JST の日付の境界: a1 は 4/1 00:00、b1 は 3/31 23:59:59.999
  Invoke-Sql "UPDATE dbo.Reports SET RegisteredAt='2026-03-31T15:00:00' WHERE ReportId='$($a1.reportId)'; UPDATE dbo.Reports SET RegisteredAt='2026-05-01T00:00:00' WHERE ReportId='$($a2.reportId)'; UPDATE dbo.Reports SET RegisteredAt='2026-03-31T14:59:59.999' WHERE ReportId='$($b1.reportId)'"

  # ---------- CASE-01 検索
  function Find-Case($query) { $r = Req GET "/api/cases?sort=customerName_asc&$query" $other; if ($r.code -ne 200) { return "HTTP $($r.code)" }; @($r.json.items | ForEach-Object { $_.customerName }) -join ',' }
  Check '01 anonymous' (Req GET '/api/cases' $null).code 401
  foreach ($x in @(
      @('all', '', 'Alpha,Beta,Echo'), @('empty values', 'keyword=&status=&from=', 'Alpha,Beta,Echo'),
      @('customer', 'keyword=lph', 'Alpha'), @('machine', 'keyword=Press', 'Alpha,Beta'), @('serial', 'keyword=SN-Press', 'Alpha,Beta'),
      @('case no', "keyword=$($a1.caseNo)", 'Alpha'), @('report no', "keyword=$($b1.reportNo)", 'Beta'),
      @('wildcard percent', 'keyword=%25', ''), @('wildcard underscore', 'keyword=_', ''),
      @('draft child hidden', 'keyword=DraftOnly', ''), @('voided hidden', 'keyword=VoidedOnly', ''), @('voided shown', 'keyword=VoidedOnly&includeVoided=true', 'Alpha'),
      @('prefecture', 'prefectureCode=27', 'Beta,Echo'), @('work type', 'workTypeCode=REPAIR', 'Alpha,Beta'),
      @('work type voided', 'workTypeCode=DELIVERY', ''), @('work type voided shown', 'workTypeCode=DELIVERY&includeVoided=true', 'Echo'),
      @('jst 4/1', 'from=2026-04-01&to=2026-04-01', 'Alpha'), @('jst 3/31', 'from=2026-03-31&to=2026-03-31', 'Beta'),
      @('from only', 'from=2026-05-01', 'Alpha'), @('to only', 'to=2026-03-31', 'Beta'), @('to max', 'to=9999-12-31', 'Alpha,Beta'),
      @('same child', 'workTypeCode=ADJUST&from=2026-04-01&to=2026-04-01', ''),
      @('registered', 'status=Registered', 'Alpha,Beta'), @('voided', 'status=Voided&includeVoided=true', 'Alpha,Echo'))) {
    Check "01 $($x[0])" (Find-Case $x[1]) $x[2]
  }
  foreach ($q in 'status=Voided', 'status=Draft', 'from=2026-04-02&to=2026-04-01', 'from=abc', 'prefectureCode=99', 'workTypeCode=NOPE', 'sort=nope', 'page=0', 'page=abc', 'pageSize=0', 'pageSize=101', "keyword=$('a' * 101)") {
    $r = Req GET "/api/cases?$q" $owner
    Check "01 422 $($q.Substring(0, [Math]::Min(20, $q.Length)))" "$($r.code)|$($r.json.type)" '422|urn:workreport:validation'
  }
  $r = Req GET '/api/cases?includeVoided=true&sort=customerName_asc' $owner
  Check '01 counts' (@($r.json.items | ForEach-Object { $_.reportCount }) -join ',') '2,1,0'
  Check '01 fields' (($r.json.items[0].PSObject.Properties.Name) -join ',') 'caseId,caseNo,customerName,prefectureCode,reportCount,updatedAt'
  Check '01 paging' ((1..4 | ForEach-Object { $p = (Req GET "/api/cases?pageSize=1&page=$_&sort=caseNo_desc" $owner).json; "$($p.items[0].customerName):$($p.totalCount)" }) -join ',') 'Echo:3,Beta:3,Alpha:3,:3'
  $null = Req PATCH "/api/cases/$($beta.caseId)" $owner @{ expectedRowVersion=(Req GET "/api/cases/$($beta.caseId)" $owner).json.rowVersion; phoneNumber='1' }
  Check '01 default sort' (Req GET '/api/cases' $owner).json.items[0].customerName 'Beta'

  # ---------- CASE-05 子報告書一覧
  $list = "/api/cases/$($alpha.caseId)/reports"
  function Get-Machines($q) { @((Req GET "$list$q" $other).json.items | ForEach-Object { $_.machineName }) -join ',' }
  Check '05 anonymous' (Req GET $list $null).code 401
  Check '05 default' (Get-Machines '') 'Lathe-A,Press-A'
  Check '05 asc' (Get-Machines '?sort=registeredAt_asc') 'Press-A,Lathe-A'
  Check '05 voided' (Get-Machines '?includeVoided=true&sort=reportNo_asc') 'Press-A,Lathe-A,VoidedOnly'
  Check '05 paging' (Get-Machines '?pageSize=1&page=2') 'Press-A'
  $r = Req GET "$list`?includeVoided=true" $other
  Check '05 no secrets' ($r.body -match 'SECRET-MEMO|VOID-REASON|privateMemo|voidReason') $false
  Check '05 total' $r.json.totalCount 3
  foreach ($q in 'pageSize=101', 'page=0', 'sort=caseNo_asc') { Check "05 422 $q" (Req GET "$list`?$q" $owner).code 422 }
  Check '05 missing' (Req GET "/api/cases/$([guid]::NewGuid())/reports" $owner).code 404
  Check '05 deleted' (Req GET "/api/cases/$($gone.caseId)/reports" $admin).code 404
  Check '05 draft parent other' (Req GET "$url/reports" $other).code 403
  Check '05 draft parent owner' (Req GET "$url/reports" $owner).json.totalCount 0
  Remove-Row Reports ReportId $a2.reportId
  Check '05 deleted child' (Get-Machines '') 'Press-A'

  # ---------- 本登録済みの案件
  $reg = Req GET "/api/cases/$($alpha.caseId)" $other
  Check '02 registered other' "$($reg.code)|$($reg.json.status)" '200|Registered'
  $r = Req PATCH "/api/cases/$($alpha.caseId)/draft" $owner @{ expectedRowVersion=$reg.json.rowVersion; customerName='x' }
  Check '04 registered' "$($r.code)|$($r.json.type)" '409|urn:workreport:invalid-state'
}
