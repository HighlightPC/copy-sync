# Prüfung der Oberfläche (Linux, Mono)

Nicht Teil der automatischen Tests – von Hand vor einer Abgabe von Änderungen an der Oberfläche.
Voraussetzung: `mono-devel`, `libgdiplus`, `xvfb`, `xdotool`; die fertige `HPC-CopySync.exe` liegt neben den Dateien.

- `FunktionsPruefung.cs` – zieht jede Kachel in Höhe und Breite, schaltet Bausteine in den Einstellungen ein und aus
  (sofortige Wirkung, Speichern, Abbrechen) und prüft die Optionen-Kachel auf Leerraum. Bauen mit
  `mcs FunktionsPruefung.cs -r:System.Windows.Forms -r:System.Drawing`, starten mit `xvfb-run mono FunktionsPruefung.exe`.
- `MausFenster.cs` + `maus.sh` – dasselbe Ziehen mit echter Maus (xdotool) an Unterkante, Rand und Ecke. Pfade im Skript anpassen.
