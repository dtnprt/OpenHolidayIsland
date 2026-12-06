#!/usr/bin/env bash
# Eigenständiges Paket bauen (ohne installiertes .NET lauffähig, ohne Spieldaten).
#
#   ./publish.sh [linux-x64|win-x64|linux-arm64|osx-arm64 ...]      Vorgabe: linux-x64
#
# Ergebnis: dist/OpenHolidayIsland-<ziel>/ und dist/OpenHolidayIsland-<ziel>.tar.gz
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"

[ $# -gt 0 ] || set -- linux-x64
for rid in "$@"; do
    out="dist/OpenHolidayIsland-$rid"
    rm -rf "$out" "$out.tar.gz"
    dotnet publish src/OpenHolidayIsland.App -c Release -r "$rid" --self-contained -p:DebugType=none -o "$out" -nologo
    cp README.md "$out/"
    tar -czf "$out.tar.gz" -C dist "OpenHolidayIsland-$rid"
    echo "Paket: $out.tar.gz"
done
