# Windows-Installer bauen (Windows mit Inno Setup; .NET nur, wenn nicht -SourceDir ein fertiges Paket nennt).
#
#   ./installer/build.ps1 [-SourceDir dist/OpenHolidayIsland-<version>-win-x64] [-OutputDir dist]
#
# Ergebnis: dist/OpenHolidayIsland-<version>-win-x64-setup.exe
param([string]$SourceDir, [string]$OutputDir, [string]$Version)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

if (-not $Version) {
    $Version = ([xml](Get-Content (Join-Path $root "Directory.Build.props"))).Project.PropertyGroup.Version
}
if (-not $OutputDir) { $OutputDir = Join-Path $root "dist" }
if (-not $SourceDir) {
    $SourceDir = Join-Path $root "dist/OpenHolidayIsland-$Version-win-x64"
    if (Test-Path $SourceDir) { Remove-Item -Recurse -Force $SourceDir }
    dotnet publish (Join-Path $root "src/OpenHolidayIsland.App") -c Release -r win-x64 --self-contained -p:DebugType=none -o $SourceDir -nologo
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Copy-Item (Join-Path $root "README.md") $SourceDir
}
$SourceDir = (Resolve-Path $SourceDir).Path
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$OutputDir = (Resolve-Path $OutputDir).Path

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe", "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { $iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source }
if (-not $iscc) { throw "Inno Setup (ISCC.exe) nicht gefunden: https://jrsoftware.org/isdl.php" }

& $iscc "/DAppVersion=$Version" "/DSourceDir=$SourceDir" "/DOutputDir=$OutputDir" (Join-Path $PSScriptRoot "OpenHolidayIsland.iss")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Installer: $OutputDir\OpenHolidayIsland-$Version-win-x64-setup.exe"
