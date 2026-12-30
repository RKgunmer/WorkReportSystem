# CASE-06（訂正）と DRAFT-02（下書き削除）の同時実行
# 訂正は登録済みだけ、削除は下書きだけを受け付けるため、どの順でも片方だけが成功する。
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'CaseCorrectionDeleteRace' -Server $Server -Port $Port -Body {
  function New-Target($kind) {
    $c = Api POST '/api/cases' $owner $full
    if ($kind -eq 'registered') {
      $r = Api POST "/api/cases/$($c.caseId)/reports" $owner $rep
      $null = Api POST "/api/reports/$($r.reportId)/register" $owner @{ expectedRowVersion=$r.rowVersion; expectedCaseRowVersion=$c.rowVersion }
    }
    # 削除の条件（180 日）を満たし、訂正の rowVersion も最新にして、状態だけで結果が決まるようにする。
    Invoke-Sql "UPDATE dbo.WorkCases SET UpdatedAt=DATEADD(day,-181,SYSUTCDATETIME()) WHERE CaseId='$($c.caseId)'"
    @{ id=$c.caseId; ver=(Api GET "/api/cases/$($c.caseId)" $owner).rowVersion }
  }
  function Send-Fix($t) { Send 'PATCH' "/api/cases/$($t.id)" $owner (@{ expectedRowVersion=$t.ver; customerName='訂正客先' } | ConvertTo-Json -Compress) }
  function Send-Delete($t) { Send 'DELETE' "/api/drafts/cases/$($t.id)" $admin $null }
  function State($t) {
    Scalar "SELECT CONCAT(CAST(IsDeleted AS int),'|',Status,'|',CustomerName,'|',(SELECT COUNT(*) FROM dbo.AuditLogs a WHERE a.TargetId=c.CaseId AND a.Action='Update'),'|',(SELECT COUNT(*) FROM dbo.AuditLogs a WHERE a.TargetId=c.CaseId AND a.Action='Delete')) FROM dbo.WorkCases c WHERE CaseId='$($t.id)'"
  }
  $kinds = @{
    registered = @{ codes=@('fix=200 delete=409'); state='0|Registered|訂正客先|1|0' }
    draft      = @{ codes=@('fix=409 delete=204', 'fix=404 delete=204'); state='1|Draft|客先|0|1' }
  }

  foreach ($kind in 'registered', 'draft') {
    $want = $kinds[$kind]
    $null = (Send-Fix (New-Target $kind)).Result; $null = (Send-Delete (New-Target $kind)).Result   # JIT と利用者登録を先に済ませる

    # 別の接続で親の行をロックし、両方の要求を待たせてから同時に進める。
    foreach ($first in 'fix', 'delete') {
      $t = New-Target $kind
      $lock = Start-Process sqlcmd -PassThru -WindowStyle Hidden -ArgumentList "-S $srv -E -C -b -I -d $db -Q `"BEGIN TRAN; SELECT CaseId FROM dbo.WorkCases WITH (XLOCK, HOLDLOCK, ROWLOCK) WHERE CaseId='$($t.id)'; WAITFOR DELAY '00:00:05'; COMMIT`""
      Start-Sleep -Milliseconds 1500
      if ($first -eq 'fix') { $f = Send-Fix $t; Start-Sleep -Milliseconds 1000; $d = Send-Delete $t }
      else { $d = Send-Delete $t; Start-Sleep -Milliseconds 1000; $f = Send-Fix $t }
      Start-Sleep -Milliseconds 1000
      Check "$kind blocked first=$first" "$(-not $f.IsCompleted),$(-not $d.IsCompleted)" 'True,True'
      $lock.WaitForExit()
      $k = "fix=$([int]$f.Result.StatusCode) delete=$([int]$d.Result.StatusCode)"
      Check "$kind ordered first=$first ($k)" ($k -in $want.codes) $true
      Check "$kind state first=$first" (State $t) $want.state
    }

    $pairs = @{}; $bad = 0
    1..150 | % {
      $t = New-Target $kind
      $gap = ($_ % 10) * 2
      if ($_ % 2) { $f = Send-Fix $t; Start-Sleep -Milliseconds $gap; $d = Send-Delete $t }
      else { $d = Send-Delete $t; Start-Sleep -Milliseconds $gap; $f = Send-Fix $t }
      $k = "fix=$([int]$f.Result.StatusCode) delete=$([int]$d.Result.StatusCode)"; $pairs[$k] = 1 + $pairs[$k]
      if ((State $t) -ne $want.state) { $bad++ }
    }
    $pairs.GetEnumerator() | Sort-Object Key | % { "parallel $kind $($_.Key) : $($_.Value)" }
    Check "$kind valid pairs" (@($pairs.Keys | ? { $_ -notin $want.codes }).Count) 0
    Check "$kind state" $bad 0
  }
}
