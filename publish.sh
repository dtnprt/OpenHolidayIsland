#!/usr/bin/env bash
# Eigenständiges Paket bauen (ohne installiertes .NET lauffähig, ohne Spieldaten).
#
#   ./publish.sh [linux-x64|win-x64|linux-arm64|osx-arm64 ...]      Vorgabe: linux-x64
#
# Ergebnis: dist/OpenHolidayIsland-<version>-<ziel>/ und dist/OpenHolidayIsland-<version>-<ziel>.tar.gz
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)

[ $# -gt 0 ] || set -- linux-x64
for rid in "$@"; do
    out="dist/OpenHolidayIsland-$version-$rid"
    rm -rf "$out" "$out.tar.gz"
    dotnet publish src/OpenHolidayIsland.App -c Release -r "$rid" --self-contained -p:DebugType=none -o "$out" -nologo
    cp README.md "$out/"
    if [[ "$rid" == win-* ]] && command -v zip >/dev/null; then
        (cd dist && zip -qr "OpenHolidayIsland-$version-$rid.zip" "OpenHolidayIsland-$version-$rid")
        echo "Paket: $out.zip"
    else
        tar -czf "$out.tar.gz" -C dist "OpenHolidayIsland-$version-$rid"
        echo "Paket: $out.tar.gz"
    fi
done
# Prüfsummen für die Update-Prüfung des Spiels (SHA256SUMS liegt bei den Paketen im Release)
(cd dist && sha256sum OpenHolidayIsland-"$version"-*.tar.gz OpenHolidayIsland-"$version"-*.zip 2>/dev/null > SHA256SUMS)
