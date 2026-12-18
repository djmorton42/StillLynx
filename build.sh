#!/bin/bash
# Builds the Windows and macOS packages in dist/:
#   FinishImageExporter-<version>-windows-x64.zip  FinishImageExporter.exe (one file that includes .NET), README.txt, LICENSE.txt
#   FinishImageExporter-<version>-macos-arm64.zip  FinishImageExporter.app (includes .NET, for Apple Silicon), README.txt, LICENSE.txt
# Usage: ./build.sh [version]. Without a version, the packages have the version in Directory.Build.props.
# The tests run first; SKIP_TESTS=1 ./build.sh skips them.
# Best run on macOS: elsewhere the macOS app is built but not signed, and macOS will not start an unsigned Apple Silicon app.
set -euo pipefail
cd "$(dirname "$0")"

version=${1:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)}
name=FinishImageExporter
project=FinishImageExporter.App
dist=dist
work=$dist/work

rm -rf "$dist"
mkdir -p "$work"

if [[ "${SKIP_TESTS:-}" != 1 ]]; then
    echo "== Tests"
    dotnet test --nologo
fi

publish() { # runtime, output folder, extra properties...
    local runtime=$1 output=$2
    shift 2
    echo "== Publish $runtime"
    dotnet publish "$project" --nologo \
        --configuration Release \
        --runtime "$runtime" \
        --self-contained true \
        --output "$output" \
        -p:Version="$version" \
        -p:DebugType=none \
        "$@"
}

zip_folder() { # folder to zip (its parent is the working folder), zip file, "mac" to keep extended attributes
    local folder=$1 zip=$2 keep=${3:-}
    if command -v ditto >/dev/null; then
        # ditto keeps the symbolic links and permissions of an app bundle.
        if [[ $keep == mac ]]; then
            # With extended attributes. Reason: codesign keeps the signatures of the .dll files in them; unzipping on a Mac restores them.
            ditto -c -k --keepParent "$folder" "$zip"
        else
            # Without. Reason: they become ._ files in the zip.
            ditto -c -k --norsrc --noextattr --noqtn --keepParent "$folder" "$zip"
        fi
    elif command -v zip >/dev/null; then
        (cd "$(dirname "$folder")" && zip -qry "$OLDPWD/$zip" "$(basename "$folder")")
    else
        powershell -NoProfile -Command "Compress-Archive -Path '$folder' -DestinationPath '$zip'"
    fi
}

# Windows: one exe. Reason: the operators copy one file; no install.
windows=$work/$name-$version-windows-x64
publish win-x64 "$work/publish-win" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
mkdir -p "$windows"
cp "$work/publish-win/$name.exe" "$windows/$name.exe"
cp packaging/README.txt "$windows/README.txt"
cp LICENSE "$windows/LICENSE.txt"
zip_folder "$windows" "$dist/$name-$version-windows-x64.zip"

# macOS: an app bundle. Reason: macOS shows the icon in the Dock and Cmd+Tab only for a bundle.
mac=$work/$name-$version-macos-arm64
app=$mac/$name.app
publish osx-arm64 "$work/publish-mac" -p:UseAppHost=true
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp -R "$work/publish-mac/." "$app/Contents/MacOS/"
sed "s:<string>0\.1\.0</string>:<string>$version</string>:g" "$project/macOS/Info.plist" > "$app/Contents/Info.plist"
cp "$project/Assets/$name.icns" "$app/Contents/Resources/"
chmod +x "$app/Contents/MacOS/$name"
if command -v codesign >/dev/null; then
    # Ad-hoc signature: Apple Silicon runs only signed code. It is not a Developer ID, so Gatekeeper asks once (README.txt).
    codesign --force --deep --sign - "$app"
else
    echo "warning: codesign not found; the macOS app is not signed and will not start on Apple Silicon." >&2
fi
cp packaging/README.txt "$mac/README.txt"
cp LICENSE "$mac/LICENSE.txt"
zip_folder "$mac" "$dist/$name-$version-macos-arm64.zip" mac

rm -rf "$work"
echo "== Packages"
ls -l "$dist"
