$ErrorActionPreference = 'Stop'

# Repository configuration
$repo = "chkrishna2001/openertool"
$binaryName = "o.exe"

# Detect Architecture
$arch = $env:PROCESSOR_ARCHITECTURE
if ($arch -eq 'AMD64') {
    $archName = 'x64'
} elseif ($arch -eq 'ARM64') {
    $archName = 'arm64'
} else {
    Write-Error "Unsupported architecture: $arch"
    exit 1
}

$assetName = "opener-windows-$archName.zip"

# The /releases/latest/download/ address needs no GitHub API call, which is rate-limited per IP.
$releaseUrl = "https://github.com/$repo/releases/latest/download"
$downloadUrl = "$releaseUrl/$assetName"

# Set up installation directory in user profile
$installDir = Join-Path $env:USERPROFILE ".opener"
if (!(Test-Path $installDir)) {
    New-Item -ItemType Directory -Path $installDir | Out-Null
}

$tempZip = Join-Path $env:TEMP "$assetName"

Write-Host "Downloading $downloadUrl..."
try {
    Invoke-WebRequest -Uri $downloadUrl -OutFile $tempZip -UseBasicParsing
}
catch {
    Write-Error "Failed to download release asset: $_"
    exit 1
}

Write-Host "Verifying checksum..."
$sumsPath = Join-Path $env:TEMP "opener-SHA256SUMS"
try {
    # Downloaded to a file: GitHub serves it as binary, so the response body is not text.
    Invoke-WebRequest -Uri "$releaseUrl/SHA256SUMS" -OutFile $sumsPath -UseBasicParsing
    $expected = Get-Content $sumsPath |
        ForEach-Object { $hash, $name = $_ -split '\s+', 2; if ($name -eq $assetName) { $hash } }
    $actual = (Get-FileHash -Path $tempZip -Algorithm SHA256).Hash
    if (-not $expected -or $expected -ne $actual) {
        throw "checksum mismatch for $assetName"
    }
}
catch {
    Remove-Item $tempZip -Force
    Write-Error "Could not verify the download, nothing was installed: $_"
    exit 1
}
finally {
    if (Test-Path $sumsPath) {
        Remove-Item $sumsPath -Force
    }
}

Write-Host "Extracting to $installDir..."
try {
    # Extract the zip file contents
    Expand-Archive -Path $tempZip -DestinationPath $installDir -Force
}
catch {
    Write-Error "Failed to extract zip archive: $_"
    exit 1
}
finally {
    if (Test-Path $tempZip) {
        Remove-Item $tempZip -Force
    }
}

# Verify binary exists after extraction
$binaryPath = Join-Path $installDir $binaryName
if (!(Test-Path $binaryPath)) {
    Write-Error "Installation failed: $binaryName not found in extracted folder."
    exit 1
}

# Add to User PATH if not already present
$userPath = [Environment]::GetEnvironmentVariable("Path", [EnvironmentVariableTarget]::User)
$pathDirs = $userPath -split ';'
if ($pathDirs -notcontains $installDir) {
    Write-Host "Adding $installDir to User PATH..."
    $newUserPath = $userPath + ";" + $installDir
    [Environment]::SetEnvironmentVariable("Path", $newUserPath, [EnvironmentVariableTarget]::User)
    # Refresh current shell path
    $env:Path = $env:Path + ";" + $installDir
}

Write-Host "Opener has been successfully installed!"
Write-Host "You can now run: o --help"
Write-Host "Note: If 'o' is not recognized, please restart your terminal window."
