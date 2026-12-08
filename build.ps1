param([switch]$English)

$ErrorActionPreference = "Stop"

$repoRoot = $PSScriptRoot
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$edition = if ($English) { "en" } else { "zh" }
$outputDirectory = Join-Path $repoRoot "build\SCREENSNIPY-$edition"
$outputName = if ($English) { "SCREENSNIPY-English" } else { "SCREENSNIPY" }
$output = Join-Path $outputDirectory "$outputName.exe"
$uninstaller = Join-Path $outputDirectory "Uninstall.exe"
$icon = Join-Path $repoRoot "assets\SCREENSNIPY.ico"
$languageArguments = @(if ($English) { "/define:MINISNIPY_ENGLISH" })

. (Join-Path $repoRoot "screenrecorderlib.ps1")
$recordingLibrary = Copy-ScreenRecorderLib -OutputDirectory $outputDirectory

$winMetadata = Join-Path $env:WINDIR "System32\WinMetadata"
$runtimeFacade = Join-Path $env:WINDIR "Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll"
$ocrReferences = "Windows.Media.winmd", "Windows.Graphics.winmd", "Windows.Foundation.winmd",
    "Windows.Globalization.winmd", "Windows.Storage.winmd" | ForEach-Object { Join-Path $winMetadata $_ }

$references = @(
    (Join-Path $framework "System.dll"),
    (Join-Path $framework "System.Drawing.dll"),
    (Join-Path $framework "System.Windows.Forms.dll"),
    $recordingLibrary,
    $runtimeFacade
) + $ocrReferences

$referenceArguments = $references | ForEach-Object { "/reference:$_" }
$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $repoRoot "src") -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

& (Join-Path $framework "csc.exe") `
    /nologo `
    /codepage:65001 `
    /target:winexe `
    /platform:x64 `
    /optimize+ `
    "/resource:$(Join-Path $repoRoot 'LICENSE'),SCREENSNIPY.LICENSE" `
    "/win32manifest:$(Join-Path $repoRoot 'app.manifest')" `
    "/win32icon:$icon" `
    "/out:$output" `
    @languageArguments `
    $referenceArguments `
    $sourceFiles

if ($LASTEXITCODE -ne 0) {
    throw "SCREENSNIPY build failed with exit code $LASTEXITCODE."
}

Copy-Item -LiteralPath (Join-Path $repoRoot "LICENSE") -Destination $outputDirectory

$fileManifest = Join-Path $outputDirectory "uninstall-files.txt"
$ownedFiles = "$outputName.exe", "ScreenRecorderLib.dll", "LICENSE", "ScreenRecorderLib-LICENSE.txt"
$ownedFiles | ForEach-Object {
    $_ + "|" + (Get-FileHash -LiteralPath (Join-Path $outputDirectory $_) -Algorithm SHA256).Hash
} | Set-Content -LiteralPath $fileManifest -Encoding ASCII

& (Join-Path $framework "csc.exe") `
    /nologo `
    /codepage:65001 `
    /target:winexe `
    /platform:x64 `
    /optimize+ `
    "/reference:$(Join-Path $framework 'System.Windows.Forms.dll')" `
    "/resource:$fileManifest,SCREENSNIPY.UninstallFiles" `
    "/win32manifest:$(Join-Path $repoRoot 'app.manifest')" `
    "/win32icon:$icon" `
    "/out:$uninstaller" `
    @languageArguments `
    (Join-Path $repoRoot 'src\UiText.cs') `
    (Join-Path $repoRoot 'uninstall\Program.cs')

if ($LASTEXITCODE -ne 0) {
    throw "SCREENSNIPY uninstaller build failed with exit code $LASTEXITCODE."
}

Write-Host "Built $output and $uninstaller"
