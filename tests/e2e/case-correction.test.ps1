# CASE-06 案件の訂正と、子の操作との同時実行
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'CaseCorrection' -Server $Server -Port $Port -Body {
  function Json($o) { $o | ConvertTo-Json -Depth 5 -Compress }
  function Fix($id, $token, $obj) {
    $t = Send 'PATCH' "/api/cases/$id" $token $(if ($obj -is [string]) { $obj } else { Json $obj })
    $r = $t.Result; @{ code=[int]$r.StatusCode; body=$r.Content.ReadAsStringAsync().Result }
  }
  function New-Registered() {
    $c = Api POST '/api/cases' $owner $full
    $r = Api POST "/api/cases/$($c.caseId)/reports" $owner $rep
    $g = Api POST "/api/reports/$($r.reportId)/register" $owner @{ expectedRowVersion=$r.rowVersion; expectedCaseRowVersion=$c.rowVersion }
    @{ caseId=$c.caseId; reportId=$r.reportId; ver=$g.caseRowVersion; reportVer=$g.reportRowVersion }
  }
  function Audit($id) { Scalar "SELECT COUNT(*) FROM dbo.AuditLogs WHERE TargetId='$id' AND Action='Update'" }
  $t = New-Registered; $id = $t.caseId; $v = $t.ver
  $anon = New-Object Net.Http.HttpRequestMessage((New-Object Net.Http.HttpMethod('PATCH')), "$base/api/cases/$id")
  $anon.Content = New-Object Net.Http.StringContent('{}', [Text.Encoding]::UTF8, 'application/json')
  Check 'anonymous 401' ([int]$http.SendAsync($anon).Result.StatusCode) 401
  Check 'other 403' (Fix $id $other @{ expectedRowVersion=$v; customerName='x' }).code 403
  Check 'missing 404' (Fix ([guid]::NewGuid()) $owner @{ expectedRowVersion=$v }).code 404
  Check 'no version 422' (Fix $id $owner @{ customerName='x' }).code 422
  Check 'bad version 422' (Fix $id $owner @{ expectedRowVersion='zz'; customerName='x' }).code 422
  Check 'unknown field 400' (Fix $id $owner @{ expectedRowVersion=$v; caseNo='CASE-1' }).code 400
  Check 'status field 400' (Fix $id $owner @{ expectedRowVersion=$v; status='Draft' }).code 400
  Check 'required 422' (Fix $id $owner @{ expectedRowVersion=$v; customerName='' }).code 422
  Check 'required null 422' (Fix $id $owner @{ expectedRowVersion=$v; cityAddress=$null }).code 422
  Check 'prefecture 422' (Fix $id $owner @{ expectedRowVersion=$v; prefectureCode='99' }).code 422
  Check 'phone 422' (Fix $id $owner @{ expectedRowVersion=$v; phoneNumber='abc' }).code 422
  Check 'stale 409' (Fix $id $owner @{ expectedRowVersion='AAAAAAAAAAE='; customerName='x' }).code 409
  Check 'no audit after refusals' (Audit $id) 0

  $r = Fix $id $owner @{ expectedRowVersion=$v; customerName='客先'; postalCode='100-0001' }
  Check 'no change 200' $r.code 200
  Check 'no change version' ($r.body | ConvertFrom-Json).rowVersion $v
  Check 'no change audit' (Audit $id) 0

  $before = Scalar "SELECT CONCAT(CaseNo,'|',CreatedBy,'|',Status) FROM dbo.WorkCases WHERE CaseId='$id'"
  $r = Fix $id $owner @{ expectedRowVersion=$v; customerName='訂正客先'; phoneNumber='03-1111-2222' }
  Check 'correct 200' $r.code 200
  $o = $r.body | ConvertFrom-Json
  Check 'response fields' (($o.PSObject.Properties.Name) -join ',') 'caseId,caseNo,status,updatedAt,rowVersion'
  Check 'jst' ($r.body -match '\+09:00') $true
  Check 'new version' ($o.rowVersion -ne $v) $true
  $now = Api GET "/api/cases/$id" $owner
  Check 'values' "$($now.customer.customerName)|$($now.customer.phoneNumber)|$($now.customer.cityAddress)" '訂正客先|03-1111-2222|住所'
  Check 'immutable' (Scalar "SELECT CONCAT(CaseNo,'|',CreatedBy,'|',Status) FROM dbo.WorkCases WHERE CaseId='$id'") $before
  Check 'audit' (Scalar "SELECT CONCAT(TargetType,'|',Action,'|',DetailsJson) FROM dbo.AuditLogs WHERE TargetId='$id' AND Action='Update'") "WorkCase|Update|{`"changedFields`":[`"customerName`",`"phoneNumber`"]}"
  Check 'report version kept' (Api GET "/api/reports/$($t.reportId)" $owner).reportVersion 1
  Check 'old version 409' (Fix $id $owner @{ expectedRowVersion=$v; customerName='y' }).code 409
  $r = Fix $id $admin @{ expectedRowVersion=$o.rowVersion; phoneNumber=$null }
  Check 'admin clears optional' $r.code 200
  Check 'cleared' (Scalar "SELECT COUNT(*) FROM dbo.WorkCases WHERE CaseId='$id' AND PhoneNumber IS NULL") 1

  $d = Api POST '/api/cases' $owner $full
  Check 'draft 409' (Fix $d.caseId $owner @{ expectedRowVersion=$d.rowVersion; customerName='x' }).code 409
  Check 'other draft 403' (Fix $d.caseId $other @{ expectedRowVersion=$d.rowVersion; customerName='x' }).code 403
  Invoke-Sql "UPDATE dbo.WorkCases SET IsDeleted=1, DeletedAt=SYSUTCDATETIME(), DeletedBy=CreatedBy WHERE CaseId='$($d.caseId)'"
  Check 'deleted 404' (Fix $d.caseId $owner @{ expectedRowVersion=$d.rowVersion; customerName='x' }).code 404

  $t = New-Registered
  Invoke-Sql "EXEC('CREATE TRIGGER dbo.tr_fail ON dbo.AuditLogs AFTER INSERT AS THROW 50000, ''x'', 1;')"
  Check 'audit failure 500' (Fix $t.caseId $owner @{ expectedRowVersion=$t.ver; customerName='z' }).code 500
  Check 'rolled back' (Scalar "SELECT COUNT(*) FROM dbo.WorkCases WHERE CaseId='$($t.caseId)' AND CustomerName='客先'") 1
  Invoke-Sql "DROP TRIGGER dbo.tr_fail"

  # 親の訂正と、子の操作を同時に送る。
  foreach ($kind in 'register','correct','pdf','add','case') {
    $pairs = @{}
    1..100 | % {
      $t = New-Registered
      $gap = ($_ % 10) * 2
      $body = Json @{ expectedRowVersion=$t.ver; customerName="n$_" }
      if ($kind -eq 'register') { $x = Api POST "/api/cases/$($t.caseId)/reports" $owner $rep }
      $other2 = {
        switch ($kind) {
          'register' { Send 'POST' "/api/reports/$($x.reportId)/register" $owner (Json @{ expectedRowVersion=$x.rowVersion }) }
          'correct'  { Send 'PATCH' "/api/reports/$($t.reportId)" $owner (Json @{ expectedRowVersion=$t.reportVer; workDetails='new' }) }
          'pdf'      { Send 'GET' "/api/reports/$($t.reportId)/pdf" $owner $null }
          'add'      { Send 'POST' "/api/cases/$($t.caseId)/reports" $owner (Json $rep) }
          'case'     { Send 'PATCH' "/api/cases/$($t.caseId)" $admin (Json @{ expectedRowVersion=$t.ver; customerName="m$_" }) }
        }
      }
      if ($_ % 2) { $a = Send 'PATCH' "/api/cases/$($t.caseId)" $owner $body; Start-Sleep -Milliseconds $gap; $b = & $other2 }
      else { $b = & $other2; Start-Sleep -Milliseconds $gap; $a = Send 'PATCH' "/api/cases/$($t.caseId)" $owner $body }
      $k = "case=$([int]$a.Result.StatusCode) other=$([int]$b.Result.StatusCode)"; $pairs[$k] = 1 + $pairs[$k]
    }
    $pairs.GetEnumerator() | Sort-Object Key | % { "parallel $kind $($_.Key) : $($_.Value)" }
    $ok = switch ($kind) { 'add' { 'case=200 other=201' } 'case' { 'case=200 other=409','case=409 other=200' } default { 'case=200 other=200' } }
    Check "parallel $kind" (@($pairs.Keys | ? { $_ -notin $ok }).Count) 0
  }
}
