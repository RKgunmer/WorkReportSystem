# 作業区分（確定 5 区分と「その他」の自由記述）
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'WorkTypes' -Server $Server -Port $Port -Body {
  function Json($o) { $o | ConvertTo-Json -Depth 5 -Compress }
  function Req($method, $url, $token, $obj) {
    $t = Send $method $url $token $(if ($obj) { Json $obj } else { $null }); $r = $t.Result
    @{ code=[int]$r.StatusCode; body=$r.Content.ReadAsStringAsync().Result }
  }
  function WT($code, $text) { @{ workTypeCode=$code; otherText=$text } }
  function With($list) { $h = $rep.Clone(); $h.workTypes = @($list); $h }
  $master = "SELECT STRING_AGG(CONCAT(WorkTypeCode,':',WorkTypeName,':',IsActive),',') WITHIN GROUP (ORDER BY SortOrder, WorkTypeCode) FROM dbo.WorkTypeMaster"
  "$(Scalar $master)"
  $lk = Req 'GET' '/api/lookups/work-types' $owner $null
  Check 'lookup' $lk.code 200
  $lk.body

  $case = Api POST '/api/cases' $owner $full
  $url = "/api/cases/$($case.caseId)/reports"
  foreach ($bad in @( @('undefined',(WT 'PAINT' $null)), @('old dev',(WT ('DEV' + '_REPAIR') $null)), @('trailing space',(WT 'OTHER ' $null)), @('other missing',@{workTypeCode='OTHER'}), @('other empty',(WT 'OTHER' '')), @('other blank',(WT 'OTHER' " `t ")), @('other fullwidth blank',(WT 'OTHER' ([string][char]0x3000))), @('other lowercase',(WT 'other' $null)), @('other too long',(WT 'OTHER' ('a'*101))) )) {
    Check "create 422 $($bad[0])" (Req 'POST' $url $owner (With $bad[1])).code 422
  }
  $c = Req 'POST' $url $owner (With @((WT 'repair' $null), (WT 'ADJUST' $null), (WT 'INSPECT' $null), (WT 'DELIVERY' $null), (WT 'other' '配線の引き直し')))
  Check 'create all five' $c.code 201
  $r = $c.body | ConvertFrom-Json
  $get = (Req 'GET' "/api/reports/$($r.reportId)" $owner $null).body
  $get
  Check 'normalized codes' ([regex]::Matches($get,'"workTypeCode":"([^"]*)"') | % { $_.Groups[1].Value }) 'REPAIR ADJUST INSPECT DELIVERY OTHER'

  $draft = "/api/reports/$($r.reportId)/draft"
  Check 'update 422 undefined' (Req 'PATCH' $draft $owner @{ expectedRowVersion=$r.rowVersion; workTypes=@((WT 'PAINT' $null)) }).code 422
  Check 'update 422 other blank' (Req 'PATCH' $draft $owner @{ expectedRowVersion=$r.rowVersion; workTypes=@((WT 'OTHER' '  ')) }).code 422

  Invoke-Sql "UPDATE dbo.ReportWorkTypes SET OtherText=N'   ' WHERE ReportId='$($r.reportId)' AND WorkTypeCode='OTHER'"
  $reg = @{ expectedRowVersion=$r.rowVersion; expectedCaseRowVersion=$case.rowVersion }
  Check 'register 422 other blank' (Req 'POST' "/api/reports/$($r.reportId)/register" $owner $reg).code 422
  Invoke-Sql "UPDATE dbo.ReportWorkTypes SET OtherText=N'配線の引き直し' WHERE ReportId='$($r.reportId)' AND WorkTypeCode='OTHER'"
  $done = Req 'POST' "/api/reports/$($r.reportId)/register" $owner $reg
  Check 'register 200' $done.code 200
  $v = ($done.body | ConvertFrom-Json).reportRowVersion
  Check 'correct 422 undefined' (Req 'PATCH' "/api/reports/$($r.reportId)" $owner @{ expectedRowVersion=$v; workTypes=@((WT 'PAINT' $null)) }).code 422
  Check 'correct 422 other blank' (Req 'PATCH' "/api/reports/$($r.reportId)" $owner @{ expectedRowVersion=$v; workTypes=@((WT 'OTHER' ' ')) }).code 422

  $m = New-Object Net.Http.HttpRequestMessage([Net.Http.HttpMethod]::Get, "$base/api/reports/$($r.reportId)/pdf")
  $m.Headers.Authorization = New-Object Net.Http.Headers.AuthenticationHeaderValue('Bearer', $owner)
  $pdf = $http.SendAsync($m).Result
  Check 'pdf 200' ([int]$pdf.StatusCode) 200
  [IO.File]::WriteAllBytes("$Out\worktypes.pdf", $pdf.Content.ReadAsByteArrayAsync().Result)
  Check 'search by code' (Req 'GET' '/api/cases?workTypeCode=DELIVERY' $owner $null).code 200

  # 以前の仮コードがある DB にシードを適用し直す。
  Invoke-Sql "INSERT dbo.WorkTypeMaster (WorkTypeCode, WorkTypeName, SortOrder, IsActive) SELECT 'DEV_' + WorkTypeCode, WorkTypeName, SortOrder, 1 FROM dbo.WorkTypeMaster"
  1..2 | % { sqlcmd -S $srv -E -C -b -I -f 65001 -d $db -i "$Root\seed.worktypes.sql" | Out-Null; Check "reapply $_" $LASTEXITCODE 0 }
  "$(Scalar $master)"
  Check 'five active' (Scalar 'SELECT COUNT(*) FROM dbo.WorkTypeMaster WHERE IsActive=1') 5
  Check 'dev inactive' (Scalar "SELECT COUNT(*) FROM dbo.WorkTypeMaster WHERE IsActive=0 AND WorkTypeCode LIKE 'DEV[_]%'") 5
  Check 'create 422 inactive dev' (Req 'POST' $url $owner (With (WT ('DEV' + '_REPAIR') $null))).code 422
}
