# DRAFT-03 と REPORT-03・04 の同時実行
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399, [ValidateRange(-1, 3)][int]$Shard = -1)
. "$PSScriptRoot\Common.ps1"

# -Shard 0..3 で 4 つの組み合わせのうち 1 つだけを実行する（並列に実行して時間を短くするため）。
$name = if ($Shard -ge 0) { "ReportDraftRace$Shard" } else { 'ReportDraftRace' }
Invoke-E2E -Name $name -Server $Server -Port $Port -Body {
  $full = @{ customerName='客先'; customerContactName='担当'; postalCode='100-0001'; prefectureCode='13'; cityAddress='住所' }
  $rep = @{ workStartDate='2026-12-20'; workEndDate='2026-12-21'; machineName='M'; serialNumber='S'; manufactureYearMonth='2020-04'; controlBoxType='Standard'; controlBoxModel='CB'; workConditions='c'; requestDetails='r'; workDetails='w'; symptom='s'; cause='c'; actionTaken='a'; followUp='f'; workTypes=@(@{workTypeCode='REPAIR'}) }
  $regCase = Api POST '/api/cases' $owner $full
  $x = Api POST "/api/cases/$($regCase.caseId)/reports" $owner $rep
  $null = Api POST "/api/reports/$($x.reportId)/register" $owner @{ expectedRowVersion=$x.rowVersion; expectedCaseRowVersion=$regCase.rowVersion }

  # 181 日前にした下書きを作り、そのあとの rowVersion を使って要求を組み立てる。
  function New-Target($kind) {
    if ($kind -eq 'draftParent') { $c = Api POST '/api/cases' $owner $full; $caseId = $c.caseId; $caseVer = $c.rowVersion }
    else { $caseId = $regCase.caseId; $caseVer = $null }
    $r = Api POST "/api/cases/$caseId/reports" $owner $rep
    Invoke-Sql "UPDATE dbo.Reports SET UpdatedAt=DATEADD(day,-181,SYSUTCDATETIME()) WHERE ReportId='$($r.reportId)'"
    $now = Api GET "/api/reports/$($r.reportId)" $owner
    @{ id=$r.reportId; caseId=$caseId; ver=$now.rowVersion; caseVer=$caseVer; kind=$kind }
  }
  function Send-Write($op, $t) {
    if ($op -eq 'update') {
      $b = @{ expectedRowVersion=$t.ver; workDetails='updated'; workTypes=@(@{workTypeCode='ADJUST'}) }
      Send 'PATCH' "/api/reports/$($t.id)/draft" $owner ($b | ConvertTo-Json -Depth 5 -Compress)
    } else {
      $b = @{ expectedRowVersion=$t.ver }; if ($t.caseVer) { $b.expectedCaseRowVersion = $t.caseVer }
      Send 'POST' "/api/reports/$($t.id)/register" $owner ($b | ConvertTo-Json -Compress)
    }
  }
  function Send-Delete($t) { Send 'DELETE' "/api/drafts/reports/$($t.id)" $admin $null }
  function State($t) {
    Scalar "SELECT CONCAT(CAST(r.IsDeleted AS int),'|',r.Status,'|',c.Status,'|',CASE WHEN r.ReportNo IS NULL THEN 0 ELSE 1 END,'|',(SELECT COUNT(*) FROM dbo.AuditLogs a WHERE a.TargetId=r.ReportId AND a.Action='Delete'),'|',(SELECT MAX(WorkTypeCode) FROM dbo.ReportWorkTypes w WHERE w.ReportId=r.ReportId)) FROM dbo.Reports r JOIN dbo.WorkCases c ON c.CaseId=r.CaseId WHERE r.ReportId='$($t.id)'"
  }
  function Expected($op, $t, $writeWon) {
    $parent = if ($t.kind -eq 'draftParent') { 'Draft' } else { 'Registered' }
    if (-not $writeWon) { return "1|Draft|$parent|0|1|REPAIR" }
    if ($op -eq 'update') { return "0|Draft|$parent|0|0|ADJUST" }
    "0|Registered|Registered|1|0|REPAIR"
  }

  # JIT と利用者登録を先に済ませる。
  foreach ($op in 'update','register') { $w = New-Target 'draftParent'; $null = (Send-Write $op $w).Result; $w = New-Target 'draftParent'; $null = (Send-Delete $w).Result }

  $cases = @(@('update','regParent'), @('update','draftParent'), @('register','regParent'), @('register','draftParent'))
  if ($Shard -ge 0) { $cases = @(,$cases[$Shard]) }
  foreach ($c in $cases) {
    $op, $kind = $c
    foreach ($first in 'write','delete') {
      $t = New-Target $kind
      # 別の接続で報告書の行に共有ロックを持ち、先に送った要求を更新の直前で止める。
      $lock = Start-Process sqlcmd -PassThru -WindowStyle Hidden -ArgumentList "-S $srv -E -C -b -I -d $db -Q `"BEGIN TRAN; SELECT ReportId FROM dbo.Reports WITH (HOLDLOCK, ROWLOCK) WHERE ReportId='$($t.id)'; WAITFOR DELAY '00:00:07'; COMMIT`""
      Start-Sleep -Milliseconds 2000
      if ($first -eq 'write') { $a = Send-Write $op $t } else { $a = Send-Delete $t }
      Start-Sleep -Milliseconds 1500
      $aBlocked = -not $a.IsCompleted
      if ($first -eq 'write') { $b = Send-Delete $t } else { $b = Send-Write $op $t }
      Start-Sleep -Milliseconds 1500
      $bBlocked = -not $b.IsCompleted
      $lock.WaitForExit()
      if ($first -eq 'write') { $w = [int]$a.Result.StatusCode; $d = [int]$b.Result.StatusCode } else { $d = [int]$a.Result.StatusCode; $w = [int]$b.Result.StatusCode }
      $label = "ordered $op/$kind first=$first"
      "$label : write=$w delete=$d blocked=$aBlocked,$bBlocked"
      $exp = if ($first -eq 'write') { '200,409,True,True' } else { '404,204,True,True' }
      Check "$label codes" "$w,$d,$aBlocked,$bBlocked" $exp
      Check "$label state" (State $t) (Expected $op $t ($first -eq 'write'))
    }
  }

  foreach ($c in $cases) {
    $op, $kind = $c
    $pairs = @{}; $bad = 0
    1..200 | % {
      $t = New-Target $kind
      # 送信順を交互にし、わずかな時間差も変えて、両方の順序が起きるようにする。
      $gap = ($_ % 10) * 2
      if ($_ % 2) { $a = Send-Write $op $t; Start-Sleep -Milliseconds $gap; $b = Send-Delete $t }
      else { $b = Send-Delete $t; Start-Sleep -Milliseconds $gap; $a = Send-Write $op $t }
      $w = [int]$a.Result.StatusCode; $d = [int]$b.Result.StatusCode
      $k = "write=$w delete=$d"; $pairs[$k] = 1 + $pairs[$k]
      $won = $w -eq 200
      if ((State $t) -ne (Expected $op $t $won)) { $bad++ }
    }
    $pairs.GetEnumerator() | Sort-Object Key | % { "parallel $op/$kind $($_.Key) : $($_.Value)" }
    Check "$op/$kind valid pairs" (@($pairs.Keys | ? { $_ -notin 'write=200 delete=409','write=404 delete=204' }).Count) 0
    Check "$op/$kind state" $bad 0
  }
  Check 'no deleted registered' (Scalar "SELECT COUNT(*) FROM dbo.Reports WHERE IsDeleted=1 AND (Status<>'Draft' OR ReportNo IS NOT NULL)") 0
  Check 'no gap in numbers' (Scalar "SELECT CONCAT((SELECT COUNT(*) FROM dbo.Reports WHERE ReportNo IS NOT NULL),'=',(SELECT SUM(LastNumber) FROM dbo.ReportSequences WHERE SequenceKey LIKE 'R-%'))") (Scalar "SELECT CONCAT(c,'=',c) FROM (SELECT COUNT(*) c FROM dbo.Reports WHERE ReportNo IS NOT NULL) t")
}
