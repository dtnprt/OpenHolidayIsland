# Eigenstaendiges Paket bauen (ohne installiertes .NET lauffaehig, ohne Spieldaten).
#
#   ./publish.ps1 [-Runtime win-x64]
#
# Ergebnis: dist/OpenHolidayIsland-<version>-<ziel>/ und dist/OpenHolidayIsland-<version>-<ziel>.zip
param([string]$Runtime = "win-x64")
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$version = ([xml](Get-Content Directory.Build.props)).Project.PropertyGroup.Version
$out = "dist/OpenHolidayIsland-$version-$Runtime"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
dotnet publish src/OpenHolidayIsland.App -c Release -r $Runtime --self-contained -p:DebugType=none -o $out -nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Copy-Item README.md $out
Compress-Archive -Force -Path $out -DestinationPath "$out.zip"
Write-Host "Paket: $out.zip"
