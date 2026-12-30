# すべての e2e テストを順に実行する。1 件でも失敗すれば終了コード 1。
param([string]$Server = '.\SQLEXPRESS', [int]$Port = 5399)
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
dotnet build "$root\WorkReportSystem.slnx"
if ($LASTEXITCODE) { exit 1 }

# テストごとに別のプロセスで実行し、状態が持ち越されないようにする。
$failed = @()
foreach ($test in Get-ChildItem $PSScriptRoot -Filter *.test.ps1 | Sort-Object Name) {
  "== $($test.Name)"
  powershell -NoProfile -ExecutionPolicy Bypass -File $test.FullName -Server $Server -Port $Port
  if ($LASTEXITCODE) { $failed += $test.Name }
}
if ($failed) { "FAILED: $($failed -join ', ')"; exit 1 }
'ALL PASSED'
