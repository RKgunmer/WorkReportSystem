# PDF-01 出力の可否、応答ヘッダー、監査ログ。PDF は出力先に残るので目視できる
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'ReportPdf' -Server $Server -Port $Port -Body {
  function Pdf($id, $token, $file) {
    $m = New-Object Net.Http.HttpRequestMessage([Net.Http.HttpMethod]::Get, "$base/api/reports/$id/pdf")
    if ($token) { $m.Headers.Add('Authorization', "Bearer $token") }
    $r = $http.SendAsync($m).Result
    if ($r.IsSuccessStatusCode) {
      $script:fileName = $r.Content.Headers.ContentDisposition.FileNameStar
      $bytes = $r.Content.ReadAsByteArrayAsync().Result
      [IO.File]::WriteAllBytes("$Out\$file.pdf", $bytes)
      Check "$file type" $r.Content.Headers.ContentType.MediaType 'application/pdf'
      Check "$file magic" ([Text.Encoding]::ASCII.GetString($bytes, 0, 4)) '%PDF'
      Check "$file no-store" $r.Headers.CacheControl.NoStore $true
    }
    [int]$r.StatusCode
  }
  $case = Api POST '/api/cases' $owner @{ customerName='株式会社テスト/製作所'; customerDepartment='保全課'; customerContactName='髙橋 花子'; postalCode='100-0001'; prefectureCode='13'; cityAddress='千代田区千代田1-1'; phoneNumber='03-0000-0000' }
  $long = (1..120 | ForEach-Object { "$_ 行目: 長い作業内容の改ページ確認です。" }) -join "`n"
  $rep = Api POST "/api/cases/$($case.caseId)/reports" $owner @{ workStartDate='2026-12-20'; workEndDate='2026-12-21'; machineName='プレス機:A-1'; serialNumber='SN-001'; manufactureYearMonth='2020-04'; controlBoxType='Standard'; controlBoxModel='CB-9'; workConditions='屋内'; requestDetails='異音の調査'; workDetails=$long; symptom='異音 ① 🔧'; cause='ベアリング摩耗'; actionTaken='交換'; followUp='半年後に点検'; privateMemo='SECRET-MEMO-社内'; workTypes=@(@{workTypeCode='REPAIR'}, @{workTypeCode='OTHER'; otherText='清掃'}) }
  Check 'draft owner' (Pdf $rep.reportId $owner 'draft') 200
  Check 'draft file name' $script:fileName "DRAFT_$($rep.reportId.Replace('-', '').Substring(0, 8)).pdf"
  Check 'draft admin' (Pdf $rep.reportId $admin 'draft-admin') 200
  Check 'draft other' (Pdf $rep.reportId $other 'draft-other') 403
  # 親の下書きを見られない利用者には、子の作成者でも客先情報を出さない（通常の操作では作れない状態）
  $otherId = (Api GET '/api/me' $other).userId
  Invoke-Sql "UPDATE dbo.Reports SET CreatedBy='$otherId' WHERE ReportId='$($rep.reportId)'"
  Check 'draft parent of another' (Pdf $rep.reportId $other 'draft-parent') 403
  Invoke-Sql "UPDATE r SET CreatedBy=c.CreatedBy FROM dbo.Reports r JOIN dbo.WorkCases c ON c.CaseId=r.CaseId WHERE r.ReportId='$($rep.reportId)'"
  $rep = Api GET "/api/reports/$($rep.reportId)" $owner   # 上の直接更新で変わった rowVersion を取り直す
  $empty = Api POST "/api/cases/$($case.caseId)/reports" $owner @{ machineName='途中' }
  Check 'draft with blanks' (Pdf $empty.reportId $owner 'draft-blank') 200
  $reg = Api POST "/api/reports/$($rep.reportId)/register" $owner @{ expectedRowVersion=$rep.rowVersion; expectedCaseRowVersion=$case.rowVersion }
  Check 'v1' (Pdf $rep.reportId $other 'v1') 200
  $cor = Api PATCH "/api/reports/$($rep.reportId)" $owner @{ expectedRowVersion=$reg.reportRowVersion; workDetails='訂正後の作業内容' }
  Check 'v2' (Pdf $rep.reportId $owner 'v2') 200
  # プロパティの作成者は、出力した利用者ではなく報告書の作成者。
  $hex = -join ([Text.Encoding]::BigEndianUnicode.GetBytes('山田 太郎') | ForEach-Object { $_.ToString('X2') })
  foreach ($f in 'v1', 'draft-admin') { Check "$f author" ([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$Out\$f.pdf")) -match "/Author\s*<FEFF$hex>") $true }
  Check 'anonymous' (Pdf $rep.reportId $null 'anonymous') 401
  Check 'missing' (Pdf ([guid]::NewGuid()) $owner 'missing') 404
  $null = Api POST "/api/reports/$($rep.reportId)/void" $admin @{ expectedRowVersion=$cor.rowVersion; reason='VOID-REASON' }
  Check 'voided owner' (Pdf $rep.reportId $owner 'voided') 409
  Check 'voided admin' (Pdf $rep.reportId $admin 'voided') 409
  Invoke-Sql "UPDATE dbo.Reports SET IsDeleted=1, DeletedAt=SYSUTCDATETIME(), DeletedBy=CreatedBy"
  Check 'deleted' (Pdf $rep.reportId $admin 'deleted') 404
  Check 'audit versions' (Scalar "SELECT STRING_AGG(ISNULL(CONVERT(varchar(10), ReportVersion), 'NULL'), ',') WITHIN GROUP (ORDER BY AuditId) FROM dbo.AuditLogs WHERE Action='PdfExport'") 'NULL,NULL,NULL,1,2'

  # 失敗は監査ログではなくアプリケーションログに残る。401 は PDF の処理に入る前に拒否するため含まない
  Invoke-Sql "UPDATE dbo.Reports SET IsDeleted=0, DeletedAt=NULL, DeletedBy=NULL"
  Invoke-Sql "EXEC('CREATE TRIGGER dbo.tr_fail ON dbo.AuditLogs AFTER INSERT AS THROW 50000, ''x'', 1;')"
  Check 'audit failure' (Pdf $empty.reportId $owner 'audit-failure') 500
  Start-Sleep -Milliseconds 500
  $log = Get-Content "$Out\api.log" -Encoding utf8 | Where-Object { $_ -match 'PdfExport failed' }
  $reasons = @($log | ForEach-Object { if ($_ -match "ReportId=\S+ UserId=\S+ Reason=(\w+) TraceId=\S+") { $Matches[1] } })
  Check 'failure log' ($reasons -join ',') 'ForbiddenException,ForbiddenException,NotFoundException,InvalidStateException,InvalidStateException,NotFoundException,DbUpdateException'
}
