#!/usr/bin/env bash
# Veröffentlicht nach dem Build (dist/) ein GitHub-Release für die Version aus src/RobocopyUI.csproj –
# nur wenn es das Tag v<Version> noch nicht gibt und docs/release-notes/Neu-in-<Version>.txt vorhanden ist.
# Läuft in GitHub Actions auf main (GH_TOKEN, GITHUB_SHA, GITHUB_REPOSITORY gesetzt).
set -euo pipefail
cd "$(dirname "$0")/.."

VER=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/RobocopyUI.csproj | head -1)
TAG="v$VER"
NOTES="docs/release-notes/Neu-in-$VER.txt"

if gh release view "$TAG" >/dev/null 2>&1 || git ls-remote --exit-code --tags origin "refs/tags/$TAG" >/dev/null 2>&1; then
  echo "$TAG gibt es schon – nichts zu veröffentlichen."; exit 0
fi
if [ ! -f "$NOTES" ]; then
  echo "$NOTES fehlt – Release $TAG wird noch nicht veröffentlicht."; exit 0
fi

SETUP="HPC-CopySync-Setup-$VER.exe"
SHA=$(cd dist && sha256sum "$SETUP" | cut -d' ' -f1)
CHANGES=$(awk -v h="## $VER" '$0==h{on=1;next} on&&/^## /{exit} on' CHANGELOG.md)

BODY=$(mktemp)
cat > "$BODY" <<TXT
**HPC Copy&Sync $VER** – Robocopy front end for Windows: copy, move, mirror and two-way sync with original timestamps.

**Downloads**
- \`$SETUP\` – installer (German/English)
- \`HPC-CopySync-Portable-$VER.zip\` – portable version, no installation
- \`SHA256SUMS.txt\` – checksums · \`Neu-in-$VER.txt\` – detailed German release notes

Website (German): https://www.highlight-pc.de/copy-sync/

Setup SHA-256: \`$SHA\` · [VirusTotal result](https://www.virustotal.com/gui/file/$SHA)

The files are not code-signed; Windows SmartScreen or a virus scanner may ask for confirmation.
$CHANGES
TXT

# Hinweise als Windows-Textdatei (CRLF) beilegen
sed 's/\r$//; s/$/\r/' "$NOTES" > "dist/Neu-in-$VER.txt"

gh release create "$TAG" dist/*.exe dist/*.zip dist/SHA256SUMS.txt "dist/Neu-in-$VER.txt" \
  --target "${GITHUB_SHA:-main}" --title "HPC Copy&Sync $VER" --notes-file "$BODY"
echo "Veröffentlicht: $TAG"
