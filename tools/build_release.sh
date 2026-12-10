#!/usr/bin/env bash
# Builds the program, the setup and the portable ZIP into dist/.
# Needs: .NET SDK 8+, zip. Run from anywhere: tools/build_release.sh
set -euo pipefail
cd "$(dirname "$0")/.."

VER=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/RobocopyUI.csproj | head -1)
[ -n "$VER" ] || { echo "Version not found in src/RobocopyUI.csproj" >&2; exit 1; }
echo "== HPC Copy&Sync $VER =="

dotnet build src   -c Release -nologo -v quiet
dotnet build setup -c Release -nologo -v quiet

EXE=src/bin/Release/net48/HPC-CopySync.exe
SETUP=setup/bin/Release/net48/HPC-CopySync-Setup.exe
[ -f "$EXE" ] && [ -f "$SETUP" ] || { echo "Build output missing" >&2; exit 1; }

rm -rf dist && mkdir -p dist
cp "$SETUP" "dist/HPC-CopySync-Setup-$VER.exe"

P="dist/HPC-CopySync-Portable-$VER"
mkdir -p "$P"
cp "$EXE" "$P/"
cp tools/portable/portable.txt tools/portable/Liesmich.txt tools/portable/Readme.txt "$P/"
sed 's/\r$//; s/$/\r/' LICENSE > "$P/LICENSE.txt"
sed 's/\r$//; s/$/\r/' NOTICE.md > "$P/NOTICE.txt"
(cd dist && zip -qr "HPC-CopySync-Portable-$VER.zip" "HPC-CopySync-Portable-$VER")
rm -rf "$P"

(cd dist && sha256sum *.exe *.zip > SHA256SUMS.txt)
ls -l dist
