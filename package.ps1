param(
    [Parameter(Mandatory = $true)]
    [string]$Managed,
    [string]$Csc = "csc.exe",
    [string]$Version = "1.0.0v"
)

# Builds the release (no key images) variant and packs dist\YZkv.zip
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

& (Join-Path $root "build.ps1") -Managed $Managed -Csc $Csc -NoImages
if ($LASTEXITCODE -ne 0) { throw "build failed" }

$stage = Join-Path $root "dist\YZkv"
if (Test-Path (Join-Path $root "dist")) { Remove-Item (Join-Path $root "dist") -Recurse -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

Copy-Item (Join-Path $root "out-noimages\YZkv.dll") $stage -Force
Copy-Item (Join-Path $root "Info.json") $stage -Force

$zip = Join-Path $root "dist\YZkv.zip"
Compress-Archive -Path $stage -DestinationPath $zip -Force

Write-Host "packed: $zip"
Write-Host "release: tag $Version, asset name YZkv.zip"
