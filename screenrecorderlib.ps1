function Copy-ScreenRecorderLib {
    param(
        [Parameter(Mandatory)]
        [string]$OutputDirectory
    )

    Add-Type -AssemblyName System.IO.Compression.FileSystem

    $version = "7.0.1"
    $packageHash = "5032DB2821316391FE0322739D658BD8CE4EF059B02542E97B09FA1E47C04E84"
    $cacheDirectory = Join-Path $PSScriptRoot "build\dependencies"
    $packageName = "screenrecorderlib.$version.nupkg"
    $packagePath = Join-Path $cacheDirectory $packageName
    $packageUrl = "https://api.nuget.org/v3-flatcontainer/screenrecorderlib/$version/$packageName"

    New-Item -ItemType Directory -Force -Path $cacheDirectory, $OutputDirectory | Out-Null
    if (-not (Test-Path -LiteralPath $packagePath)) {
        $download = "$packagePath.$([Guid]::NewGuid()).tmp"
        try {
            Invoke-WebRequest -Uri $packageUrl -UseBasicParsing -OutFile $download -TimeoutSec 90
            if ((Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash -ne $packageHash) {
                throw "ScreenRecorderLib $version failed its SHA-256 check."
            }
            try {
                [IO.File]::Move($download, $packagePath)
            } catch [IO.IOException] {
                if (-not (Test-Path -LiteralPath $packagePath)) {
                    throw
                }
            }
        } finally {
            Remove-Item -LiteralPath $download -Force -ErrorAction SilentlyContinue
        }
    }

    if ((Get-FileHash -LiteralPath $packagePath -Algorithm SHA256).Hash -ne $packageHash) {
        throw "ScreenRecorderLib $version failed its SHA-256 check. Remove $packagePath and run the build again."
    }

    $files = @{
        "build/x64/ScreenRecorderLib.dll" = "ScreenRecorderLib.dll"
        "LICENSE" = "ScreenRecorderLib-LICENSE.txt"
    }
    $package = [IO.Compression.ZipFile]::OpenRead($packagePath)
    try {
        foreach ($name in $files.Keys) {
            $entry = $package.GetEntry($name)
            $destination = Join-Path $OutputDirectory $files[$name]
            $entryStream = $entry.Open()
            try {
                $entryHash = (Get-FileHash -InputStream $entryStream -Algorithm SHA256).Hash
            } finally {
                $entryStream.Dispose()
            }

            if (-not (Test-Path -LiteralPath $destination) -or
                (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $entryHash) {
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $destination, $true)
            }
        }
    } finally {
        $package.Dispose()
    }

    Join-Path $OutputDirectory "ScreenRecorderLib.dll"
}
