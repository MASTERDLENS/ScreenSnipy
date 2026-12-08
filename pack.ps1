$ErrorActionPreference = "Stop"

[xml]$manifest = Get-Content -LiteralPath (Join-Path $PSScriptRoot "app.manifest") -Raw
$version = ([version]$manifest.assembly.assemblyIdentity.version).ToString(3) -replace '\.0$', ''

& (Join-Path $PSScriptRoot "build.ps1")
& (Join-Path $PSScriptRoot "build.ps1") -English

$buildDirectory = Join-Path $PSScriptRoot "build"
$executables = [ordered]@{
    zh = "SCREENSNIPY.exe"
    en = "SCREENSNIPY-English.exe"
}
foreach ($edition in $executables.Keys) {
    $editionDirectory = Join-Path $buildDirectory "SCREENSNIPY-$edition"
    $fileNames = $executables[$edition], "Uninstall.exe", "ScreenRecorderLib.dll", "LICENSE", "ScreenRecorderLib-LICENSE.txt"
    $files = $fileNames | ForEach-Object { Join-Path $editionDirectory $_ }
    $package = Join-Path $buildDirectory "SCREENSNIPY-v$version-windows-x64-$edition.zip"
    $temporaryPackage = "$package.$([Guid]::NewGuid()).zip"
    try {
        Compress-Archive -LiteralPath $files -DestinationPath $temporaryPackage -CompressionLevel Optimal
        Move-Item -LiteralPath $temporaryPackage -Destination $package -Force
    } finally {
        Remove-Item -LiteralPath $temporaryPackage -Force -ErrorAction SilentlyContinue
    }

    Get-FileHash -LiteralPath $package -Algorithm SHA256
}
