param(
    [switch]$English,
    [switch]$SkipVerification
)

$ErrorActionPreference = "Stop"

$edition = if ($English) { "en" } else { "zh" }
$appName = if ($English) { "SCREENSNIPY-English" } else { "SCREENSNIPY" }
$installDirectory = Join-Path $env:LOCALAPPDATA "Programs\SCREENSNIPY-$edition"
$installedExecutable = Join-Path $installDirectory "$appName.exe"
$installedUninstaller = Join-Path $installDirectory "Uninstall.exe"
$buildDirectory = Join-Path $PSScriptRoot "build\SCREENSNIPY-$edition"

if (Get-Process -Name $appName, "Uninstall" -ErrorAction SilentlyContinue | Where-Object {
    $_.Path -eq $installedExecutable -or $_.Path -eq $installedUninstaller
}) {
    throw "Close SCREENSNIPY and its uninstaller before reinstalling so any recording can finish saving."
}

& (Join-Path $PSScriptRoot "build.ps1") -English:$English
if (-not $SkipVerification) {
    & (Join-Path $PSScriptRoot "test.ps1") -English:$English
}

New-Item -ItemType Directory -Force -Path $installDirectory | Out-Null
$files = "$appName.exe", "Uninstall.exe", "ScreenRecorderLib.dll", "ScreenRecorderLib-LICENSE.txt", "LICENSE"
foreach ($file in $files) {
    Copy-Item -LiteralPath (Join-Path $buildDirectory $file) -Destination $installDirectory -Force
}
Start-Process -FilePath $installedExecutable -WorkingDirectory $installDirectory -WindowStyle Hidden

Write-Host "Installed and started $installedExecutable"
