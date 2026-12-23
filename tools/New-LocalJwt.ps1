<#
.SYNOPSIS
  開発・検証専用の LocalJwt トークン (HS256) を発行する。
.EXAMPLE
  $env:LocalJwt__SigningKey = .\tools\New-LocalJwt.ps1 -NewKey
  $token = .\tools\New-LocalJwt.ps1 -Name "dev user" -Email "dev@example.com" -Admin
.NOTES
  署名鍵は環境変数 LocalJwt__SigningKey から読む。引数では受け取らない（履歴に残さないため）。
  API は Development 環境でのみ LocalJwt を受け付ける。
#>
[CmdletBinding()]
param(
    [switch]$NewKey,
    [guid]$UserId = [guid]::NewGuid(),
    [string]$Name = "local developer",
    [string]$Email = "developer@example.com",
    [switch]$Admin,
    [string]$Scope = "access_as_user",
    [string]$AdminRole = "Admin",
    [string]$Issuer = $(if ($env:LocalJwt__Issuer) { $env:LocalJwt__Issuer } else { "workreport-local" }),
    [string]$Audience = $(if ($env:LocalJwt__Audience) { $env:LocalJwt__Audience } else { "workreport-local-api" }),
    [ValidateRange(1, 720)][int]$Minutes = 60
)
$ErrorActionPreference = "Stop"

if ($NewKey) {
    $bytes = New-Object byte[] 48
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    return [Convert]::ToBase64String($bytes)
}

$key = $env:LocalJwt__SigningKey
if (-not $key -or [Text.Encoding]::UTF8.GetByteCount($key) -lt 32) {
    throw "環境変数 LocalJwt__SigningKey に 32 バイト以上の鍵を設定してください（-NewKey で生成できます）。"
}

function ConvertTo-Base64Url([byte[]]$Bytes) {
    [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}
function ConvertTo-Segment($Value) {
    ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes((ConvertTo-Json $Value -Compress)))
}

$now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$claims = [ordered]@{
    iss = $Issuer; aud = $Audience; iat = $now; nbf = $now; exp = $now + 60 * $Minutes
    sub = "$UserId"; oid = "$UserId"; name = $Name; preferred_username = $Email; email = $Email; scp = $Scope
}
if ($Admin) { $claims.roles = @($AdminRole) }

$unsigned = (ConvertTo-Segment ([ordered]@{ alg = "HS256"; typ = "JWT" })) + "." + (ConvertTo-Segment $claims)
$hmac = New-Object Security.Cryptography.HMACSHA256
$hmac.Key = [Text.Encoding]::UTF8.GetBytes($key)
$signature = ConvertTo-Base64Url ($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes($unsigned)))
"$unsigned.$signature"
