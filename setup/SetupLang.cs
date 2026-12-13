using System;
using System.Collections.Generic;
using System.Globalization;

namespace RobocopyUI
{
    /// <summary>
    /// Sprache des Setups: Deutsch (Texte im Code) oder Englisch (Tabelle unten).
    /// Vorgabe nach der Windows-Anzeigesprache, umschaltbar im Fenster oder mit /sprache:de|en.
    /// Gleicher Name wie die Sprachklasse des Programms (src/Lang.cs), weil Theme.cs und Dialogs.cs geteilt werden.
    /// </summary>
    internal static class L
    {
        public static bool English = !string.Equals(SafeUiLanguage(), "de", StringComparison.OrdinalIgnoreCase);

        public static string Code => English ? "en" : "de";

        private static string SafeUiLanguage()
        {
            try { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; } catch { return "de"; }
        }

        public static string T(string s) => English && s != null && En.TryGetValue(s, out string t) ? t : s;

        public static string F(string s, params object[] args) => string.Format(T(s), args);

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Fenster, Schritte, Schaltflächen
            ["HPC Copy&Sync entfernen"] = "Remove HPC Copy&Sync",
            ["HPC Copy&Sync {0} installieren"] = "Install HPC Copy&Sync {0}",
            ["Programm entfernen"] = "Remove the program",
            ["Kopieren · Verschieben · Synchronisieren – mit Original-Zeitstempeln"] = "Copy · Move · Synchronize – with original timestamps",
            ["Deinstallation"] = "Uninstall",
            ["Entfernen"] = "Remove",
            ["Wird entfernt"] = "Removing",
            ["Fertig"] = "Finish",
            ["Willkommen"] = "Welcome",
            ["Optionen"] = "Options",
            ["Lizenz"] = "License",
            ["Installation"] = "Installation",
            ["Weiter"] = "Next",
            ["Zurück"] = "Back",
            ["Abbrechen"] = "Cancel",
            ["Schließen"] = "Close",
            ["Ja"] = "Yes",
            ["Nein"] = "No",
            ["Rückfrage"] = "Please confirm",
            ["Hinweis"] = "Note",
            ["Fehler"] = "Error",
            ["HPC Copy&Sync nicht entfernen und das Programm schließen?"] = "Keep HPC Copy&Sync and close this program?",
            ["Die Installation abbrechen?"] = "Cancel the installation?",

            // Willkommen
            ["Willkommen bei HPC Copy&Sync {0}"] = "Welcome to HPC Copy&Sync {0}",
            ["Kopiert, verschiebt und synchronisiert Ordner mit robocopy – Dateien und Ordner behalten dabei ihr Original-Datum, auch auf Netzlaufwerken und NAS."]
                = "Copies, moves and synchronizes folders with robocopy – files and folders keep their original dates, also on network drives and NAS.",
            ["Original-Zeitstempel für Dateien und Ordner"] = "Original timestamps for files and folders",
            ["„Erstellt“ und „Geändert“ bleiben erhalten, Ordnerzeiten werden am Ende nachgesetzt."] = "“Created” and “Modified” are kept; folder dates are restored at the end.",
            ["Prüfung nach dem Kopieren und Fehlerliste"] = "Verification after copying and error list",
            ["Byte für Byte vergleichen, Fehlgeschlagenes gezielt erneut versuchen."] = "Compare byte by byte, retry just the files that failed.",
            ["Versionen aufheben statt löschen"] = "Keep versions instead of deleting",
            ["Beim Synchronisieren landet Gelöschtes vorher im Versionsordner."] = "When synchronizing, deleted items go to the versions folder first.",
            ["Warteschlange, Zeitplanung und Kopierbericht"] = "Queue, scheduling and copy report",
            ["Mehrere Aufträge, Windows-Aufgabenplanung, Nachweis als PDF."] = "Several jobs, Windows Task Scheduler, proof as PDF.",
            ["HPC Copy&Sync {0} ist bereits installiert in {1} und wird erneut installiert – Einstellungen, Profile und geplante Aufgaben bleiben erhalten."]
                = "HPC Copy&Sync {0} is already installed in {1} and will be installed again – settings, profiles and scheduled tasks are kept.",
            ["HPC Copy&Sync {0} ist installiert in {1} und wird auf Version {2} aktualisiert – "]
                = "HPC Copy&Sync {0} is installed in {1} and will be updated to version {2} – ",
            ["Einstellungen, Profile und geplante Aufgaben bleiben erhalten."] = "settings, profiles and scheduled tasks are kept.",
            ["Der Programmordner heißt ab dieser Version „{0}“. Das Programm zieht dorthin um; der alte Ordner wird entfernt, Verknüpfungen und geplante Aufgaben werden umgestellt."] = "From this version on the program folder is called “{0}”. The program moves there; the old folder is removed, shortcuts and scheduled tasks are retargeted.",
            ["Windows 10 oder 11 · .NET Framework 4.8 (in Windows enthalten)"] = "Windows 10 or 11 · .NET Framework 4.8 (included in Windows)",

