<#
.SYNOPSIS
    Downloads the pinned Android SDK Platform-Tools (adb) into native/platform-tools and verifies its SHA-256.

.DESCRIPTION
    The pin (version + url + sha256) lives in build/platform-tools.json. The archive comes straight from Google
    (dl.google.com). Never point it at "latest"; bump it deliberately after a device test.
    Only the files the app ships are kept: adb.exe, AdbWinApi.dll, AdbWinUsbApi.dll, NOTICE.txt, source.properties.
    Works with Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER Force
    Re-download even if the pinned version is already present.
#>
[CmdletBinding()]
param(
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot  = Split-Path -Parent $PSScriptRoot
$pin       = Get-Content -Raw -Path (Join-Path $PSScriptRoot 'platform-tools.json') | ConvertFrom-Json
$targetDir = Join-Path $repoRoot 'native/platform-tools'
$stampFile = Join-Path $targetDir '.pinned'
$stamp     = "platform-tools@$($pin.version) sha256:$($pin.sha256)"
$keep      = @('adb.exe', 'AdbWinApi.dll', 'AdbWinUsbApi.dll', 'NOTICE.txt', 'source.properties')

function Test-Pinned {
    (Test-Path $stampFile) -and ((Get-Content -Raw $stampFile).Trim() -eq $stamp)
}

if (-not $Force -and (Test-Pinned)) {
    Write-Host "Platform-tools $($pin.version) already present in $targetDir"
    return
}

# A parallel build can run this script once per project. The mutex keeps one run from deleting the folder while
# another copies from it. After waiting, the next run sees the stamp and stops.
$sha = [System.Security.Cryptography.SHA256]::Create()
try {
    $pathHash = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($targetDir.ToLowerInvariant()))).Replace('-', '').Substring(0, 16)
}
finally {
    $sha.Dispose()
}
$mutex = New-Object System.Threading.Mutex($false, "Global\CleanDroid-fetch-adb-$pathHash")
try {
    try {
        [void]$mutex.WaitOne()
    }
    catch [System.Threading.AbandonedMutexException] {
        # A previous run was killed while holding the lock. We own it now and redo the work.
    }

    if (-not $Force -and (Test-Pinned)) {
        Write-Host "Platform-tools $($pin.version) already present in $targetDir"
        return
    }

    $tempDir    = Join-Path ([System.IO.Path]::GetTempPath()) ("cleandroid-adb-" + [guid]::NewGuid().ToString('N'))
    $zipPath    = Join-Path $tempDir 'platform-tools.zip'
    $extractDir = Join-Path $tempDir 'x'

    New-Item -ItemType Directory -Path $tempDir | Out-Null
    try {
        Write-Host "Downloading $($pin.url)"
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $oldProgress = $ProgressPreference
        $ProgressPreference = 'SilentlyContinue'   # Invoke-WebRequest is very slow with the progress bar in PS 5.1
        try {
            Invoke-WebRequest -Uri $pin.url -OutFile $zipPath -UseBasicParsing
        }
        finally {
            $ProgressPreference = $oldProgress
        }

        # .NET instead of Get-FileHash/Expand-Archive: those are module functions that can be missing in 5.1.
        $stream = [System.IO.File]::OpenRead($zipPath)
        try {
            $hasher = [System.Security.Cryptography.SHA256]::Create()
            try {
                $actual = [BitConverter]::ToString($hasher.ComputeHash($stream)).Replace('-', '').ToLowerInvariant()
            }
            finally {
                $hasher.Dispose()
            }
        }
        finally {
            $stream.Dispose()
        }
        if ($actual -ne $pin.sha256.ToLowerInvariant()) {
            throw "SHA-256 mismatch for $($pin.url): expected $($pin.sha256), got $actual. Refusing to use it."
        }
        Write-Host "SHA-256 verified ($actual)"

        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [System.IO.Compression.ZipFile]::ExtractToDirectory($zipPath, $extractDir)

        if (Test-Path $targetDir) {
            Remove-Item -Recurse -Force $targetDir
        }
        New-Item -ItemType Directory -Path $targetDir | Out-Null
        foreach ($name in $keep) {
            $source = Join-Path $extractDir "platform-tools/$name"
            if (-not (Test-Path $source)) { throw "$name is missing in the platform-tools archive." }
            Copy-Item $source $targetDir
        }
        Set-Content -Path $stampFile -Value $stamp -Encoding ascii
        Write-Host "Platform-tools $($pin.version) ready in $targetDir"
    }
    finally {
        Remove-Item -Recurse -Force $tempDir -ErrorAction SilentlyContinue
    }
}
finally {
    $mutex.ReleaseMutex()
    $mutex.Dispose()
}
