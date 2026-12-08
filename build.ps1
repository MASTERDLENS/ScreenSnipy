param([switch]$English)

$ErrorActionPreference = "Stop"

$repoRoot = $PSScriptRoot
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$edition = if ($English) { "en" } else { "zh" }
$outputDirectory = Join-Path $repoRoot "build\SCREENSNIPY-$edition"
$outputName = if ($English) { "SCREENSNIPY-English" } else { "SCREENSNIPY" }
$output = Join-Path $outputDirectory "$outputName.exe"
$languageArguments = @(if ($English) { "/define:MINISNIPY_ENGLISH" })

. (Join-Path $repoRoot "screenrecorderlib.ps1")
$recordingLibrary = Copy-ScreenRecorderLib -OutputDirectory $outputDirectory

$references = @(
    (Join-Path $framework "System.dll"),
    (Join-Path $framework "System.Drawing.dll"),
    (Join-Path $framework "System.Windows.Forms.dll"),
    $recordingLibrary
)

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
    "/out:$output" `
    @languageArguments `
    $referenceArguments `
    $sourceFiles

if ($LASTEXITCODE -ne 0) {
    throw "SCREENSNIPY build failed with exit code $LASTEXITCODE."
}

Copy-Item -LiteralPath (Join-Path $repoRoot "LICENSE") -Destination $outputDirectory
Write-Host "Built $output"
