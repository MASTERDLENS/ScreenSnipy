param([switch]$English)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$framework = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$outputDirectory = Join-Path $repoRoot "build"
$testName = if ($English) { "MiniSnip.English.Tests.exe" } else { "MiniSnip.Tests.exe" }
$testOutput = Join-Path $outputDirectory $testName
$languageArguments = @(if ($English) { "/define:MINISNIPY_ENGLISH" })

$references = @(
    (Join-Path $framework "System.dll"),
    (Join-Path $framework "System.Drawing.dll"),
    (Join-Path $framework "System.Windows.Forms.dll")
)

$referenceArguments = $references | ForEach-Object { "/reference:$_" }
$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $repoRoot "src") -Filter "*.cs" |
    Select-Object -ExpandProperty FullName
$testFiles = Get-ChildItem -LiteralPath (Join-Path $repoRoot "tests") -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

try {
    & (Join-Path $framework "csc.exe") `
        /nologo `
        /codepage:65001 `
        /target:exe `
        /optimize+ `
        /main:MiniSnip.Tests.TestProgram `
        "/out:$testOutput" `
        @languageArguments `
        $referenceArguments `
        $sourceFiles `
        $testFiles

    if ($LASTEXITCODE -ne 0) {
        throw "MiniSnip test build failed with exit code $LASTEXITCODE."
    }

    & $testOutput
    if ($LASTEXITCODE -ne 0) {
        throw "MiniSnip tests failed with exit code $LASTEXITCODE."
    }
}
finally {
    Remove-Item -LiteralPath $testOutput -Force -ErrorAction SilentlyContinue
}
