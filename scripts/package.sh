#!/usr/bin/env bash
# Builds a self-contained package of the application and its command-line tool for one platform: the .NET runtime
# is included, so the computer that runs them needs nothing installed.
#
#   scripts/package.sh <runtime> <output folder>      for example: scripts/package.sh win-x64 dist
#
# Runtimes: win-x64, linux-x64, osx-x64, osx-arm64. Windows gets a .zip with the program, Linux a .tar.gz, and
# macOS a .zip with an application bundle (not signed: see the README).
set -euo pipefail

rid="$1"
out="$2"
version="$(tr -d '[:space:]' < VERSION)"
name="csv-excel-toolbox-v${version}-${rid}"
stage="$(mktemp -d)"

# Publishing for one runtime rewrites the package lock files for that runtime. Keep the committed ones and put them
# back afterwards, so that the next locked restore still works.
mkdir -p "$stage/locks"
cp src/CsvExcelToolbox.App/packages.lock.json "$stage/locks/app.json"
cp src/CsvExcelToolbox.Cli/packages.lock.json "$stage/locks/cli.json"
cp src/CsvExcelToolbox.Core/packages.lock.json "$stage/locks/core.json"
cleanup() {
  cp "$stage/locks/app.json" src/CsvExcelToolbox.App/packages.lock.json
  cp "$stage/locks/cli.json" src/CsvExcelToolbox.Cli/packages.lock.json
  cp "$stage/locks/core.json" src/CsvExcelToolbox.Core/packages.lock.json
  rm -rf "$stage"
}
trap cleanup EXIT

publish() {
  dotnet publish "$1" -c Release -r "$rid" --self-contained \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
    -p:DebugType=none -p:RestoreLockedMode=false -o "$2"
}
publish src/CsvExcelToolbox.App/CsvExcelToolbox.App.csproj "$stage/publish"
publish src/CsvExcelToolbox.Cli/CsvExcelToolbox.Cli.csproj "$stage/publish-cli"
# Debug symbols of the native libraries and the API documentation are not needed to run the programs.
find "$stage/publish" "$stage/publish-cli" \( -name '*.pdb' -o -name '*.xml' \) -delete

mkdir -p "$stage/$name" "$out"
out="$(cd "$out" && pwd)"
cp README.md LICENSE CHANGELOG.md THIRD-PARTY-NOTICES.txt "$stage/$name/"
cp -r samples "$stage/$name/samples"
# The command-line tool is one file, beside the app.
cp -r "$stage/publish-cli/." "$stage/$name/"

case "$rid" in
  osx-*)
    app="$stage/$name/CSV and Excel Toolbox.app"
    mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
    cp -r "$stage/publish/." "$app/Contents/MacOS/"
    chmod +x "$app/Contents/MacOS/CsvExcelToolbox"
    sed "s/VERSION/${version}/g" packaging/macos/Info.plist > "$app/Contents/Info.plist"
    cp packaging/macos/AppIcon.icns "$app/Contents/Resources/AppIcon.icns"
    # Apple Silicon runs only signed code. Without a developer certificate the bundle gets an ad-hoc signature,
    # which macOS accepts after the user allows the app once (see the README). Needs a Mac.
    if command -v codesign > /dev/null; then
      codesign --force --deep --sign - "$app"
      codesign --verify --deep --strict "$app"
      codesign --force --sign - "$stage/$name/csv-toolbox"
      codesign --verify --strict "$stage/$name/csv-toolbox"
    elif [ "$rid" = "osx-arm64" ]; then
      echo "osx-arm64 must be packaged on macOS so that the bundle can be signed." >&2
      exit 1
    fi
    chmod +x "$stage/$name/csv-toolbox"
    (cd "$stage" && zip -qry "$out/$name.zip" "$name")
    ;;
  linux-*)
    cp -r "$stage/publish/." "$stage/$name/"
    chmod +x "$stage/$name/CsvExcelToolbox" "$stage/$name/csv-toolbox"
    tar -C "$stage" -czf "$out/$name.tar.gz" "$name"
    ;;
  win-*)
    cp -r "$stage/publish/." "$stage/$name/"
    (cd "$stage" && zip -qr "$out/$name.zip" "$name")
    ;;
  *)
    echo "Unknown runtime: $rid" >&2
    exit 1
    ;;
esac

ls -l "$out"
