# restore.sequences.sql。発行済みの番号まで進み、戻らず、次の本登録が続きの番号になる
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'RestoreSequences' -Server $Server -Port $Port -Body {
  function Set-Sequence($key, $number) {
    $env:SequenceKey = $key; $env:LastNumber = $number
    try { (sqlcmd -S $srv -E -C -b -I -f 65001 -d $db -h -1 -W -i "$Root\restore.sequences.sql" | Out-String).Trim() }
    finally { Remove-Item Env:SequenceKey, Env:LastNumber }
  }
  function New-Registered {
    $c = (Req POST '/api/cases' $owner $full).json
    $r = (Req POST "/api/cases/$($c.caseId)/reports" $owner $rep).json
    (Req POST "/api/reports/$($r.reportId)/register" $owner @{ expectedRowVersion=$r.rowVersion; expectedCaseRowVersion=$c.rowVersion }).json
  }
  $first = New-Registered
  $year = $first.reportNo.Substring(2, 4)
  Check 'advance' (Set-Sequence "R-$year" '41') "R-${year}: 1 -> 41"
  Check 'same value' (Set-Sequence "R-$year" '41') "R-${year}: 41 -> 41"
  Check 'never goes back' (Set-Sequence "R-$year" '5') "R-${year}: 41 -> 41"
  Check 'new key' (Set-Sequence 'CASE-2000' '7') 'CASE-2000: (none) -> 7'
  foreach ($x in @('X-2026', '1'), @("R-$year' OR 1=1 --", '1'), @('R-20A6', '1')) { Check "bad key $($x[0])" ((Set-Sequence $x[0] $x[1]) -match '50001|Msg|メッセージ') $true }
  foreach ($x in '0', '100000', 'abc') { Check "bad number $x" ((Set-Sequence "R-$year" $x) -match '50002') $true }
  $next = New-Registered
  Check 'next numbers' "$($next.reportNo)|$($next.caseNo)" "R-$year-00042|CASE-$year-00002"
}
