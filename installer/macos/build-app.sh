#!/bin/bash
# Builds artifacts/mac/Vision.app and a zip of it. Requires the .NET SDK and the Xcode Command Line Tools.
# Set CODESIGN_IDENTITY to sign with a certificate; the default is an ad-hoc signature for local use.
set -euo pipefail
cd "$(dirname "$0")/../.."

VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
OUT=artifacts/mac
APP=$OUT/Vision.app
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

dotnet publish src/Vision.Mac -c Release --self-contained true -p:DebugType=none -o "$WORK/publish"

rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
mv "$WORK/publish/Assets" "$APP/Contents/Resources/Assets"
cp -R "$WORK/publish/" "$APP/Contents/MacOS/"
sed "s/@VERSION@/$VERSION/" installer/macos/Info.plist > "$APP/Contents/Info.plist"
cp LICENSE THIRD-PARTY-NOTICES.md "$APP/Contents/Resources/"

ICONS=$WORK/Vision.iconset
mkdir "$ICONS"
for size in 16 32 128 256; do
    sips -z $size $size src/Vision.Mac/Assets/appicon.png --out "$ICONS/icon_${size}x${size}.png" > /dev/null
done
cp "$ICONS/icon_32x32.png" "$ICONS/icon_16x16@2x.png"
cp "$ICONS/icon_256x256.png" "$ICONS/icon_128x128@2x.png"
iconutil -c icns "$ICONS" -o "$APP/Contents/Resources/Vision.icns"

codesign --force --deep --sign "${CODESIGN_IDENTITY:--}" "$APP"
codesign --verify --deep --strict "$APP"
ditto -c -k --keepParent "$APP" "$OUT/Vision-$VERSION-macos-arm64.zip"
echo "Built $APP"
