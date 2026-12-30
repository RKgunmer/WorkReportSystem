# e2e テストの共通処理。テスト用の DB を作成して API を起動し、終了時に両方を片付ける。
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
[Net.ServicePointManager]::DefaultConnectionLimit = 20

function Invoke-Sql($q, $d = $db) {
  sqlcmd -S $srv -E -C -b -I -f 65001 -d $d -h -1 -W -Q "SET NOCOUNT ON; $q"
  if ($LASTEXITCODE) { throw "sql failed: $q" }
}
function Scalar($q) { "$(Invoke-Sql $q)".Trim() }

function Api($method, $url, $token, $body) {
  $p = @{ Method=$method; Uri="$base$url"; Headers=@{Authorization="Bearer $token"} }
  if ($body) { $p.Body = [Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Depth 5)); $p.ContentType='application/json; charset=utf-8' }
  Invoke-RestMethod @p
}

function Status($url, $token) {
  $h = @{}; if ($token) { $h.Authorization = "Bearer $token" }
  try { [int](Invoke-WebRequest "$base$url" -Headers $h -UseBasicParsing).StatusCode } catch { [int]$_.Exception.Response.StatusCode }
}
function Check($name, $actual, $expected) {
  $script:n++
  if ("$actual" -ne "$expected") { $script:fail++; "NG $name actual=[$actual] expected=[$expected]" }
}

function Call($method, $url, $token) {
  $h = @{}; if ($token) { $h.Authorization = "Bearer $token" }
  try { $r = Invoke-WebRequest "$base$url" -Method $method -Headers $h -UseBasicParsing; return @{ code=[int]$r.StatusCode; body=$r.Content } }
  catch {
    $res = $_.Exception.Response; $text = $_.ErrorDetails.Message
    if (-not $text) { try { $st = $res.GetResponseStream(); $st.Position = 0; $text = (New-Object IO.StreamReader($st, [Text.Encoding]::UTF8)).ReadToEnd() } catch {} }
    return @{ code=[int]$res.StatusCode; body="$text" }
  }
}

function Send($method, $url, $token, $json) {
  $m = New-Object Net.Http.HttpRequestMessage((New-Object Net.Http.HttpMethod($method)), "$base$url")
  if ($token) { $m.Headers.Add('Authorization', "Bearer $token") }
  if ($json) { $m.Content = New-Object Net.Http.StringContent($json, [Text.Encoding]::UTF8, 'application/json') }
  $http.SendAsync($m)
}

function Json($o) { $o | ConvertTo-Json -Depth 5 -Compress }

# 結果を例外にせずに返す。$obj が文字列なら、そのまま本文として送る。
function Req($method, $url, $token, $obj) {
  $text = if ($null -eq $obj) { $null } elseif ($obj -is [string]) { $obj } else { Json $obj }
  $r = (Send $method $url $token $text).Result
  $body = $r.Content.ReadAsStringAsync().Result
  $json = try { $body | ConvertFrom-Json } catch { $null }
  @{ code=[int]$r.StatusCode; body=$body; json=$json; location="$($r.Headers.Location)" }
}