            // Lizenz
            ["Lizenzbestimmungen"] = "License terms",
            ["Bitte lesen Sie die Lizenzbestimmungen. Zum Installieren müssen Sie ihnen zustimmen."] = "Please read the license terms. You need to accept them to install.",
            ["Datenschutzerklärung"] = "Privacy policy",
            ["Ich stimme den Lizenzbestimmungen zu"] = "I accept the license terms",
            ["„Weiter“ ist möglich, sobald Sie zugestimmt haben."] = "“Next” becomes available once you accept.",
            ["Mit /still gelten die Lizenzbestimmungen als angenommen (siehe LICENSE und NOTICE).\n\n"] = "With /still the license terms count as accepted (see LICENSE and NOTICE).\n\n",

            // Optionen
            ["Wie soll installiert werden?"] = "How do you want to install?",
            ["Für alle Benutzer"] = "For all users",
            ["In „Programme“. Windows fragt nach Administratorrechten."] = "In “Program Files”. Windows asks for administrator rights.",
            ["Nur für mich"] = "Just for me",
            ["Im eigenen Benutzerordner – ohne Administratorrechte."] = "In your own user folder – no administrator rights needed.",
            ["Zielordner"] = "Destination folder",
            ["Ändern …"] = "Change …",
            ["Installationsordner wählen"] = "Choose the installation folder",
            ["Verknüpfung im Startmenü"] = "Shortcut in the Start menu",
            ["Verknüpfung auf dem Desktop"] = "Shortcut on the desktop",
            ["Im Explorer-Kontextmenü anzeigen"] = "Show in the Explorer context menu",
            ["Rechtsklick auf einen Ordner › „Mit HPC Copy&Sync kopieren …“"] = "Right-click a folder › “Copy with HPC Copy&Sync …”",
            ["Geplante Aufgaben auf diese Version umstellen ({0} gefunden)"] = "Switch scheduled tasks to this version ({0} found)",
            ["Aufgaben, die HPC Copy&Sync noch von einem anderen Ort starten (z. B. „Downloads“), nutzen dann die installierte Version."]
                = "Tasks that still start HPC Copy&Sync from another place (e.g. “Downloads”) will then use the installed version.",
            ["🛡  Installieren"] = "🛡  Install",
            ["Installieren"] = "Install",
            ["Windows fragt gleich nach Administratorrechten."] = "Windows will ask for administrator rights in a moment.",
            ["Platzbedarf: "] = "Space required: ",

            // Ablauf
            ["HPC Copy&Sync wird entfernt …"] = "Removing HPC Copy&Sync …",
            ["HPC Copy&Sync {0} wird installiert …"] = "Installing HPC Copy&Sync {0} …",
            ["Bitte einen Moment Geduld."] = "Please wait a moment.",
            ["Programmdateien kopieren"] = "Copying program files",
            ["Verknüpfungen anlegen"] = "Creating shortcuts",
            ["Kopieren mit Original-Zeitstempeln"] = "Copy with original timestamps",
            ["Startmenü-Verknüpfung nicht angelegt: "] = "Start menu shortcut not created: ",
            ["Desktop-Verknüpfung nicht angelegt: "] = "Desktop shortcut not created: ",
            ["Explorer-Kontextmenü"] = "Explorer context menu",
            ["Kontextmenü: "] = "Context menu: ",
            ["In „Apps und Features“ eintragen"] = "Registering in “Apps & features”",
            ["Kopieren, Verschieben und Synchronisieren mit Original-Zeitstempeln"] = "Copy, move and synchronize with original timestamps",
            ["Ereignisprotokoll-Quelle nicht eingetragen: "] = "Event log source not registered: ",
            ["Ältere Installation prüfen"] = "Checking for an older installation",
            ["Geplante Aufgaben umstellen"] = "Switching scheduled tasks",
            ["Verknüpfungen entfernen"] = "Removing shortcuts",
            ["Explorer-Kontextmenü entfernen"] = "Removing the Explorer context menu",
            ["Geplante Aufgaben entfernen"] = "Removing scheduled tasks",
            ["Aufgabe nicht entfernt: "] = "Task not removed: ",
            ["Programmdateien löschen"] = "Deleting program files",
            ["Die Datei konnte nicht gelöscht werden (noch geöffnet?): "] = "The file could not be deleted (still open?): ",
            ["Eintrag in „Apps und Features“ entfernen"] = "Removing the entry in “Apps & features”",
            ["Einstellungen und Profile löschen"] = "Deleting settings and profiles",
            ["Einstellungen: "] = "Settings: ",

