#!/bin/bash
# Build and run the app.
# On macOS, run it from an app bundle. Reason: macOS shows the app icon in the Dock and Cmd+Tab only for a bundle.
set -e
cd "$(dirname "$0")"
if [[ "$(uname)" != Darwin ]]; then
    exec dotnet run --project FinishImageExporter.App
fi

dotnet build FinishImageExporter.App --nologo -v quiet
app=FinishImageExporter.App/bin/FinishImageExporter.app
rm -rf "$app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp -R FinishImageExporter.App/bin/Debug/net10.0/. "$app/Contents/MacOS/"
cp FinishImageExporter.App/macOS/Info.plist "$app/Contents/"
cp FinishImageExporter.App/Assets/FinishImageExporter.icns "$app/Contents/Resources/"
exec "$app/Contents/MacOS/FinishImageExporter"
