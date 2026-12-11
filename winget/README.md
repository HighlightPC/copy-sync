# HPC Copy&Sync bei winget

[winget](https://learn.microsoft.com/windows/package-manager/) ist der Paketmanager von Windows. Sobald das Paket aufgenommen ist, installiert man das Programm mit

```
winget install HighlightPC.CopySync
```

und aktualisiert es mit `winget upgrade HighlightPC.CopySync` (oder zusammen mit allen anderen Programmen per `winget upgrade --all`).

Die Paketbeschreibungen (Manifeste) liegen in [`manifests/`](manifests/h/HighlightPC/CopySync) – in derselben Ordnerstruktur wie im Microsoft-Repository [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs). Sie entstehen mit `tools/winget_manifest.py` und beschreiben das Setup:

| Art | Aufruf durch winget | Hinweis |
| --- | --- | --- |
| für alle Benutzer (Standard) | `HPC-CopySync-Setup-x.y.z.exe /still /alle` | das Setup fragt selbst nach Administratorrechten |
| nur für mich (`winget install … --scope user`) | `HPC-CopySync-Setup-x.y.z.exe /still /ich` | ohne Administratorrechte |

Exitcode 3 bedeutet: Das Programm läuft noch und ließ sich nicht schließen.

## Erstes Einreichen (einmalig)

1. **Unter Windows prüfen** (PowerShell im Repo-Ordner):
   ```
   winget validate --manifest winget\manifests\h\HighlightPC\CopySync\2.0.1
   winget settings --enable LocalManifestFiles        # einmalig, als Administrator
   winget install --manifest winget\manifests\h\HighlightPC\CopySync\2.0.1
   ```
   Danach steht das Programm wie gewohnt unter *Apps* und lässt sich dort entfernen.
2. **Einreichen** – am einfachsten mit [wingetcreate](https://github.com/microsoft/winget-create) (`winget install Microsoft.WingetCreate`) und einem GitHub-Token mit dem Recht `public_repo`:
   ```
   wingetcreate submit --token <TOKEN> winget\manifests\h\HighlightPC\CopySync\2.0.1
   ```
   wingetcreate legt dafür einen Fork von microsoft/winget-pkgs im eigenen GitHub-Konto an und öffnet den Pull Request.
   Ohne wingetcreate: den Fork von Hand anlegen, den Ordner `2.0.1` an dieselbe Stelle kopieren (`manifests/h/HighlightPC/CopySync/2.0.1`) und einen Pull Request öffnen.
3. Microsoft prüft das Paket automatisch (Installation in einer Testumgebung, Virenprüfung). Das dauert meist ein bis drei Tage. Rückfragen kommen als Kommentar im Pull Request.

## Neue Version

Nach jeder Veröffentlichung auf GitHub:

```
python3 tools/winget_manifest.py                   # Version aus src/RobocopyUI.csproj, Prüfsumme aus dist/ oder vom Release
wingetcreate submit --token <TOKEN> winget\manifests\h\HighlightPC\CopySync\<Version>
```

oder ohne die Manifeste im Repo:

```
wingetcreate update HighlightPC.CopySync --version <Version> --urls https://github.com/HighlightPC/copy-sync/releases/download/v<Version>/HPC-CopySync-Setup-<Version>.exe --submit --token <TOKEN>
```

Das Token nie ins Repository schreiben.
