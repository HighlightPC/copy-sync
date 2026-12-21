# HPC Copy&Sync – Hilfe

Diese Anleitung erklärt das Programm Schritt für Schritt – mit Bildern und in einfachen Worten.
Im Programm öffnen Sie sie jederzeit mit der Taste **F1**.

## Inhalt

- [Was macht Copy&Sync?](#was)
- [Erste Schritte – in 4 Schritten](#erste-schritte)
- [Das Fenster im Überblick](#fenster)
- [Quelle und Ziel](#pfade)
- [Der Modus: Kopieren, Verschieben, Synchronisieren, Abgleichen](#modus)
- [Sicher synchronisieren: Löschbremse, Vorschau, Abgleich](#sync)
- [Optionen](#optionen)
- [Der Robocopy-Befehl](#befehl)
- [Testlauf, Starten, Pause und Stoppen](#starten)
- [Das Ergebnis verstehen](#ergebnis)
- [Die Ausgabe](#ausgabe)
- [Bericht als PDF oder HTML](#bericht)
- [Profile und Warteschlange](#profile)
- [Aufgaben planen – automatisch sichern](#aufgaben)
- [Netzlaufwerk, NAS und Administrator](#netz)
- [OneDrive und andere Cloud-Ordner](#cloud)
- [Einstellungen, Sprache und Aussehen](#einstellungen)
- [Hilfe-Punkte](#hilfepunkte)
- [Tastenkürzel](#tasten)
- [Befehlszeile (für Fortgeschrittene)](#befehlszeile)
- [Portable Version](#portabel)
- [Häufige Fragen](#faq)

<a id="was"></a>
## Was macht Copy&Sync?

Copy&Sync kopiert, verschiebt und synchronisiert Ordner – zum Beispiel Ihre Fotos auf eine externe Festplatte oder ein Netzlaufwerk (NAS).

Das Besondere:

- **Das Datum bleibt erhalten.** Dateien und Ordner behalten ihr ursprüngliches Datum („Erstellt“ und „Geändert“). Beim normalen Kopieren im Explorer bekommen Ordner oft das heutige Datum.
- **Sie sehen vorher, was passiert.** Ein Testlauf zeigt alles an, ohne etwas zu verändern.
- **Das Programm prüft nach.** Auf Wunsch wird nach dem Kopieren kontrolliert, ob wirklich alles angekommen ist.

Im Hintergrund arbeitet das Windows-Werkzeug **robocopy**. Es ist in Windows enthalten, sehr zuverlässig – aber ohne Hilfe schwer zu bedienen. Copy&Sync nimmt Ihnen das ab.

> [!NOTE]
> Voraussetzung: Windows 10 oder Windows 11. Mehr müssen Sie nicht installieren.

<a id="erste-schritte"></a>
## Erste Schritte – in 4 Schritten

1. **Quelle wählen** – der Ordner, den Sie kopieren möchten.
2. **Ziel wählen** – der Ordner, in den kopiert werden soll.
3. **Testlauf** anklicken (oder Taste **F6**). Das Programm zeigt, was es tun würde. Es wird noch nichts verändert.
4. **Starten** anklicken (oder Taste **F5**). Jetzt wird wirklich kopiert.

![Das Hauptfenster](../img/de/fenster.png)

> [!TIP]
> Machen Sie vor dem ersten richtigen Lauf immer einen Testlauf. So gibt es keine Überraschungen.

<a id="fenster"></a>
## Das Fenster im Überblick

Das Fenster besteht aus Kacheln, den **Bausteinen**:

| Kachel | Wofür? |
| --- | --- |
| **Quelle und Ziel** | Woher und wohin wird kopiert? |
| **Modus** | Kopieren, Verschieben oder Synchronisieren |
| **Optionen** | Feineinstellungen in sechs Bereichen |
| **Robocopy-Befehl** | Der Befehl, den das Programm ausführt |
| **Steuerung** | Starten, Testlauf, Vorschau, Pause, Stoppen |
| **Fortschrittskachel** | Tempokurve mit Prognose und sechs Messwerten (anfangs ausgeblendet) |
| **Ausgabe** | Zeile für Zeile, was gerade passiert |

Ganz oben finden Sie das Menü (Datei, Ausführen, Extras, Ansicht, Hilfe). Im dunklen Kopf zeigt die **Fortschrittsleiste** während eines Laufs Prozent, eine kleine Tempokurve, Tempo, Restzeit und Datenmenge, dazu Pause und Stopp. Rechts oben schaltet das Mond-Symbol den Dunkelmodus ein. Ganz unten steht die Statuszeile mit der letzten Meldung.

**Eigenes Dashboard:** Jede Kachel lässt sich an ihrer Titelzeile (⠿) an eine andere Stelle oder in eine andere Spalte ziehen und mit **✕** ausblenden. Zwei oder drei Spalten wählen Sie unter **Ansicht › Drei Spalten** oder in den Einstellungen unter **Dashboard**. Jede Kachel ist so hoch wie ihr Inhalt. Am Rand zur Nachbarspalte (oder in der Lücke dazwischen) ziehen Sie eine Spalte breiter oder schmaler. Optionen, Robocopy-Befehl und Fortschrittskachel lassen sich zusätzlich an der Unterkante flacher oder höher ziehen (die Optionen rollen dann); ein Doppelklick auf die Unterkante stellt die automatische Höhe wieder her. Ausgeblendete Bausteine holen Sie unter **Ansicht › Bausteine** oder über **Ansicht anpassen** (rechts in der Menüleiste) zurück. Dort lässt sich auch die Fortschrittsleiste im Kopf abschalten. **Ansicht › Kacheln fixieren** schützt die Anordnung, **Anordnung zurücksetzen** stellt den Ausgangszustand wieder her.

<a id="pfade"></a>
## Quelle und Ziel

![Quelle und Ziel](../img/de/pfade.png)

- **Quelle** ist der Ordner, aus dem kopiert wird.
- **Ziel** ist der Ordner, in den kopiert wird. Gibt es ihn noch nicht, legt das Programm ihn an.

So wählen Sie einen Ordner aus:

- **Durchsuchen …** anklicken und den Ordner auswählen, oder
- den Ordner mit der Maus aus dem Explorer in das Feld ziehen, oder
- den Pfad eintippen, z. B. `D:\Fotos`.

**Öffnen** zeigt den Ordner im Explorer.

Der Knopf mit den **zwei Pfeilen** zwischen den Feldern tauscht Quelle und Ziel. Das ist praktisch, wenn Sie Daten zurückkopieren möchten.

Ein Netzlaufwerk geben Sie so an: mit Laufwerksbuchstaben (`Z:\Backup`) oder als Netzwerkpfad (`\\NAS\Backup\Fotos`).

<a id="modus"></a>
## Der Modus: Kopieren, Verschieben, Synchronisieren, Abgleichen

![Die drei Modi](../img/de/modus.png)

Jeder Modus hat sein Symbol. Was er tut, erscheint als Hinweis, sobald die Maus auf der Kachel steht.

| Modus | Was passiert? | In der Quelle | Im Ziel |
| --- | --- | --- | --- |
| **Kopieren** | Neue und geänderte Dateien kommen ins Ziel. | bleibt alles | nichts wird gelöscht |
| **Verschieben** | Erst wird kopiert, dann in der Quelle gelöscht. | wird gelöscht | nichts wird gelöscht |
| **Synchronisieren** | Das Ziel wird ein genaues Abbild der Quelle. | bleibt alles | Überzähliges wird **gelöscht** |
| **Abgleichen** | Beide Ordner kommen auf denselben Stand – in beide Richtungen. Die neuere Datei gewinnt. | Neues aus dem Ziel kommt dazu | Neues aus der Quelle kommt dazu |

Verschieben ist orange markiert, Synchronisieren violett, Abgleichen blau (im blauen Design „Ozean“ petrol) – so sehen Sie auf einen Blick, welcher Modus gewählt ist.

> [!WARNING]
> **Verschieben** und **Synchronisieren** löschen Dateien. Das Programm fragt deshalb vor dem Start nach. Machen Sie vorher einen Testlauf (F6).

![Rückfrage vor dem Synchronisieren](../img/de/rueckfrage.png)

> [!TIP]
> Mit **Optionen › Sicherheit › Versionen aufheben** geht nichts verloren: Was gelöscht oder überschrieben würde, kommt vorher in einen Versionsordner.

<a id="sync"></a>
## Sicher synchronisieren: Löschbremse, Vorschau, Abgleich

### Die Löschbremse

Ein Klassiker: Die Quelle ist ausnahmsweise leer (Laufwerk nicht eingehängt, falscher Ordner) – und das Synchronisieren räumt das ganze Ziel leer. Die **Löschbremse** verhindert das. Sie stoppt **vor** dem Löschen,

- wenn die Quelle gar keine Dateien enthält oder
- wenn auffällig viele Dateien gelöscht würden – in der Voreinstellung ab 50 % (und mindestens 10 Dateien).

Im Fenster fragt das Programm dann nach. Eine geplante Aufgabe oder ein Lauf über die Befehlszeile bricht ab, löscht nichts und meldet Exitcode 16. Einstellen unter **Optionen › Sicherheit › Löschbremse**. Sie ist für alle Profile eingeschaltet, auch für bereits vorhandene.

### Vorschau der Änderungen

Die Schaltfläche **Vorschau** neben „Testlauf“ (oder **Ausführen › Vorschau der Änderungen**, Umschalt+F6) zeigt als Liste, was passieren würde: *Neu*, *Geändert*, *Wird gelöscht*. Links stehen die Ordner der obersten Ebene – nehmen Sie den Haken weg, bleibt dieser Ordner bei diesem Lauf außen vor. **Jetzt starten** führt genau das Angezeigte aus.

![Vorschau der Änderungen](../img/de/vorschau.png)

- **Haken vor jeder Datei:** Ohne Haken wird die Datei dauerhaft ausgeschlossen. **Alle markieren** und **Alle abwählen** gelten für die gerade angezeigten Zeilen; die Leertaste schaltet die markierten Zeilen um.
- **Rechtsklick** auf eine Datei (oder mehrere markierte) – *Diese Datei ausschließen*, *Alle Dateien dieses Typs ausschließen* oder *Diesen Ordner ausschließen*. Diese Ausschlüsse gelten dauerhaft: Sie stehen danach unter **Optionen › Filter** und werden mit dem Profil gespeichert.
- **Als Profil speichern …** legt den Auftrag so ab, wie die Vorschau ihn zeigt – mit Ausschlüssen und abgewählten Ordnern.
- **In Warteschlange …** speichert ihn als Profil und hängt ihn an die Warteschlange an.

### Abgleichen – in beide Richtungen

Der Modus **Abgleichen** ist für zwei Ordner gedacht, an denen auf beiden Seiten gearbeitet wird (z. B. PC und USB-Festplatte, PC und NAS):

1. Zuerst wird von der Quelle zum Ziel kopiert, dann vom Ziel zur Quelle.
2. Gibt es eine Datei auf beiden Seiten, gewinnt die **neuere**.
3. In der einfachen Form wird **nichts gelöscht**. Eine Datei, die Sie auf einer Seite löschen, kommt beim nächsten Lauf von der anderen Seite zurück.

Sollen auch Löschungen übertragen werden, schalten Sie **Optionen › Sicherheit › Abgleichen: Löschungen auf die andere Seite übertragen** ein. Das Programm merkt sich dann nach jedem Lauf den Stand beider Ordner:

- Der **erste Lauf** löscht noch nichts – er merkt sich nur den Stand.
- Fehlt später eine Datei auf einer Seite und ist sie auf der anderen **unverändert**, wird sie dort ebenfalls entfernt.
- Wurde sie auf der anderen Seite inzwischen **geändert**, ist das ein Konflikt: Es wird nichts gelöscht, die geänderte Fassung wird zurückkopiert.
- Mit **Versionen aufheben** wandern gelöschte Dateien in den Ordner `_Versionen` und werden nicht endgültig gelöscht.
- Ist eine Seite komplett leer, stoppt das Programm immer – auch bei ausgeschalteter Löschbremse.

> [!NOTE]
> Abgleichen vergleicht Größe und Änderungsdatum. Wird dieselbe Datei auf **beiden** Seiten geändert, gewinnt die neuere – die ältere Fassung wird überschrieben. Schalten Sie **Versionen aufheben** ein, dann bleibt auch sie erhalten.

### Ordner überwachen

**Ausführen › Ordner überwachen – bei Änderungen starten** lässt das Programm geöffnet und startet von selbst, sobald sich in der Quelle etwas ändert (beim Abgleichen: in Quelle oder Ziel). Es wartet, bis 15 Sekunden Ruhe ist. Ist ein Laufwerk gerade nicht da (USB-Festplatte abgezogen), wartet das Programm und legt los, sobald es wieder da ist. Ein zweiter Klick auf den Menüpunkt beendet die Überwachung.

<a id="optionen"></a>
## Optionen

Die Optionen sind in sechs Bereiche geteilt. Ein Klick auf den Namen zeigt den Bereich. Für den Alltag passen die Voreinstellungen – Sie müssen hier nichts ändern.

<a id="zeitstempel"></a>
### Zeitstempel

![Optionen: Zeitstempel](../img/de/opt-zeitstempel.png)

- **Kopierumfang** – was mitkopiert wird. Der Standard genügt fast immer. Berechtigungen brauchen Sie nur in Firmen-Netzwerken.
- **Ordner-Zeitstempel übernehmen** – auch Ordner behalten ihr Datum.
- **Ordner-Zeitstempel am Ende nochmals setzen** – Windows ändert das Datum eines Ordners, sobald darin etwas kopiert wird. Deshalb setzt das Programm es am Ende noch einmal richtig. Bitte eingeschaltet lassen.
- **2-Sekunden-Toleranz** – einschalten, wenn das Ziel ein NAS, ein USB-Stick oder eine SD-Karte ist. Sonst werden Dateien bei jedem Lauf unnötig neu kopiert.
- **Sommerzeit-Abweichung ignorieren** – ein Unterschied von genau einer Stunde gilt als gleich.

<a id="kopieren"></a>
### Kopieren

![Optionen: Kopieren](../img/de/opt-kopieren.png)

- **Unterordner** – alle Unterordner mitnehmen (Standard), nur die mit Inhalt oder gar keine.
- **Bei Fehlern** – wie oft das Programm es noch einmal versucht und wie lange es dazwischen wartet.
- **Abgebrochene Dateien fortsetzen** – hilfreich bei wackeligem Netzwerk. Etwas langsamer.
- **Neuere Dateien im Ziel nicht überschreiben** – schützt Dateien, die im Ziel neuer sind als in der Quelle.
- **Verknüpfungspunkte überspringen** – verhindert Endlosschleifen. Bitte eingeschaltet lassen.
- **Sicherungsmodus** – kopiert auch Dateien, für die Ihnen das Leserecht fehlt. Nur als Administrator (siehe [Netzlaufwerk, NAS und Administrator](#netz)).
- **Geöffnete Dateien über eine Schattenkopie lesen (VSS)** – kopiert auch Dateien, die gerade geöffnet sind (z. B. Outlook-Datendatei, Datenbanken). Windows friert dafür kurz einen Stand des Laufwerks ein. Nur als Administrator und nur, wenn die Quelle auf einer lokalen Festplatte liegt (nicht im Netzwerk). Klappt es nicht, steht ein Hinweis in der Ausgabe und es wird normal kopiert.

<a id="tempo"></a>
### Tempo

![Optionen: Tempo](../img/de/opt-tempo.png)

| Stufe | Geeignet für |
| --- | --- |
| **Schonend** | Sie arbeiten nebenher am PC weiter. |
| **Ausgewogen** | Empfohlen für die meisten Fälle. |
| **Schnell** | NAS und SSD. |
| **Maximal** | Schnelles Netzwerk, sehr viele kleine Dateien. |

- **Tempolimit** – begrenzt die Geschwindigkeit in MB pro Sekunde. So bleibt die Leitung für andere frei.
- **Große Dateien ungepuffert kopieren** – schneller bei sehr großen Dateien, z. B. Videos.
- **SMB-Komprimierung** – kann über WLAN oder langsames Netzwerk schneller sein.
- **Kopierzeiten** – nur in einem Zeitfenster kopieren, z. B. nachts von 22 bis 6 Uhr.

<a id="filter"></a>
### Filter

![Optionen: Filter](../img/de/opt-filter.png)

Hier legen Sie fest, **welche** Dateien kopiert werden.

- **Nur diese Dateien** – z. B. `*.jpg` für alle JPG-Bilder. `*.*` bedeutet: alle Dateien.
- **Dateien ausschließen** – z. B. `*.tmp; Thumbs.db`.
- **Ordner ausschließen** – z. B. `Temp`.
- **Dateialter** und **Dateigröße** – nur neuere, ältere, kleinere oder größere Dateien. `0` bedeutet: aus.

Mit **Auswählen …** klicken Sie Dateien oder Ordner an, statt Namen zu tippen. Liegt die Auswahl in der Quelle, wird genau diese eine Datei bzw. dieser eine Ordner ausgeschlossen. Ein bloßer Name wie `Thumbs.db` gilt dagegen in allen Unterordnern.

Mehrere Einträge trennen Sie mit einem Semikolon (`;`). Das Sternchen `*` steht für beliebige Zeichen.

<a id="sicherheit"></a>
### Sicherheit

![Optionen: Sicherheit](../img/de/opt-sicherheit.png)

- **Nach dem Kopieren** – die Prüfung.
  - *Schnell*: Ist jede Datei da? Stimmen Größe und Datum? (empfohlen)
  - *Gründlich*: vergleicht zusätzlich den Inhalt Byte für Byte. Das dauert so lange wie das Kopieren.
- **Versionen aufheben** – was im Ziel gelöscht oder überschrieben würde, wandert vorher in den Ordner `_Versionen` im Ziel. Nach der eingestellten Zahl von Tagen räumt das Programm alte Versionen weg.
- **Löschbremse** – stoppt vor dem Löschen, wenn die Quelle leer ist oder zu viele Dateien wegfielen (siehe [Sicher synchronisieren](#sync)).
- **Abgleichen: Löschungen auf die andere Seite übertragen** – siehe [Abgleichen](#sync).
- **Fortschritt vorab berechnen** – das Programm zählt vor dem Start. Dann sehen Sie Prozent und Restzeit.
- **Wenn fertig** – nichts tun, benachrichtigen oder den Computer herunterfahren.

<a id="protokoll"></a>
### Protokoll

![Optionen: Protokoll](../img/de/opt-protokoll.png)

- **Protokolldatei** – schreibt die ganze Ausgabe zusätzlich in eine Textdatei.
- **Bericht** – erstellt nach jedem Lauf automatisch einen Bericht als PDF oder HTML (siehe [Bericht](#bericht)).
- **Nur Zusammenfassung** – keine Liste der einzelnen Dateien. Sinnvoll bei sehr vielen Dateien. Dann ist keine Prüfung möglich. Fortschritt, Tempo und Restzeit erscheinen wie gewohnt; nur der Zähler „x von y Dateien“ entfällt, weil robocopy die einzelnen Dateien nicht meldet.
- **Weitere Parameter** – für Kenner von robocopy. Der Text geht unverändert an robocopy.

<a id="befehl"></a>
## Der Robocopy-Befehl

![Der Robocopy-Befehl](../img/de/befehl.png)

Diese Kachel zeigt den Befehl, den das Programm im Hintergrund ausführt. Er ändert sich sofort, wenn Sie etwas einstellen.

Sie müssen ihn nicht verstehen. Für Kenner ist er praktisch: **Kopieren** legt ihn in die Zwischenablage, z. B. für eigene Skripte.

Umgekehrt geht es auch: **Datei › Robocopy-Befehl einfügen** liest einen vorhandenen robocopy-Befehl ein und stellt alle Schalter danach.

<a id="starten"></a>
## Testlauf, Starten, Pause und Stoppen

| Knopf | Taste | Was passiert? |
| --- | --- | --- |
| **Testlauf** | F6 | Zeigt, was passieren würde. Es wird nichts verändert. |
| **Starten** | F5 | Führt den Vorgang wirklich aus. |
| **Pause** | F8 | Hält an. Ein zweiter Klick setzt fort. |
| **Stoppen** | Umschalt+F5 | Bricht ab. Bereits Kopiertes bleibt erhalten. |

Nach einem Testlauf sehen Sie, wie viele Dateien kopiert würden:

![Ergebnis eines Testlaufs](../img/de/testlauf.png)

Während des Laufs zeigt die Kachel eine **Tempokurve**: Waagerecht ist der Fortschritt, senkrecht das Tempo. Die Kurve wächst nur so weit, wie wirklich kopiert ist – an Dellen sehen Sie, wo es langsam lief. Ein Ball an der Spitze zeigt das aktuelle Tempo und die Restzeit, die gestrichelte Linie die **Prognose** auf Höhe des Durchschnittstempos mit der voraussichtlichen Uhrzeit. Darüber stehen groß die Prozentzahl und sechs Messwerte: Tempo, Restzeit, Daten, Spitze, Dateien und Laufzeit. Die Farbe folgt der Aufgabe: Kopieren grün, Verschieben orange, Synchronisieren violett, Abgleichen blau; angehalten wird sie bernsteinfarben.

**Minimiert** zeigt das Programmsymbol in der Taskleiste den Fortschritt als **Prozent-Kachel** mit kleinem Equalizer, der sich mit dem Tempo bewegt. Steht die Übertragung, steht auch der Equalizer. Zusätzlich läuft der übliche Fortschrittsbalken von Windows auf der Taskleisten-Schaltfläche. Beides lässt sich unter **Extras › Einstellungen** anpassen.

<a id="ergebnis"></a>
## Das Ergebnis verstehen

![Ergebnis nach dem Kopieren](../img/de/ergebnis.png)

| Feld | Bedeutung |
| --- | --- |
| **Kopiert** | So viele Dateien wurden kopiert. |
| **Übersprungen** | Diese Dateien waren im Ziel schon aktuell. |
| **Fehler** | Diese Dateien konnten nicht kopiert werden. |
| **Geprüft** | Ergebnis der Prüfung. Der grüne Haken heißt: alles identisch. |

**Wenn etwas nicht geklappt hat**, wird die Überschrift rot:

![Ergebnis mit Fehlern](../img/de/ergebnis-fehler.png)

Ein Klick auf **Fehlerliste** (oder **Strg+L**) zeigt jede betroffene Datei – mit dem Grund und einem Tipp, was zu tun ist. **Erneut versuchen** kopiert nur diese Dateien noch einmal.

![Die Fehlerliste](../img/de/fehlerliste.png)

Häufige Gründe: Die Datei ist in einem anderen Programm geöffnet, oder Ihnen fehlt die Berechtigung.

<a id="ausgabe"></a>
## Die Ausgabe

![Die Ausgabe](../img/de/ausgabe.png)

Die Ausgabe zeigt Zeile für Zeile, was passiert. Oben rechts wählen Sie die Ansicht:

- **Übersicht** – nur das Wichtigste.
- **Alle** – jede einzelne Zeile, auch jede Datei.
- **Nur Fehler & Warnungen** – nur Probleme (auch mit **F9**).

**Leeren** (links neben dem Filter, auch per Rechtsklick in die Ausgabe) leert nur die Anzeige. Protokolldateien und Berichte bleiben erhalten.

Die Farben helfen beim Lesen:

| Farbe | Bedeutung |
| --- | --- |
| Grün | erfolgreich abgeschlossen |
| Orange | Warnung, z. B. ein neuer Versuch |
| Rot | Fehler |
| Koralle | wird im Ziel gelöscht (beim Synchronisieren) |

Mit **F11** wird die Ausgabe ein eigenes Fenster – praktisch für einen zweiten Bildschirm. **Extras › Ausgabe speichern** schreibt sie in eine Textdatei.

<a id="bericht"></a>
## Bericht als PDF oder HTML

Ein Bericht fasst zusammen, was kopiert wurde: Ergebnis, Prüfung und Fehler. Er eignet sich als Nachweis, z. B. für Kunden.

**Datei › Bericht erstellen** (oder **Strg+B**):

![Bericht erstellen](../img/de/bericht.png)

Tragen Sie Titel, Kunde und Bearbeiter ein und wählen Sie **Als PDF speichern** oder **Als HTML**.

Automatisch nach jedem Lauf geht es auch: **Optionen › Protokoll › Bericht**. Die Berichte liegen dann im Ordner `Dokumente\HPC CopySync Berichte`. **Extras › Berichte öffnen** führt direkt dorthin.

> [!NOTE]
> Das PDF entsteht mit Microsoft Edge, das in Windows enthalten ist. Fehlt Edge, speichert das Programm den Bericht als HTML.

<a id="profile"></a>
## Profile und Warteschlange

Ein **Profil** merkt sich alle Einstellungen: Quelle, Ziel, Modus und Optionen.

- **Datei › Profil speichern unter** (Strg+S) – speichert die aktuellen Einstellungen.
- **Datei › Profil laden** (Strg+O) – holt sie zurück.

Das Programm merkt sich außerdem von selbst die Einstellungen vom letzten Mal.

Mit der **Warteschlange** laufen mehrere Profile nacheinander – z. B. erst die Fotos, dann die Dokumente. **Ausführen › Warteschlange** (Strg+W):

![Die Warteschlange](../img/de/warteschlange.png)

- **Profile hinzufügen** – gespeicherte Profile in die Liste holen.
- Mit den Pfeilen ändern Sie die Reihenfolge.
- **Alle starten** – arbeitet die Liste von oben nach unten ab.

<a id="aufgaben"></a>
## Aufgaben planen – automatisch sichern

Soll die Sicherung von selbst laufen, z. B. jeden Abend um 22 Uhr? Dann planen Sie eine Aufgabe.

**Ausführen › Aufgabe planen** (Strg+P):

![Aufgabe planen](../img/de/aufgabe-planen.png)

1. Geben Sie der Aufgabe einen **Namen**.
2. Wählen Sie unter **Wann**, wie oft sie laufen soll: täglich, an bestimmten Wochentagen, monatlich, einmalig, bei der Anmeldung, beim Start des Computers oder **beim Anstecken eines Laufwerks** (z. B. USB-Festplatte).
3. Tragen Sie die **Uhrzeit** ein.
4. Klicken Sie auf **Aufgabe anlegen**.

Beim Bearbeiten einer Aufgabe mit einem Profil lassen sich oben auch **Quelle**, **Ziel** und **Modus** ändern. Die Aufgabe speichert den geänderten Auftrag als ihr eigenes Profil; ein Profil an anderer Stelle bleibt unverändert. Wird dabei auf Verschieben, Synchronisieren oder Abgleichen umgestellt oder ein verbundenes Netzlaufwerk eingetragen, fragt Copy&Sync einmal nach.

Die weiteren Reiter sind freiwillig:

- **Bedingungen** – z. B. verpasste Läufe nachholen, nicht im Akkubetrieb, auf das Netzlaufwerk warten.
- **Ausführung** – z. B. auch laufen, wenn niemand angemeldet ist, oder mit höchsten Rechten. Eine Aufgabe mit höchsten Rechten ist versiegelt: Wird ihr Profil später verändert, startet sie nicht mehr, bis Sie die Aufgabe unter **Geplante Aufgaben › Bearbeiten** neu speichern. Das schützt davor, dass ein fremdes Programm die Aufgabe heimlich umlenkt.
- **Vor und nach dem Lauf** – eigene Befehle, danach herunterfahren.
- **Meldungen** – Benachrichtigung, wenn etwas schiefging, Eintrag ins Ereignisprotokoll und **Bericht per E-Mail** (siehe unten).
- **Bericht** – nach jedem Lauf einen Sicherungsnachweis als **HTML**, **PDF** oder **beides** speichern, auf Wunsch in einem eigenen Ordner (leer = Berichtordner des Profils). Die Berichte stehen im **Verlauf** der Aufgabe und werden mit **Aufräumen** gelöscht. PDF braucht Microsoft Edge oder Google Chrome; fehlt beides, wird HTML gespeichert.

**Ausführen › Geplante Aufgaben** (Strg+G) zeigt alle Aufgaben mit dem nächsten Lauf und dem letzten Ergebnis:

![Geplante Aufgaben](../img/de/aufgaben.png)

Hier können Sie Aufgaben bearbeiten, sofort starten, pausieren, duplizieren und löschen. **Verlauf** zeigt die letzten Läufe.

> [!NOTE]
> **Beim Anstecken eines Laufwerks** reagiert auf NTFS-Laufwerke. Ist das Laufwerk aus Quelle oder Ziel nicht dabei, passiert nichts. Für Sticks mit exFAT oder FAT nehmen Sie **Ausführen › Ordner überwachen**.

**Bericht per E-Mail** – als Nachweis, dass die Sicherung gelaufen ist, z. B. für die Geschäftsführung oder einen Kunden:

1. Einmalig den Postausgang einrichten: **Extras › Einstellungen › Bericht und E-Mail › E-Mail einrichten …** und oben den **Anbieter** wählen:
   - **Microsoft 365** (auch Outlook.com, Hotmail) oder **Gmail** (auch Google Workspace): **Anmelden …** öffnet die Anmeldeseite des Anbieters im Browser – mit Mehrfaktor-Anmeldung, wie Sie es gewohnt sind. Dort erlauben Sie das Senden von E-Mails. Copy&Sync sieht Ihr Kennwort nie und darf nur senden, nicht lesen. Abgesendet wird vom angemeldeten Konto. Die Freigabe liegt verschlüsselt im Datenordner und gilt nur für Ihr Windows-Konto. Ein App-Kennwort ist nicht nötig; Microsoft schaltet die Anmeldung mit Kennwort per SMTP bei Microsoft 365 ab Ende 2026 schrittweise ab.
   - **SMTP-Server** für alle anderen Anbieter: SMTP-Server, Port 587, Benutzer, Kennwort und Absender eintragen. Das Kennwort verwahrt die Windows-Anmeldeinformationsverwaltung. Port 465 wird nicht unterstützt.

   Danach eine **Testmail** senden. Sie sieht aus wie die späteren Berichte: farbiger Kopf mit dem Ergebnis, darunter die Angaben als Übersicht.
2. In der Aufgabe unter **Meldungen › E-Mail** wählen Sie **Bei Fehler** oder **Immer**, beim **Anhang** **HTML**, **PDF** oder **HTML + PDF**, und tragen die **Empfänger** ein (mehrere mit `;` getrennt).

Die E-Mail nennt im Betreff Aufgabe, Ergebnis und Rechner, im Text je Auftrag Quelle, Ziel, kopierte Dateien, Fehler und Prüfung. Der Bericht hängt im gewählten Format an. Wurde er schon gespeichert (Reiter **Bericht** oder Profil), wird genau diese Datei angehängt. Ging das Senden schief, steht der Grund im Protokoll der Aufgabe und im Diagnoseprotokoll.

> [!NOTE]
> Läuft die Aufgabe unter einem anderen Windows-Konto als dem, unter dem Sie den E-Mail-Versand eingerichtet haben, melden Sie sich unter diesem Konto noch einmal an (bzw. legen dort das Kennwort ab). Bei Microsoft 365 muss ein Administrator die App eventuell einmal für das Unternehmen freigeben. Wer eine eigene App-Registrierung verwenden möchte, findet die Anleitung in [EMAIL-OAUTH.md](https://github.com/HighlightPC/copy-sync/blob/main/docs/EMAIL-OAUTH.md).

> [!TIP]
> Die Aufgaben liegen in der Windows-Aufgabenplanung. Das Programm muss dafür nicht geöffnet sein. Verwenden Sie für Netzlaufwerke besser den Netzwerkpfad (`\\NAS\Backup`) als einen Laufwerksbuchstaben (`Z:`).

<a id="netz"></a>
## Netzlaufwerk, NAS und Administrator

**Netzlaufwerk oder NAS als Ziel**

- Schalten Sie **Optionen › Zeitstempel › 2-Sekunden-Toleranz** ein.
- Fragt das NAS nach Benutzername und Passwort? **Extras › Mit Netzwerkfreigabe verbinden**. Das Passwort verwahrt Windows, nicht das Programm.
- Nicht jedes NAS speichert das Datum „Erstellt“. Das Datum „Geändert“ bleibt immer erhalten.

**Mehrere Freigaben mit verschiedenen Anmeldungen**

Unter **Extras › Anmeldeprofile für Netzlaufwerke** legen Sie für jede Freigabe ein eigenes Profil an: Name, Freigabe (`\\NAS\Backup`), Benutzer, Passwort und – wenn Sie möchten – einen Laufwerksbuchstaben.

- Braucht ein Auftrag eine dieser Freigaben oder diesen Laufwerksbuchstaben, verbindet das Programm sie vor dem Lauf selbst – auch in der Warteschlange und in geplanten Aufgaben, die unter Ihrem Windows-Konto laufen.
- Mit **Beim Programmstart verbinden** steht die Freigabe gleich nach dem Start bereit.
- **Verbinden** und **Trennen** gelten nur für die laufende Windows-Sitzung. An Ihren Netzlaufwerken in Windows ändert sich nichts.
- Das Passwort verwahrt Windows in der Anmeldeinformationsverwaltung. Das Programm schreibt es in keine eigene Datei.

> Windows erlaubt je Server nur eine Anmeldung gleichzeitig. Zwei Profile mit verschiedenen Benutzern für denselben Server lassen sich nicht zugleich verbinden – das Programm bietet dann an, die andere Verbindung zu trennen.

Klappt das Verbinden nicht, prüft das Programm, ob der Server über SMB (Port 445) erreichbar ist, und nennt die Ursache: SMB beim Anbieter nicht eingeschaltet (Hetzner Storage Box: „Samba-Unterstützung“ aktivieren), Port 445 vom Internetanschluss oder einer Firewall gesperrt, falscher Name der Freigabe oder ein Laufwerksbuchstabe, der schon anders belegt ist.

**WebDAV-Laufwerke und große Dateien**

Windows begrenzt bei WebDAV-Laufwerken (`\\server@SSL\DavWWWRoot`) die Dateigröße: in der Voreinstellung auf 50 MB, höchstens auf 4 GB. Größere Dateien scheitern mit **Fehler 223**, auch nach jeder Wiederholung. Das Programm prüft das vor dem Kopieren, nennt Zahl und Umfang der zu großen Dateien und fragt nach. Für Sicherungen mit großen Dateien verbinden Sie die Freigabe besser über SMB (`\\Server\Freigabe`).

**Zugriff verweigert?**

Manche Ordner darf nur ein Administrator lesen. **Datei › Als Administrator neu starten** startet das Programm mit mehr Rechten – Ihre Einstellungen bleiben erhalten. Danach können Sie unter **Optionen › Kopieren** den **Sicherungsmodus** einschalten.

Soll das Programm **immer** mit Administratorrechten starten, schalten Sie **Extras › Einstellungen › Allgemein › Immer als Administrator starten** ein (oder wählen es am Ende des Setups). Windows fragt dann bei jedem Start nach der Bestätigung. Geplante Aufgaben und Läufe über die Befehlszeile bleiben davon unberührt. Läuft das Programm als Administrator, steht **Administrator** in der Titelzeile, im Kopf neben der Versionsnummer und in der Statusleiste.

**Zeitstempel kontrollieren**

**Extras › Zeitstempel vergleichen** (F7) vergleicht jederzeit Quelle und Ziel und zeigt Abweichungen.

**Kopieren per Rechtsklick**

**Extras › Im Explorer-Kontextmenü anzeigen** trägt das Programm in das Rechtsklick-Menü des Explorers ein. Ein Rechtsklick auf einen Ordner öffnet Copy&Sync dann mit diesem Ordner als Quelle. Unter Windows 11 steht der Eintrag unter „Weitere Optionen anzeigen“.

<a id="cloud"></a>
## OneDrive und andere Cloud-Ordner

Liegt das Ziel in OneDrive (oder einem anderen synchronisierten Ordner), gibt es zwei Besonderheiten:

- **Das Ordner-Datum.** Die Synchronisierung gibt neuen Ordnern manchmal nachträglich das heutige Datum. Copy&Sync kontrolliert die Ordner deshalb nach dem Lauf weiter und setzt das richtige Datum erneut. Das Fenster muss dafür geöffnet bleiben. Die Dauer stellen Sie unter **Extras › Einstellungen › Ordnerdatum in OneDrive nachkontrollieren** ein.
- **Das Symbol „Synchronisierung ausstehend“.** Bleibt es im Explorer an Ordnern stehen, obwohl alles hochgeladen ist, kann **Extras › Cloud-Status der Zielordner bereinigen** helfen.

<a id="einstellungen"></a>
## Einstellungen, Sprache und Aussehen

**Extras › Einstellungen** (Strg+,). Links wählen Sie den Bereich, rechts stehen seine Einstellungen. Das Fenster lässt sich am Rand größer und kleiner ziehen; passt eine Seite nicht ganz hinein, rollt sie.

![Die Einstellungen](../img/de/einstellungen.png)

**Allgemein**

- **Sprache** – Deutsch oder Englisch. Beim allerersten Start nimmt das Programm die Sprache, die im Setup gewählt wurde, sonst die Sprache von Windows. Weitere Sprachen lassen sich als Sprachpaket ergänzen (siehe unten).
- **Sprachpakete** – eigene Übersetzungen, siehe unten.
- **Vor Verschieben und Synchronisieren nachfragen** – die Sicherheitsfrage vor dem Start.
- **Immer als Administrator starten** – siehe unten.
- **Nach neuen Versionen suchen** – einmal pro Woche fragt das Programm bei GitHub nach, ob es eine neue Version gibt, und bietet dann an, die Download-Seite zu öffnen. Es wird nichts heruntergeladen oder installiert, und es werden keine Einstellungen, Pfade oder Kennungen übertragen – GitHub erfährt wie bei jedem Seitenaufruf nur die IP-Adresse. Von Hand jederzeit über **Hilfe › Nach neuer Version suchen**.

**Darstellung**

- **Design** – HPC Grün, Ozean (Blau) oder Graphit (Grau).
- **Dunkelmodus** – dunkles Fenster, angenehm am Abend. Auch mit **Strg+D** oder dem Symbol rechts oben.

![Der Dunkelmodus](../img/de/dunkel.png)

- **Schlanke Scrollbalken** – moderne, schmale Rollbalken. Ausgeschaltet verwendet das Programm die Rollbalken von Windows.
- **Hilfe-Punkte anzeigen** – die kleinen „?“ an den Kacheln.

**Dashboard**

- **Bausteine** – jede Kachel ein- oder ausschalten, dazu **Fortschritt in der Kopfleiste**. Die Schalter wirken sofort im Hauptfenster; **Abbrechen** stellt den alten Stand wieder her. Beide Fortschrittsanzeigen dürfen aus sein.
- **Spalten** – zwei oder drei. Bei drei Spalten bekommt die Ausgabe eine eigene Spalte.
- **Größe der Kacheln** – jede Kachel ist so hoch wie ihr Inhalt. Am **Rand zur Nachbarspalte** breiter oder schmaler ziehen. Wo an der **Unterkante** ein kleiner Strich zu sehen ist (Optionen, Befehl, Fortschritt), lässt sich die Kachel dort flacher oder höher ziehen, an der **Ecke** beides. Ein Doppelklick auf die Unterkante stellt die automatische Höhe wieder her. Die Ausgabe füllt immer den Rest ihrer Spalte.
- **Kacheln fixieren** – nichts lässt sich mehr versehentlich verschieben oder ausblenden. **Anordnung zurücksetzen** stellt den Ausgangszustand wieder her.
- **Ansicht beim Programmstart** und **Lange Zeilen umbrechen** – für die Ausgabe.

**Fenster und Symbol**

- **Fortschritt als Symbol anzeigen** – minimiert wird das Programmsymbol zur Prozent-Kachel. Dazu **Farbe nach Aufgabenart** und **Bewegung zeigt das Tempo** (aus: ruhige Kachel ohne Equalizer).
- **Beim Minimieren** – in die Taskleiste oder in den Infobereich neben der Uhr. Ein Klick auf das Symbol im Infobereich holt das Fenster zurück, ein Rechtsklick bietet **Öffnen** und **Beenden**.
- **Beim Schließen (X)** – Programm beenden, in den Infobereich oder jedes Mal fragen. Läuft gerade ein Vorgang, fragt das Programm vor dem Beenden immer nach.
**Netzwerk und Cloud** – Netzlaufwerke beim Start einbinden und das Ordnerdatum in OneDrive nachkontrollieren (siehe oben).

**Bericht und E-Mail** – wie viele Dateien der Bericht höchstens auflistet, und **E-Mail einrichten …** für den Bericht nach geplanten Aufgaben (siehe [Bericht per E-Mail](#aufgaben)). Darüber steht, ob und womit der Versand eingerichtet ist.

**Eigene Sprachpakete**

Unter **Allgemein › Sprachpakete** exportiert **Vorlage exportieren** eine Datei mit allen Texten. Kopieren Sie die Datei, benennen Sie sie in `xx.lang.json` um (`xx` = Sprachkürzel, z. B. `fr`) und tragen Sie die Übersetzungen ein. Beim nächsten Öffnen der Einstellungen erscheint die Sprache in der Liste.

<a id="hilfepunkte"></a>
## Hilfe-Punkte

An jeder Kachel sitzt ein kleines **?**. Ein Klick darauf erklärt die Kachel in wenigen Sätzen. **Ganze Hilfe öffnen** führt von dort direkt an die passende Stelle dieser Anleitung.

![Ein Hilfe-Punkt](../img/de/hilfepunkt.png)

Das Fragezeichen bei **Optionen** erklärt immer den Bereich, der gerade zu sehen ist.

<a id="tasten"></a>
## Tastenkürzel

| Taste | Funktion |
| --- | --- |
| F1 | Diese Hilfe öffnen |
| F5 | Starten |
| Umschalt+F5 | Stoppen |
| F6 | Testlauf |
| F7 | Zeitstempel vergleichen |
| F8 | Pause / Fortsetzen |
| F9 | Nur Fehler und Warnungen anzeigen |
| F11 | Ausgabe als eigenes Fenster |
| Strg+O | Profil laden |
| Strg+S | Profil speichern |
| Strg+B | Bericht erstellen |
| Strg+W | Warteschlange |
| Strg+P | Aufgabe planen |
| Strg+G | Geplante Aufgaben |
| Strg+L | Fehlerliste |
| Strg+D | Dunkelmodus |
| Strg+, | Einstellungen |
| Strg+Umschalt+V | Robocopy-Befehl einfügen |
| Strg+E | Als PowerShell-Skript exportieren |

<a id="befehlszeile"></a>
## Befehlszeile (für Fortgeschrittene)

Das Programm lässt sich auch ohne Klicks starten – z. B. aus einer Verknüpfung oder einem Skript:

```
HPC-CopySync.exe Profil.json /start /beenden
```

| Angabe | Bedeutung |
| --- | --- |
| `Profil.json` | ein gespeichertes Profil; mehrere laufen nacheinander |
| `/start` | sofort starten, ohne Rückfragen |
| `/testlauf` | nur anzeigen, was passieren würde |
| `/beenden` | nach dem Lauf schließen |
| `/minimiert` | Fenster minimiert starten |
| `/stopp-bei-fehler` | Warteschlange beim ersten Fehler anhalten |
| `/protokoll:Datei` | Ausgabe in diese Datei schreiben |
| `/ueberwachen` | geöffnet bleiben und bei jeder Änderung automatisch starten |
| `/quelle:Ordner`, `/ziel:Ordner` | Quelle und Ziel vorgeben |

Ohne `/start` wird das Profil nur geladen.

**Exitcodes** – das Programm meldet das Ergebnis an Windows zurück:

| Code | Bedeutung |
| --- | --- |
| 0 bis 7 | erfolgreich |
| 8 | Fehler, Abbruch oder Abweichungen bei der Prüfung |
| 16 | nicht gestartet, z. B. Profil fehlt, Quelle nicht erreichbar oder Löschbremse |

Die Zahlen von robocopy selbst erklärt **Hilfe › Robocopy-Exitcodes**.

**Setup ohne Fenster:** `HPC-CopySync-Setup-2.3.0.exe /still` installiert für alle Benutzer. Die Lizenzbestimmungen gelten dabei als angenommen. Weitere Angaben: `/ich` (nur für mich), `/ordner:"…"`, `/desktop-`, `/kontext-`.

<a id="portabel"></a>
## Portable Version

Die portable Version braucht keine Installation. Sie läuft z. B. direkt vom USB-Stick.

1. Die ZIP-Datei `HPC-CopySync-Portable` entpacken – z. B. auf den USB-Stick.
2. `HPC-CopySync.exe` starten.

Das Programm erkennt die portable Version an der Datei **`portable.txt`** neben der exe. Dann speichert es alles im Unterordner **`Daten`** daneben: Einstellungen, Profile, Sprachpakete, Protokolle und Berichte. Im Benutzerprofil von Windows landet nichts. In der Statuszeile steht „Portable“.

> [!NOTE]
> Zwei Funktionen schreiben trotzdem in Windows auf dem jeweiligen PC, wenn Sie sie verwenden: **geplante Aufgaben** und das **Explorer-Kontextmenü**. Beide merken sich den Speicherort des Programms. Ändert sich der Laufwerksbuchstabe des USB-Sticks, funktionieren sie nicht mehr. Das Programm weist vorher darauf hin.

Ist der Ordner schreibgeschützt, verwendet das Programm die normalen Speicherorte.

<a id="faq"></a>
## Häufige Fragen

**Werden Dateien bei jedem Lauf neu kopiert?**
Nein. Was im Ziel schon aktuell ist, wird übersprungen. Passiert es trotzdem, schalten Sie **Optionen › Zeitstempel › 2-Sekunden-Toleranz** ein.

**Kann ich den Vorgang unterbrechen?**
Ja. **Pause** (F8) hält an, **Stoppen** bricht ab. Was schon kopiert ist, bleibt. Beim nächsten Start macht das Programm dort weiter.

**Ich habe versehentlich synchronisiert und im Ziel fehlen Dateien.**
Mit **Versionen aufheben** liegen sie im Ordner `_Versionen` im Ziel. Ohne diese Option sind sie gelöscht. Schalten Sie die Option am besten dauerhaft ein.

**Eine Datei lässt sich nicht kopieren.**
Öffnen Sie die **Fehlerliste** (Strg+L). Meist ist die Datei in einem anderen Programm geöffnet. Schließen Sie das Programm und klicken Sie auf **Erneut versuchen**.

**Wo liegen meine Einstellungen?**
Im Ordner `%APPDATA%\HPC CopySync`. Bei der portablen Version im Ordner `Daten` neben dem Programm. **Hilfe › Über** zeigt den Ort an.

**Der Rechner soll danach ausgehen.**
**Optionen › Sicherheit › Wenn fertig › Computer herunterfahren**.

**Wo finde ich die Protokolle?**
**Extras › Protokolle öffnen**.

**Etwas funktioniert nicht, aber es erscheint keine Fehlermeldung.**
Fehler, die das Programm abfängt und übergeht, schreibt es ins **Diagnoseprotokoll**: **Hilfe › Diagnoseprotokoll öffnen**. Die Datei `Diagnose.log` liegt im Ordner `Protokolle` bei den Einstellungen und bleibt auf Ihrem Rechner – es wird nichts verschickt. Für eine Fehlermeldung an uns hängen Sie die Datei an. Sie kann Ordner- und Dateinamen enthalten; entfernen Sie vorher, was Sie nicht weitergeben möchten.

**Kostet das Programm etwas?**
Nein. Copy&Sync ist Open Source (Lizenz GPL-3.0) und kostenlos – auch für die Nutzung im Unternehmen.
