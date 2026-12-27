#!/bin/bash
# Builds the release app into ./dist.
#   ./scripts/build.sh [version]        needs Xcode and XcodeGen (brew install xcodegen)
set -euo pipefail
cd "$(dirname "$0")/.."
VERSION="${1:-}"
rm -rf dist && mkdir -p dist
xcodegen generate --quiet
xcodebuild -project Persiana.xcodeproj -scheme Persiana -configuration Release -derivedDataPath build -destination 'generic/platform=macOS' \
  ARCHS=arm64 ${VERSION:+MARKETING_VERSION="$VERSION"} -quiet build
APP=dist/Persiana.app
ditto build/Build/Products/Release/Persiana.app "$APP"
# Ad-hoc unless PERSIANA_SIGN names a certificate (scripts/install.sh does that for this Mac only).
codesign --force --options runtime --sign "${PERSIANA_SIGN:--}" "$APP"
codesign --verify --deep --strict "$APP"
ditto -c -k --keepParent "$APP" dist/Persiana.zip
echo "Persiana $(defaults read "$PWD/$APP/Contents/Info" CFBundleShortVersionString)"
