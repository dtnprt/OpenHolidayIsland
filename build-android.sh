#!/bin/sh
# Baut die Android-Fassung (APK, nicht Original) nach dist/android/.
# Braucht ein .NET-SDK mit dem Workload "android" (dotnet workload install android) und ein Android-SDK
# (ANDROID_HOME oder ~/Android/Sdk). Ohne Workload im System-.NET: DOTNET=~/.dotnet/dotnet ./build-android.sh
set -e
cd "$(dirname "$0")"
DOTNET="${DOTNET:-dotnet}"
SDK="${ANDROID_HOME:-$HOME/Android/Sdk}"
DOTNET_ROOT="$(dirname "$(readlink -f "$(command -v "$DOTNET")")")"
export DOTNET_ROOT
"$DOTNET" build src/OpenHolidayIsland.Android -c Release -p:AndroidSdkDirectory="$SDK"
mkdir -p dist/android
cp -f src/OpenHolidayIsland.Android/bin/Release/net10.0-android/*-Signed.apk dist/android/OpenHolidayIsland.apk
echo "dist/android/OpenHolidayIsland.apk"