# -LeastPrivilege を付けると、API は role.app.sql の権限だけを持つ DB ユーザーで動く。
function Invoke-E2E {
  param([string]$Name, [string]$Server, [int]$Port, [scriptblock]$Body, [switch]$LeastPrivilege)

  $Root = (Resolve-Path "$PSScriptRoot\..\..").Path
  $srv = $Server
  $db = "WorkReport_E2E_$($Name)_$([guid]::NewGuid().ToString('N').Substring(0, 8))"
  $Out = Join-Path ([IO.Path]::GetTempPath()) "WorkReportSystem-e2e\$Name"
  $null = New-Item -ItemType Directory -Force $Out
  $dll = 'bin\Debug\net10.0\WorkReportSystem.Api.dll'
  if (-not (Test-Path "$Root\WorkReportSystem.Api\$dll")) { throw '先に dotnet build WorkReportSystem.slnx を実行してください。' }
  if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) { throw "ポート $Port は使用中です。-Port を指定してください。" }

  $names = 'ASPNETCORE_ENVIRONMENT', 'ConnectionStrings__WorkReportDb', 'Auth__Provider', 'LocalJwt__SigningKey', 'DOTNET_STARTUP_HOOKS', 'E2E_DB_USER'
  $saved = @{}; foreach ($n in $names) { $saved[$n] = [Environment]::GetEnvironmentVariable($n) }
  $script:fail = 0; $script:n = 0
  $proc = $null

  Invoke-Sql "CREATE DATABASE $db" 'master'
  # Azure SQL Database の既定に合わせる。E2E_RCSI=0 なら SQL Server の既定（無効）で実行する。
  if ($env:E2E_RCSI -ne '0') { Invoke-Sql "ALTER DATABASE $db SET READ_COMMITTED_SNAPSHOT ON; ALTER DATABASE $db SET ALLOW_SNAPSHOT_ISOLATION ON" 'master' }
  try {
    foreach ($f in 'DDLv4.sql', 'DDLv4.1.void-reason.sql', 'seed.dev.sql', 'seed.worktypes.sql') {
      sqlcmd -S $srv -E -C -b -I -f 65001 -d $db -i "$Root\$f" | Out-Null
      if ($LASTEXITCODE) { throw "apply $f" }
    }
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:ConnectionStrings__WorkReportDb = "Server=$srv;Database=$db;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
    $env:Auth__Provider = 'LocalJwt'
    $env:LocalJwt__SigningKey = & "$Root\tools\New-LocalJwt.ps1" -NewKey

    if ($LeastPrivilege) {
      $dbUser = 'workreport_e2e_app'
      sqlcmd -S $srv -E -C -b -I -f 65001 -d $db -i "$Root\role.app.sql" | Out-Null
      if ($LASTEXITCODE) { throw 'apply role.app.sql' }
      Invoke-Sql "CREATE USER [$dbUser] WITHOUT LOGIN; ALTER ROLE [workreport_app] ADD MEMBER [$dbUser];"
      dotnet build "$PSScriptRoot\RestrictedDbHook\RestrictedDbHook.csproj" --nologo -v q -nodeReuse:false -p:UseSharedCompilation=false -o "$Out\hook" | Out-Null
      if ($LASTEXITCODE) { throw 'build RestrictedDbHook' }
      $env:ConnectionStrings__WorkReportDb += ';Pooling=False'
      $env:E2E_DB_USER = $dbUser
      $env:DOTNET_STARTUP_HOOKS = "$Out\hook\RestrictedDbHook.dll"
    }

    $base = "http://localhost:$Port"
    # E2E_API_EXE に発行済みの exe を指定すると、ビルド結果の代わりにそれを確認する（32 ビット版など）。
    if ($env:E2E_API_EXE) { $exe = $env:E2E_API_EXE; $exeArgs = "--urls $base"; $dir = Split-Path $exe }
    else { $exe = 'dotnet'; $exeArgs = "$dll --urls $base"; $dir = "$Root\WorkReportSystem.Api" }
    $proc = Start-Process $exe -ArgumentList $exeArgs -WorkingDirectory $dir -PassThru -WindowStyle Hidden -RedirectStandardOutput "$Out\api.log" -RedirectStandardError "$Out\api.err"
    $ready = $false
    for ($i = 0; $i -lt 60 -and -not $ready; $i++) {
      if ($proc.HasExited) { break }
      try { Invoke-WebRequest "$base/health/ready" -UseBasicParsing | Out-Null; $ready = $true } catch { Start-Sleep -Milliseconds 500 }
    }
    if (-not $ready) { throw "API が起動しません。$Out\api.log を確認してください。" }

    $owner = & "$Root\tools\New-LocalJwt.ps1" -Name '山田 太郎'
    $other = & "$Root\tools\New-LocalJwt.ps1" -Name '他の利用者'
    $admin = & "$Root\tools\New-LocalJwt.ps1" -Name '管理者' -Admin
    $http = New-Object Net.Http.HttpClient

    $full = @{ customerName='客先'; customerContactName='担当'; postalCode='100-0001'; prefectureCode='13'; cityAddress='住所' }
    $rep = @{ workStartDate='2026-12-20'; workEndDate='2026-12-21'; machineName='M'; serialNumber='S'; manufactureYearMonth='2020-04'; controlBoxType='Standard'; controlBoxModel='CB'; workConditions='c'; requestDetails='r'; workDetails='w'; symptom='s'; cause='c'; actionTaken='a'; followUp='f'; workTypes=@(@{workTypeCode='REPAIR'}) }

    & $Body
  } finally {
    if ($proc -and -not $proc.HasExited) { Stop-Process -Id $proc.Id -Force; $proc.WaitForExit() }
    Invoke-Sql "ALTER DATABASE $db SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE $db" 'master'
    foreach ($n in $names) { [Environment]::SetEnvironmentVariable($n, $saved[$n]) }
  }

  "$Name : checks=$($script:n) failed=$($script:fail)"
  if ($script:fail) { exit 1 }
}
