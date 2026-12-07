param(
    [switch]$SkipVerification
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$installDirectory = Join-Path $env:LOCALAPPDATA "Programs\MiniSnipy"
$installedExecutable = Join-Path $installDirectory "MiniSnipy.exe"
$builtExecutable = Join-Path $repoRoot "build\MiniSnipy.exe"

& (Join-Path $repoRoot "build.ps1")
if (-not $SkipVerification) {
    & (Join-Path $repoRoot "test.ps1")
}

New-Item -ItemType Directory -Force -Path $installDirectory | Out-Null

Get-Process -Name "MiniSnipy" -ErrorAction SilentlyContinue |
    Where-Object Path -eq $installedExecutable |
    Stop-Process -Force
Start-Sleep -Milliseconds 250

Copy-Item -LiteralPath $builtExecutable -Destination $installedExecutable -Force
Remove-Item -LiteralPath "$installedExecutable.bak" -Force -ErrorAction SilentlyContinue
Start-Process -FilePath $installedExecutable -WindowStyle Hidden

Write-Host "Installed and started $installedExecutable"
