#!/usr/bin/env bash
# OpenHolidayIsland unter Linux bauen und starten.
#
#   ./run-linux.sh [--install=PFAD] [--scenario=NAME] [--scale=N] [--nointro]
#
# Benötigt: .NET SDK 10 (dotnet). SDL3 kommt als NuGet-Paket mit.
set -euo pipefail

command -v dotnet >/dev/null || { echo "FEHLER: .NET SDK 10 fehlt, siehe https://dotnet.microsoft.com/download" >&2; exit 1; }

exec dotnet run -c Release --project "$(dirname "$(readlink -f "$0")")/src/OpenHolidayIsland.App" -- "$@"
