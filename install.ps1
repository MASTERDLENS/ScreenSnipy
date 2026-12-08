param(
    [switch]$English,
    [switch]$SkipVerification
)

$ErrorActionPreference = "Stop"

$edition = if ($English) { "en" } else { "zh" }
$appName = if ($English) { "SCREENSNIPY-English" } else { "SCREENSNIPY" }
$installDirectory = Join-Path $env:LOCALAPPDATA "Programs\SCREENSNIPY-$edition"
$installedExecutable = Join-Path $installDirectory "$appName.exe"
$buildDirectory = Join-Path $PSScriptRoot "build\SCREENSNIPY-$edition"

if (Get-Process -Name $appName -ErrorAction SilentlyContinue | Where-Object Path -eq $installedExecutable) {
    throw "Close SCREENSNIPY before reinstalling so it can finish saving any recording."
}

& (Join-Path $PSScriptRoot "build.ps1") -English:$English
if (-not $SkipVerification) {
    & (Join-Path $PSScriptRoot "test.ps1") -English:$English
}

New-Item -ItemType Directory -Force -Path $installDirectory | Out-Null
$files = "$appName.exe", "ScreenRecorderLib.dll", "ScreenRecorderLib-LICENSE.txt", "LICENSE"
foreach ($file in $files) {
    Copy-Item -LiteralPath (Join-Path $buildDirectory $file) -Destination $installDirectory -Force
}
Start-Process -FilePath $installedExecutable -WorkingDirectory $installDirectory -WindowStyle Hidden

Write-Host "Installed and started $installedExecutable"
