#!/usr/bin/env bash
# Builds Persiana for Windows, on Windows, macOS or Linux. Needs the .NET 10 SDK.
#   scripts/build-windows.sh              # build/windows/Persiana-win-x64.zip
#   scripts/build-windows.sh win-arm64
set -euo pipefail
cd "$(dirname "$0")/.."
RID="${1:-win-x64}"; OUT="build/windows/$RID/Persiana"
rm -rf "build/windows/$RID" "build/windows/Persiana-$RID.zip"
dotnet publish windows/src/App/Persiana.csproj -c Release -r "$RID" --self-contained true -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "$OUT" -v quiet --nologo
cd "build/windows/$RID"
if command -v zip >/dev/null; then zip -qr "../Persiana-$RID.zip" Persiana; else powershell -NoProfile -Command "Compress-Archive Persiana ../Persiana-$RID.zip"; fi
ls -l "../Persiana-$RID.zip"
