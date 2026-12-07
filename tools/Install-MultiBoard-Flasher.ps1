param(
    [string]$TargetDirectory = (Get-Location).Path
)

$ErrorActionPreference = "Stop"
$Repository = "https://github.com/dsr987/esp32-factory.git"
$ReleaseApi = "https://api.github.com/repos/dsr987/esp32-factory/releases/tags/multiboard-v1.1.1"
$TargetDirectory = [System.IO.Path]::GetFullPath($TargetDirectory)
$ParentDirectory = Split-Path -Parent $TargetDirectory
$SourceDirectory = Join-Path $ParentDirectory "esp32-factory-source"
$WorkDirectory = Join-Path $env:TEMP ("esp32-factory-update-" + [guid]::NewGuid().ToString("N"))
$BackupDirectory = Join-Path $TargetDirectory ("backup-before-factory-update-" + (Get-Date -Format "yyyyMMdd-HHmmss"))

function Stop-WithMessage([string]$Message) {
    Write-Host "[ERROR] $Message" -ForegroundColor Red
    exit 1
}

Write-Host "ESP32 Multi-board Auto-Flasher updater" -ForegroundColor Cyan
Write-Host "Target: $TargetDirectory"

if (-not (Test-Path -LiteralPath $TargetDirectory -PathType Container)) {
    Stop-WithMessage "Target directory does not exist."
}
if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    Stop-WithMessage "Git is not installed or not available in PATH."
}

try {
    if (Test-Path -LiteralPath $SourceDirectory) {
        if (-not (Test-Path -LiteralPath (Join-Path $SourceDirectory ".git"))) {
            Stop-WithMessage "$SourceDirectory exists but is not a Git repository. Rename or remove it first."
        }
        git -C $SourceDirectory fetch --prune origin
        if ($LASTEXITCODE -ne 0) { Stop-WithMessage "git fetch failed." }
        git -C $SourceDirectory pull --ff-only
        if ($LASTEXITCODE -ne 0) { Stop-WithMessage "git pull failed. Resolve local changes in the source clone first." }
    }
    else {
        git clone --depth 1 $Repository $SourceDirectory
        if ($LASTEXITCODE -ne 0) { Stop-WithMessage "git clone failed." }
    }

    New-Item -ItemType Directory -Path $WorkDirectory -Force | Out-Null
    $release = Invoke-RestMethod -Uri $ReleaseApi -Headers @{ "User-Agent" = "ESP32-Auto-Flasher-Updater" }
    $asset = $release.assets | Where-Object { $_.name -eq "ESP32-MultiBoard-Factory.zip" } | Select-Object -First 1
    if (-not $asset) {
        Stop-WithMessage "The multi-board release exists but its ZIP asset is missing. Run the Build Multi-board Factory workflow with Publish release enabled."
    }

    $archive = Join-Path $WorkDirectory $asset.name
    Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $archive
    Expand-Archive -LiteralPath $archive -DestinationPath $WorkDirectory -Force

    $required = @(
        "ESP32-Auto-Flasher.bat",
        "boot_app0.bin",
        "factory-basic.bin",
        "factory-extended.bin",
        "factory-esp32c3-basic.bin",
        "factory-esp32c3-extended.bin",
        "factory-esp32s3-basic.bin",
        "factory-esp32s3-extended.bin",
        "SHA256SUMS.txt"
    )
    foreach ($name in $required) {
        if (-not (Test-Path -LiteralPath (Join-Path $WorkDirectory $name) -PathType Leaf)) {
            Stop-WithMessage "Release package is incomplete: missing $name."
        }
    }

    $checksumLines = Get-Content -LiteralPath (Join-Path $WorkDirectory "SHA256SUMS.txt")
    foreach ($line in $checksumLines) {
        if ($line -match '^([0-9a-fA-F]{64})\s+\*?(.+)$') {
            $file = Join-Path $WorkDirectory $Matches[2].Replace("/", [IO.Path]::DirectorySeparatorChar)
            if (Test-Path -LiteralPath $file -PathType Leaf) {
                $actual = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
                if ($actual -ne $Matches[1]) { Stop-WithMessage "Checksum mismatch: $file" }
            }
        }
    }

    New-Item -ItemType Directory -Path $BackupDirectory -Force | Out-Null
    $copyFiles = @(
        "ESP32-Auto-Flasher.bat",
        "boot_app0.bin",
        "factory-basic.bin",
        "factory-extended.bin",
        "factory-esp32c3-basic.bin",
        "factory-esp32c3-extended.bin",
        "factory-esp32s3-basic.bin",
        "factory-esp32s3-extended.bin",
        "README-flasher.md",
        "SHA256SUMS.txt"
    )

    foreach ($name in $copyFiles) {
        $destination = Join-Path $TargetDirectory $name
        if (Test-Path -LiteralPath $destination -PathType Leaf) {
            Copy-Item -LiteralPath $destination -Destination $BackupDirectory -Force
        }
        Copy-Item -LiteralPath (Join-Path $WorkDirectory $name) -Destination $TargetDirectory -Force
    }

    $sourcePartitions = Join-Path $WorkDirectory "partitions"
    $targetPartitions = Join-Path $TargetDirectory "partitions"
    if (Test-Path -LiteralPath $targetPartitions) {
        Copy-Item -LiteralPath $targetPartitions -Destination $BackupDirectory -Recurse -Force
        Remove-Item -LiteralPath $targetPartitions -Recurse -Force
    }
    Copy-Item -LiteralPath $sourcePartitions -Destination $targetPartitions -Recurse -Force

    Write-Host ""
    Write-Host "[OK] Multi-board Factory package updated." -ForegroundColor Green
    Write-Host "Backup: $BackupDirectory"
    Write-Host "Preserved: arduino-cli.exe and active_board/active_flash_size/active_layout settings."
    Write-Host "Source clone: $SourceDirectory"
}
catch {
    Write-Host "[ERROR] $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "If files were already copied, restore them from: $BackupDirectory"
    exit 1
}
finally {
    if (Test-Path -LiteralPath $WorkDirectory) {
        Remove-Item -LiteralPath $WorkDirectory -Recurse -Force -ErrorAction SilentlyContinue
    }
}
