# PDF-01 出力の可否、応答ヘッダー、監査ログ。PDF は出力先に残るので目視できる
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
. "$PSScriptRoot\Common.ps1"

Invoke-E2E -Name 'ReportPdf' -Server $Server -Port $Port -Body {
  function Pdf($id, $token, $file) {
    $m = New-Object Net.Http.HttpRequestMessage([Net.Http.HttpMethod]::Get, "$base/api/reports/$id/pdf")
    if ($token) { $m.Headers.Add('Authorization', "Bearer $token") }
    $r = $http.SendAsync($m).Result
    if ($r.IsSuccessStatusCode) {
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
  Check 'draft owner' (Pdf $rep.reportId $owner 'draft') 409
  Check 'draft other' (Pdf $rep.reportId $other 'draft') 409
  $reg = Api POST "/api/reports/$($rep.reportId)/register" $owner @{ expectedRowVersion=$rep.rowVersion; expectedCaseRowVersion=$case.rowVersion }
  Check 'v1' (Pdf $rep.reportId $other 'v1') 200
  $cor = Api PATCH "/api/reports/$($rep.reportId)" $owner @{ expectedRowVersion=$reg.reportRowVersion; workDetails='訂正後の作業内容' }
  Check 'v2' (Pdf $rep.reportId $owner 'v2') 200
  Check 'anonymous' (Pdf $rep.reportId $null 'anonymous') 401
  Check 'missing' (Pdf ([guid]::NewGuid()) $owner 'missing') 404
  $null = Api POST "/api/reports/$($rep.reportId)/void" $admin @{ expectedRowVersion=$cor.rowVersion; reason='VOID-REASON' }
  Check 'voided owner' (Pdf $rep.reportId $owner 'voided') 409
  Check 'voided admin' (Pdf $rep.reportId $admin 'voided') 409
  Invoke-Sql "UPDATE dbo.Reports SET IsDeleted=1, DeletedAt=SYSUTCDATETIME(), DeletedBy=CreatedBy"
  Check 'deleted' (Pdf $rep.reportId $admin 'deleted') 404
  Check 'audit versions' (Scalar "SELECT STRING_AGG(ReportVersion, ',') WITHIN GROUP (ORDER BY AuditId) FROM dbo.AuditLogs WHERE Action='PdfExport'") '1,2'
}
