#!/usr/bin/env python3
"""Schreibt das winget-Paket (Manifeste) für eine veröffentlichte Version nach winget/manifests/h/HighlightPC/CopySync/<Version>/.

Aufruf:  python3 tools/winget_manifest.py [Version] [SHA-256 des Setups]
  Version  ohne Angabe: aus src/RobocopyUI.csproj
  SHA-256  ohne Angabe: aus dist/SHA256SUMS.txt (nach tools/build_release.sh), sonst wird das Setup vom Release geladen

Einreichen bei Microsoft: siehe winget/README.md.
"""
import hashlib, os, re, sys, urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ID = "HighlightPC.CopySync"
SCHEMA = "1.28.0"
REPO = "https://github.com/HighlightPC/copy-sync"


def version_from_csproj():
    with open(os.path.join(ROOT, "src", "RobocopyUI.csproj"), encoding="utf-8-sig") as f:
        return re.search(r"<Version>([^<]+)</Version>", f.read()).group(1)


def setup_sha(ver, url):
    sums = os.path.join(ROOT, "dist", "SHA256SUMS.txt")
    if os.path.exists(sums):
        for line in open(sums, encoding="utf-8"):
            parts = line.split()
            if len(parts) == 2 and parts[1].lstrip("*") == f"HPC-CopySync-Setup-{ver}.exe":
                return parts[0].upper()
    print(f"Lade {url} …", file=sys.stderr)
    h = hashlib.sha256()
    with urllib.request.urlopen(url) as r:
        for chunk in iter(lambda: r.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest().upper()


def header(kind):
    return (f"# Created with tools/winget_manifest.py\n"
            f"# yaml-language-server: $schema=https://aka.ms/winget-manifest.{kind}.{SCHEMA}.schema.json\n\n")


def main():
    ver = sys.argv[1] if len(sys.argv) > 1 else version_from_csproj()
    url = f"{REPO}/releases/download/v{ver}/HPC-CopySync-Setup-{ver}.exe"
    sha = sys.argv[2].upper() if len(sys.argv) > 2 else setup_sha(ver, url)
    if not re.fullmatch(r"[0-9A-F]{64}", sha):
        sys.exit("SHA-256 ungültig: " + sha)

    out = os.path.join(ROOT, "winget", "manifests", "h", "HighlightPC", "CopySync", ver)
    os.makedirs(out, exist_ok=True)

    files = {}
    files[f"{ID}.yaml"] = header("version") + f"""PackageIdentifier: {ID}
PackageVersion: {ver}
DefaultLocale: de-DE
ManifestType: version
ManifestVersion: {SCHEMA}
"""
    # Ein Setup für beide Arten: /alle = für alle Benutzer (fragt selbst nach Administratorrechten), /ich = nur für mich.
    # Exitcode 3: das Programm läuft noch und wurde nicht geschlossen.
    arp = f"""    AppsAndFeaturesEntries:
      - DisplayName: HPC Copy&Sync
        Publisher: Highlight PC
        DisplayVersion: {ver}
        ProductCode: HPCCopySync
"""
    files[f"{ID}.installer.yaml"] = header("installer") + f"""PackageIdentifier: {ID}
PackageVersion: {ver}
MinimumOSVersion: 10.0.0.0
InstallerType: exe
InstallModes:
  - interactive
  - silent
  - silentWithProgress
UpgradeBehavior: install
ProductCode: HPCCopySync
ExpectedReturnCodes:
  - InstallerReturnCode: 3
    ReturnResponse: packageInUse
ReleaseDate: {release_date(ver)}
Installers:
  - Architecture: neutral
    Scope: machine
    InstallerUrl: {url}
    InstallerSha256: {sha}
    ElevationRequirement: elevatesSelf
    InstallerSwitches:
      Silent: /still /alle
      SilentWithProgress: /still /alle
{arp}  - Architecture: neutral
    Scope: user
    InstallerUrl: {url}
    InstallerSha256: {sha}
    InstallerSwitches:
      Silent: /still /ich
      SilentWithProgress: /still /ich
{arp}ManifestType: installer
ManifestVersion: {SCHEMA}
"""
    common = f"""PackageIdentifier: {ID}
PackageVersion: {ver}
Publisher: Highlight PC
PublisherUrl: https://www.highlight-pc.de/
PublisherSupportUrl: {REPO}/issues
PrivacyUrl: {REPO}/blob/main/docs/PRIVACY.md
Author: Highlight PC
PackageName: HPC Copy&Sync
PackageUrl: https://www.highlight-pc.de/copy-sync/
License: GPL-3.0
LicenseUrl: {REPO}/blob/main/LICENSE
Copyright: Copyright (c) Highlight PC
CopyrightUrl: {REPO}/blob/main/NOTICE.md
ReleaseNotesUrl: {REPO}/releases/tag/v{ver}
"""
    files[f"{ID}.locale.de-DE.yaml"] = header("defaultLocale") + common.replace("PackageVersion: " + ver + "\n", "PackageVersion: " + ver + "\nPackageLocale: de-DE\n") + """ShortDescription: Ordner unter Windows kopieren, verschieben und synchronisieren – mit Original-Zeitstempeln, Vorschau, Prüfung und genauer Fortschrittsanzeige.
Description: |-
  HPC Copy&Sync ist eine leicht bedienbare Oberfläche für robocopy, das Kopierwerkzeug von Windows.
  Dateien und Ordner behalten ihr Datum („Erstellt“ und „Geändert“). Vier Modi (Kopieren, Verschieben,
  Synchronisieren, Abgleichen in beide Richtungen), Testlauf und Vorschau, Löschbremse, Versionen statt Löschen,
  Prüfung nach dem Kopieren, Berichte als PDF oder HTML, geplante Aufgaben, Netzlaufwerke und NAS. Deutsch und Englisch.
Moniker: copysync
Tags:
  - backup
  - copy
  - datensicherung
  - kopieren
  - mirror
  - nas
  - robocopy
  - sync
  - synchronisieren
  - timestamps
ManifestType: defaultLocale
ManifestVersion: """ + SCHEMA + "\n"
    files[f"{ID}.locale.en-US.yaml"] = header("locale") + common.replace("PackageVersion: " + ver + "\n", "PackageVersion: " + ver + "\nPackageLocale: en-US\n") + """ShortDescription: Copy, move and synchronize folders on Windows – with original timestamps, preview, verification and accurate progress.
Description: |-
  HPC Copy&Sync is a friendly front end for robocopy, the copy tool built into Windows.
  Files and folders keep their "Created" and "Modified" dates. Four modes (copy, move, mirror, two-way sync),
  test run and preview, delete guard, keep versions instead of deleting, verification after copying,
  PDF or HTML reports, scheduled tasks, network drives and NAS. German and English.
Tags:
  - backup
  - copy
  - file-sync
  - mirror
  - nas
  - robocopy
  - sync
  - timestamps
ManifestType: locale
ManifestVersion: """ + SCHEMA + "\n"

    for name, text in files.items():
        with open(os.path.join(out, name), "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
    print(f"winget-Manifeste für {ver} in {os.path.relpath(out, ROOT)}")


def release_date(ver):
    """Datum der Veröffentlichung aus CHANGELOG/Tag ist nicht immer da – das Release-Datum liefert GitHub; ohne Netz: heute."""
    try:
        import json
        with urllib.request.urlopen(f"https://api.github.com/repos/HighlightPC/copy-sync/releases/tags/v{ver}") as r:
            return json.load(r)["published_at"][:10]
    except Exception:
        import datetime
        return datetime.date.today().isoformat()


if __name__ == "__main__":
    main()