            // Ergebnis
            ["HPC Copy&Sync wurde entfernt"] = "HPC Copy&Sync has been removed",
            ["HPC Copy&Sync wurde größtenteils entfernt"] = "HPC Copy&Sync has been removed for the most part",
            ["Einstellungen, Profile und Protokolle sind noch vorhanden – bei einer Neuinstallation geht es nahtlos weiter. Berichte und kopierte Dateien bleiben unberührt."]
                = "Settings, profiles and logs are still there – a new installation continues seamlessly. Reports and copied files are not touched.",
            ["Auch Einstellungen, Profile und Protokolle wurden gelöscht. Berichte und kopierte Dateien bleiben unberührt."]
                = "Settings, profiles and logs were deleted as well. Reports and copied files are not touched.",
            ["Installation abgeschlossen"] = "Installation complete",
            ["Installation fehlgeschlagen"] = "Installation failed",
            ["HPC Copy&Sync {0} wurde erneut installiert"] = "HPC Copy&Sync {0} has been installed again",
            ["HPC Copy&Sync wurde auf {0} aktualisiert"] = "HPC Copy&Sync has been updated to {0}",
            ["HPC Copy&Sync wurde nicht vollständig installiert. Bitte die Meldung unten prüfen und das Setup erneut starten."]
                = "HPC Copy&Sync was not installed completely. Please check the message below and start the setup again.",
            ["HPC Copy&Sync {0} ist installiert in {1}."] = "HPC Copy&Sync {0} is installed in {1}.",
            ["Eingerichtet: "] = "Set up: ",
            ["Startmenü"] = "Start menu",
            ["Desktop"] = "Desktop",
            ["{0} geplante Aufgabe startet jetzt die installierte Version."] = "{0} scheduled task now starts the installed version.",
            ["{0} geplante Aufgaben starten jetzt die installierte Version."] = "{0} scheduled tasks now start the installed version.",
            ["HPC Copy&Sync jetzt starten"] = "Start HPC Copy&Sync now",
            ["Normal"] = "Normal",
            ["Als Administrator"] = "As administrator",
            ["Immer als Administrator"] = "Always as administrator",
            ["„Immer als Administrator“: Windows fragt dann bei jedem Start nach. Später änderbar unter Extras › Einstellungen."] = "“Always as administrator”: Windows then asks at every start. Can be changed later under Tools › Settings.",

            // Entfernen
            ["Version {0} in {1} wird vom Computer entfernt."] = "Version {0} in {1} will be removed from this computer.",
            ["Einstellungen, Profile und Protokolle behalten"] = "Keep settings, profiles and logs",
            ["Liegen unter %APPDATA%\\HPC CopySync – praktisch bei einer Neuinstallation."] = "Stored in %APPDATA%\\HPC CopySync – handy for a new installation.",
            ["Geplante Aufgaben von HPC Copy&Sync löschen ({0})"] = "Delete the scheduled tasks of HPC Copy&Sync ({0})",
            ["Sonst starten sie später ins Leere."] = "Otherwise they would later start nothing.",
            ["Berichte, Protokolldateien in eigenen Ordnern und natürlich alle kopierten Dateien bleiben unberührt."]
                = "Reports, log files in your own folders and of course all copied files are not touched.",
            ["🛡  Entfernen"] = "🛡  Remove",

            // Meldungen
            ["Bitte einen Ordner angeben, nicht ein ganzes Laufwerk."] = "Please enter a folder, not a whole drive.",
            ["Der Zielordner ist ungültig."] = "The destination folder is not valid.",
            ["HPC Copy&Sync ist noch geöffnet und wird jetzt geschlossen.\n\nLäuft gerade ein Kopiervorgang, fragt das Programm vorher nach."]
                = "HPC Copy&Sync is still open and will be closed now.\n\nIf a copy is running, the program asks first.",
            ["HPC Copy&Sync läuft noch. Bitte das Programm schließen und es dann erneut versuchen."] = "HPC Copy&Sync is still running. Please close the program and try again.",
            ["Ohne Administratorrechte geht nur „Nur für mich“. Bitte diese Option wählen oder die Anfrage von Windows bestätigen."]
                = "Without administrator rights only “Just for me” is possible. Please choose that option or confirm the Windows prompt.",
            ["Die Installation ist fehlgeschlagen: "] = "The installation failed: ",
            ["Zum Entfernen werden Administratorrechte benötigt."] = "Administrator rights are needed to remove the program.",
            ["Fehler beim Entfernen: "] = "Error while removing: ",
            ["Unerwarteter Fehler: "] = "Unexpected error: ",
            ["HPC Copy&Sync ist auf diesem Computer nicht (mehr) installiert."] = "HPC Copy&Sync is not (or no longer) installed on this computer.",
            ["Bei /ordner fehlt der Ordner."] = "The folder is missing after /ordner.",
            ["Unbekannte Angabe: {0}"] = "Unknown argument: {0}",
            ["Entfernen: Deinstallieren.exe /deinstallieren [/still]\n"] = "Remove: Deinstallieren.exe /deinstallieren [/still]\n",
            ["Rückgabe: 0 ok · 1 Fehler · 2 falscher Aufruf · 3 Programm läuft · 5 keine Adminrechte"] = "Exit code: 0 ok · 1 error · 2 wrong call · 3 program is running · 5 no administrator rights",
        };
    }
}
