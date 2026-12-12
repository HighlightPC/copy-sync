# Prüfung der Oberfläche (Linux, Mono)

Nicht Teil der automatischen Tests – von Hand vor einer Abgabe von Änderungen an der Oberfläche.
Voraussetzung: `mono-devel`, `libgdiplus`, `xvfb`, `xdotool`; die fertige `HPC-CopySync.exe` liegt neben den Dateien.

- `FunktionsPruefung.cs` – zieht jede Kachel in Höhe und Breite, schaltet Bausteine in den Einstellungen ein und aus
  (sofortige Wirkung, Speichern, Abbrechen) und prüft die Optionen-Kachel auf Leerraum. Bauen mit
  `mcs FunktionsPruefung.cs -r:System.Windows.Forms -r:System.Drawing`, starten mit `xvfb-run mono FunktionsPruefung.exe`.
- `MausFenster.cs` + `maus.sh` – dasselbe Ziehen mit echter Maus (xdotool) an Unterkante, Rand und Ecke. Pfade im Skript anpassen.
- `KachelHoehen.cs` – misst bei jeder Kachel und jedem Optionen-Reiter den Leerraum unter dem letzten Element, zieht Optionen
  flacher und höher und die Spaltengrenzen. Aufruf: `xvfb-run mono KachelHoehen.exe <Zoom> <Breite> <Höhe> <Spalten> <Bildpräfix>`,
  z. B. `1.5 1500 960 3 z150` (Zoom 1 / 1.25 / 1.5, kleinstes Fenster = 1000×640 mal Zoom).
