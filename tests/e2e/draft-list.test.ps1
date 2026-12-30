# DRAFT-01 下書き一覧
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'DraftList' -Server $Server -Port $Port -Body {
  function Keys($token, $page = 1) { $r = Api GET "/api/drafts?page=$page" $token; ,@($r.items | ForEach-Object { if ($_.reportId) { $_.reportId } else { $_.caseId } }) }
  function Has($token, $id) { (Keys $token) -contains $id }
  $full = @{ customerName='登録客先'; customerContactName='担当'; postalCode='100-0001'; prefectureCode='13'; cityAddress='住所' }
  $rep = @{ workStartDate='2026-12-20'; workEndDate='2026-12-21'; machineName='M'; serialNumber='S'; manufactureYearMonth='2020-04'; controlBoxType='Standard'; controlBoxModel='CB'; workConditions='c'; requestDetails='r'; workDetails='w'; symptom='s'; cause='c'; actionTaken='a'; followUp='f'; privateMemo='SECRET'; workTypes=@(@{workTypeCode='REPAIR'}) }

  Check 'empty' (Api GET '/api/drafts' $owner).totalCount 0
  $dc = Api POST '/api/cases' $owner @{ customerName='下書き客先' }
  Start-Sleep -Milliseconds 20
  $dr = Api POST "/api/cases/$($dc.caseId)/reports" $owner @{ machineName='x'; privateMemo='SECRET' }
  Start-Sleep -Milliseconds 20
  $rc = Api POST '/api/cases' $owner $full
  $r1 = Api POST "/api/cases/$($rc.caseId)/reports" $owner $rep
  $null = Api POST "/api/reports/$($r1.reportId)/register" $owner @{ expectedRowVersion=$r1.rowVersion; expectedCaseRowVersion=$rc.rowVersion }
  $r2 = Api POST "/api/cases/$($rc.caseId)/reports" $owner $rep
  $g2 = Api POST "/api/reports/$($r2.reportId)/register" $owner @{ expectedRowVersion=$r2.rowVersion }
  $null = Api POST "/api/reports/$($r2.reportId)/void" $admin @{ expectedRowVersion=$g2.reportRowVersion; reason='x' }
  $mine = Api POST "/api/cases/$($rc.caseId)/reports" $owner @{ machineName='mine' }
  Start-Sleep -Milliseconds 20
  $theirs = Api POST "/api/cases/$($rc.caseId)/reports" $other @{ machineName='theirs' }

  $o = Api GET '/api/drafts' $owner
  Check 'owner total' $o.totalCount 3
  Check 'owner order' (($o.items | % { "$($_.kind):$($_.reportId)" }) -join ',') "Report:$($mine.reportId),Report:$($dr.reportId),Case:"
  Check 'page meta' "$($o.page)/$($o.pageSize)" '1/20'
  Check 'case item' "$($o.items[2].caseId)/$($o.items[2].customerName)" "$($dc.caseId)/下書き客先"
  Check 'report customer from parent' $o.items[0].customerName '登録客先'
  Check 'fields' (($o.items[0].PSObject.Properties.Name) -join ',') 'kind,caseId,reportId,customerName,createdBy,createdByName,updatedAt'
  $raw = (Invoke-WebRequest "$base/api/drafts" -Headers @{Authorization="Bearer $owner"} -UseBasicParsing).Content
  Check 'jst' ($raw -match '\+09:00') $true
  Check 'no memo' ($raw -match 'SECRET') $false
  $me = Api GET '/api/me' $owner
  Check 'owner id' (@($o.items.createdBy | Sort-Object -Unique) -join ',') $me.userId
  Check 'owner name' (@($o.items.createdByName | Sort-Object -Unique) -join ',') '山田 太郎'
  $a = Api GET '/api/drafts' $admin
  Check 'admin sees names' ((@($a.items.createdByName | Sort-Object -Unique)).Count) 2
  Check 'admin row name' ($a.items | ? { $_.reportId -eq $theirs.reportId }).createdByName '他の利用者'
  Check 'report on others case' ($a.items | ? { $_.reportId -eq $theirs.reportId }).createdBy (Api GET '/api/me' $other).userId
  Check 'other total' (Api GET '/api/drafts' $other).totalCount 1
  Check 'other sees own only' (Has $other $theirs.reportId) $true
  Check 'admin total' (Api GET '/api/drafts' $admin).totalCount 4

  Invoke-Sql "UPDATE dbo.Reports SET IsDeleted=1, DeletedAt=SYSUTCDATETIME(), DeletedBy=CreatedBy WHERE ReportId='$($mine.reportId)'"
  Check 'deleted report hidden' (Has $admin $mine.reportId) $false
  Invoke-Sql "UPDATE dbo.WorkCases SET IsDeleted=1, DeletedAt=SYSUTCDATETIME(), DeletedBy=CreatedBy WHERE CaseId='$($dc.caseId)'"
  Check 'deleted case hidden' (Has $admin $dc.caseId) $false
  Check 'child of deleted case hidden' (Has $admin $dr.reportId) $false
  Check 'remaining' (Api GET '/api/drafts' $admin).totalCount 1

  1..24 | % { $null = Api POST '/api/cases' $owner @{ customerName="p$_" } }
  $p1 = Keys $admin 1; $p2 = Keys $admin 2
  Check 'page1' $p1.Count 20
  Check 'page2' $p2.Count 5
  Check 'no overlap' (@($p1 + $p2 | Sort-Object -Unique).Count) 25
  Check 'page3' (Keys $admin 3).Count 0
  Check 'huge page' (Status '/api/drafts?page=2147483647' $admin) 200
  Check 'page=0' (Status '/api/drafts?page=0' $owner) 422
  Check 'page=-1' (Status '/api/drafts?page=-1' $owner) 422
  Check 'page=abc' (Status '/api/drafts?page=abc' $owner) 422
  Check 'anonymous' (Status '/api/drafts' $null) 401
}
