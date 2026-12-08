param([switch]$English)

$ErrorActionPreference = "Stop"

$repoRoot = $PSScriptRoot
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$edition = if ($English) { "en" } else { "zh" }
$outputDirectory = Join-Path $repoRoot "build\SCREENSNIPY-tests-$edition"
$testOutput = Join-Path $outputDirectory "SCREENSNIPY.Tests.$([Guid]::NewGuid()).exe"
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
$testFiles = Get-ChildItem -LiteralPath (Join-Path $repoRoot "tests") -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

try {
    & (Join-Path $framework "csc.exe") `
        /nologo `
        /codepage:65001 `
        /target:exe `
        /platform:x64 `
        /optimize+ `
        /main:MiniSnip.Tests.TestProgram `
        "/out:$testOutput" `
        @languageArguments `
        $referenceArguments `
        $sourceFiles `
        $testFiles

    if ($LASTEXITCODE -ne 0) {
        throw "SCREENSNIPY test build failed with exit code $LASTEXITCODE."
    }

    & $testOutput
    if ($LASTEXITCODE -ne 0) {
        throw "SCREENSNIPY tests failed with exit code $LASTEXITCODE."
    }
}
finally {
    Remove-Item -LiteralPath $testOutput -Force -ErrorAction SilentlyContinue
}
