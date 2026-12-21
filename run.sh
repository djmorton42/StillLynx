#!/bin/bash
# Build and run the app.
# On macOS, run it from an app bundle. Reason: macOS shows the app icon in the Dock and Cmd+Tab only for a bundle.
set -e
cd "$(dirname "$0")"
if [[ "$(uname)" != Darwin ]]; then
    exec dotnet run --project StillLynx.App
fi

dotnet build StillLynx.App --nologo -v quiet
app=StillLynx.App/bin/StillLynx.app
rm -rf "$app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp -R StillLynx.App/bin/Debug/net10.0/. "$app/Contents/MacOS/"
cp StillLynx.App/macOS/Info.plist "$app/Contents/"
cp StillLynx.App/Assets/StillLynx.icns "$app/Contents/Resources/"
exec "$app/Contents/MacOS/StillLynx"
