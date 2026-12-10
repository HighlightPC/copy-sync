# HPC Copy&Sync

**Ordner unter Windows kopieren, verschieben und synchronisieren – mit dem Original-Datum.**

Copy&Sync ist eine leicht bedienbare Oberfläche für `robocopy`, das zuverlässige Kopierwerkzeug von Windows. Dateien *und Ordner* behalten ihr Datum („Erstellt“ und „Geändert“). Das Programm zeigt vorher, was passieren wird, und prüft danach, ob wirklich alles angekommen ist.

🇬🇧 [English version of this page](README.md)

🌐 **Website mit Bildern und Download:** [highlight-pc.de/copy-sync](https://www.highlight-pc.de/copy-sync/)

![Das Hauptfenster](docs/img/de/fenster.png)

## Funktionen

- **Vier klare Modi** – Kopieren, Verschieben, Synchronisieren und Abgleichen (in beide Richtungen), jeweils in einfachen Worten erklärt
- **Sicher synchronisieren** – Löschbremse (stoppt bei leerer Quelle oder zu vielen Löschungen), Vorschau der Änderungen als Liste, Abgleich mit Übertragen von Löschungen auf Wunsch
- **Startet von selbst** – Ordner überwachen oder Aufgabe beim Anstecken eines Laufwerks; geöffnete Dateien per Schattenkopie (VSS)
- **Original-Zeitstempel** – für Dateien und Ordner; am Ende setzt das Programm das Ordnerdatum noch einmal richtig
- **Erst ein Testlauf** – zeigt, was kopiert oder gelöscht würde, ohne etwas zu verändern
- **Prüfung** – schnell (Größe und Datum) oder gründlich (Byte für Byte)
- **Sicherheitsnetz** – Versionen aufheben statt löschen oder überschreiben
- **Fehlerliste** mit Grund, Tipp und „Erneut versuchen“ nur für die betroffenen Dateien
- **Berichte** als PDF oder HTML, z. B. als Nachweis für Kunden
- **Profile, Warteschlange und geplante Aufgaben** – über die Windows-Aufgabenplanung
- **Für Netzwerk und NAS** – UNC-Pfade, Anmeldeprofile für mehrere Freigaben, 2-Sekunden-Toleranz, Tempolimit, SMB-Komprimierung
- **OneDrive** – kontrolliert das Ordnerdatum in synchronisierten Zielen nach
- **Moderne Oberfläche** – Hell- und Dunkelmodus, drei Designs, verschiebbare Kacheln, abkoppelbare Ausgabe, schlanke Scrollbalken
- **Bebilderte Hilfe** (F1) und kleine „?“-Hilfe-Punkte an jeder Kachel
- **Deutsch und Englisch**, erweiterbar durch eigene Sprachpakete
- **Mit Setup oder portabel** – eine einzige `.exe`, unter Windows 10/11 ist nichts weiter zu installieren

## Download

Die aktuelle Version gibt es auf der [Releases-Seite](../../releases/latest):

| Datei | Wofür? |
| --- | --- |
| `HPC-CopySync-Setup-x.y.z.exe` | Programm installieren (für alle Benutzer oder nur für mich) |
| `HPC-CopySync-Portable-x.y.z.zip` | ohne Installation starten, z. B. vom USB-Stick |

**Voraussetzung:** Windows 10 oder Windows 11. `robocopy` und das .NET Framework 4.8 sind dort bereits enthalten.

**Prüfsumme und Virenprüfung (Setup 2.0.0):** SHA-256 `0550b49503d75e710b1fb5bb05ff9c24d4dcc61239b0c8c42995867a1138bd83` · [Ergebnis bei VirusTotal](https://www.virustotal.com/gui/file/0550b49503d75e710b1fb5bb05ff9c24d4dcc61239b0c8c42995867a1138bd83). Die Prüfsummen aller Dateien stehen in `SHA256SUMS.txt` beim Release. Die Dateien sind nicht signiert – Windows SmartScreen oder ein Virenscanner fragt deshalb unter Umständen nach.

> Die Downloads sind nicht signiert. Windows SmartScreen fragt deshalb beim ersten Start eventuell nach („Weitere Informationen“ › „Trotzdem ausführen“).

## Erste Schritte

1. **Quelle** wählen.
2. **Ziel** wählen.
3. **Testlauf** (F6) – es wird noch nichts verändert.
4. **Starten** (F5).

Die vollständige, bebilderte Anleitung:

- 📗 [Hilfe (Deutsch)](docs/de/Hilfe.md)
- 📘 [Help (English)](docs/en/Help.md)

Dieselbe Anleitung steckt im Programm – Taste **F1**.

## Bilder

| Optionen | Ergebnis | Dunkelmodus |
| --- | --- | --- |
| ![Optionen](docs/img/de/opt-tempo.png) | ![Ergebnis](docs/img/de/ergebnis.png) | ![Dunkelmodus](docs/img/de/dunkel.png) |

## Portable Version

ZIP entpacken und `HPC-CopySync.exe` starten. Die Datei `portable.txt` neben dem Programm schaltet den Portable-Modus ein: Einstellungen, Profile, Protokolle und Berichte liegen im Ordner `Daten` neben dem Programm, im Windows-Benutzerprofil landet nichts. Mehr dazu: [Hilfe › Portable Version](docs/de/Hilfe.md#portabel).

## Befehlszeile

```
HPC-CopySync.exe Profil.json /start /beenden
```

Startet ein gespeichertes Profil ohne Klicks und liefert einen Exitcode – ideal für Skripte. Siehe [Hilfe › Befehlszeile](docs/de/Hilfe.md#befehlszeile).

## Sprachen

Deutsch ist eingebaut, Englisch steckt als Sprachpaket im Programm. Weitere Sprachen lassen sich ohne Programmieren ergänzen: [docs/LANGUAGE-PACKS.md](docs/LANGUAGE-PACKS.md).

## Selbst bauen

```
dotnet build src -c Release
dotnet build setup -c Release
```

Voraussetzungen und Einzelheiten: [docs/BUILD.md](docs/BUILD.md).

## Aufbau des Projekts

| Ordner | Inhalt |
| --- | --- |
| `src/` | das Programm (C#, Windows Forms, .NET Framework 4.8) |
| `setup/` | das Setup (enthält das Programm) |
| `docs/` | Hilfe in Deutsch und Englisch, Bilder, Hinweise für Entwickler |
| `tools/` | Skripte: Hilfe bauen, Veröffentlichung bauen |

## Stand des Projekts

Version 1.8 ist die erste öffentliche Version. Alle Funktionen wurden vom Herausgeber unter Windows ohne auffällige Fehler geprüft; automatische Tests laufen in einer Linux-Testumgebung (Mono, simuliertes `robocopy`). Wie bei jedem Werkzeug, das Dateien löschen kann: bitte zuerst mit Testdaten ausprobieren. Rückmeldungen sind sehr willkommen.

## Mitmachen

Fehlermeldungen, Ideen, Übersetzungen und Pull Requests sind willkommen – siehe [CONTRIBUTING.md](CONTRIBUTING.md). Was sich wann geändert hat: [CHANGELOG.md](CHANGELOG.md).

## Lizenz

HPC Copy&Sync ist freie Software unter der [GNU General Public License, Version 3](LICENSE) (GPL-3.0).

- Die Nutzung ist für jeden Zweck kostenlos erlaubt – privat und im Unternehmen.
- Der Quellcode darf eingesehen, verändert und weitergegeben werden.
- Wer das Programm oder eine veränderte Fassung weitergibt, muss das unter derselben Lizenz tun und den Quellcode zugänglich machen.

Die Namen „Highlight PC“, „HPC“ und „HPC Copy&Sync“ sowie das Highlight-PC-Logo sind nicht Teil dieser Lizenz. Veränderte Fassungen brauchen einen eigenen Namen und ein eigenes Logo und müssen den Hinweis „Based on HPC Copy&Sync by Highlight PC“ behalten. Einzelheiten: [NOTICE.md](NOTICE.md).

## Von Highlight PC

HPC Copy&Sync wird von **Highlight PC** („Back to business!“) entwickelt und der Allgemeinheit kostenlos zur Verfügung gestellt.
Internet: [www.highlight-pc.de](https://www.highlight-pc.de)

## Haftung

Das Programm löscht Dateien, wenn Sie es verlangen (Verschieben, Synchronisieren). Machen Sie vorher immer einen Testlauf und halten Sie Sicherungen bereit. Die Software wird ohne jede Gewährleistung bereitgestellt.

`robocopy` und Windows sind Produkte von Microsoft; dieses Projekt steht in keiner Verbindung zu Microsoft. „Copy&Sync“ hat nichts mit anderen Produkten ähnlichen Namens zu tun.
