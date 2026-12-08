param([switch]$English)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$framework = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$outputDirectory = Join-Path $repoRoot "build"
$outputName = if ($English) { "MiniSnipy-English" } else { "MiniSnipy" }
$output = Join-Path $outputDirectory "$outputName.exe"
$languageArguments = @(if ($English) { "/define:MINISNIPY_ENGLISH" })

$references = @(
    (Join-Path $framework "System.dll"),
    (Join-Path $framework "System.Drawing.dll"),
    (Join-Path $framework "System.Windows.Forms.dll")
)

$referenceArguments = $references | ForEach-Object { "/reference:$_" }
$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $repoRoot "src") -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null
Remove-Item -LiteralPath (Join-Path $outputDirectory "$outputName.pdb") -Force -ErrorAction SilentlyContinue

& (Join-Path $framework "csc.exe") `
    /nologo `
    /codepage:65001 `
    /target:winexe `
    /optimize+ `
    "/resource:$(Join-Path $repoRoot 'LICENSE'),MiniSnipy.LICENSE" `
    "/win32manifest:$(Join-Path $repoRoot 'app.manifest')" `
    "/out:$output" `
    @languageArguments `
    $referenceArguments `
    $sourceFiles

if ($LASTEXITCODE -ne 0) {
    throw "MiniSnipy build failed with exit code $LASTEXITCODE."
}

Write-Host "Built $output"
