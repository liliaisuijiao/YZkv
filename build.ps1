param(
    [Parameter(Mandatory = $true)]
    [string]$Managed,
    [string]$Csc = "csc.exe",
    [switch]$NoImages,
    [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

if ([string]::IsNullOrEmpty($OutDir)) {
    $OutDir = if ($NoImages) { "out-noimages" } else { "out" }
}
$outDirPath = if ([System.IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $root $OutDir }
$dll = Join-Path $outDirPath "YZkv.dll"

$sources = Get-ChildItem (Join-Path $root "src") -Filter *.cs | ForEach-Object { $_.FullName }
if ($sources.Count -eq 0) { throw "no sources found in src\" }

if (-not (Test-Path (Join-Path $Managed "UnityModManager\UnityModManager.dll"))) {
    throw "UnityModManager.dll not found under '$Managed'. Pass -Managed <game>_Data\Managed"
}

$refs = @(
    "mscorlib.dll", "System.dll", "System.Core.dll", "System.Xml.dll", "netstandard.dll",
    "UnityEngine.dll", "UnityEngine.CoreModule.dll", "UnityEngine.IMGUIModule.dll",
    "UnityEngine.InputLegacyModule.dll", "UnityEngine.ImageConversionModule.dll",
    "UnityEngine.TextRenderingModule.dll", "UnityEngine.UIModule.dll",
    "Newtonsoft.Json.dll", "UnityModManager\UnityModManager.dll"
) | ForEach-Object { "/r:`"$Managed\$_`"" }

New-Item -ItemType Directory -Force -Path $outDirPath | Out-Null

$args = @(
    "/nologo", "/target:library", "/platform:anycpu", "/langversion:7.3", "/codepage:65001",
    "/nostdlib+", "/optimize+", "/debug-", "/deterministic",
    "/out:`"$dll`""
) + $refs + $sources

if ($NoImages) {
    $args += "/define:DMNV_NO_IMAGES"
    Write-Host "mode: release (no key images)"
} else {
    Write-Host "mode: full (key images enabled)"
}

& $Csc @args
if ($LASTEXITCODE -ne 0) { throw "compile failed: $LASTEXITCODE" }

Copy-Item (Join-Path $root "Info.json") $outDirPath -Force
Write-Host "built: $dll"
