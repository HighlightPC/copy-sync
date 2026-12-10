using System;
using System.IO;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Speicherorte (neu in 1.8)
    //  Installiert: Einstellungen unter %APPDATA%\HPC CopySync, Berichte unter Dokumente.
    //  Portable: liegt neben der exe eine Datei „portable.txt“, bleibt alles im Unterordner „Daten“
    //  neben dem Programm – nichts im Benutzerprofil, das Programm lässt sich samt Daten mitnehmen.
    // =========================================================================
    public static class AppPaths
    {
        public const string Marker = "portable.txt";

        /// <summary>Ordner, in dem die exe liegt.</summary>
        public static readonly string ExeDir;
        /// <summary>Portable-Modus aktiv (Datei „portable.txt“ neben der exe und Ordner beschreibbar).</summary>
        public static readonly bool Portable;
        /// <summary>„portable.txt“ gefunden, aber der Ordner ist schreibgeschützt – es gelten die normalen Speicherorte.</summary>
        public static readonly bool PortableReadOnly;
        /// <summary>Ordner für Einstellungen, Profile, Aufgaben und Protokolle.</summary>
        public static readonly string Data;

        /// <summary>Name bis Version 1.9 – nur noch, um vorhandene Einstellungen, Aufgaben und Berichte zu übernehmen.</summary>
        public const string LegacyName = "HPC TrueCopy";
        private static readonly string legacyData;

        static AppPaths()
        {
            try { ExeDir = Path.GetDirectoryName(Application.ExecutablePath) ?? "."; } catch { ExeDir = "."; }
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            Data = Path.Combine(roaming, "HPC CopySync");
            legacyData = Path.Combine(roaming, LegacyName);
            try
            {
                if (File.Exists(Path.Combine(ExeDir, Marker)))
                {
                    string dir = Path.Combine(ExeDir, "Daten");
                    Directory.CreateDirectory(dir);
                    string probe = Path.Combine(dir, ".schreibtest");
                    File.WriteAllText(probe, "");
                    File.Delete(probe);
                    Data = dir;
                    Portable = true;
                }
            }
            catch { PortableReadOnly = true; }
            if (Portable) return;
            // Einstellungen einer Version bis 1.9 übernehmen: Der Ordner zieht einmalig um. Geht das nicht (z. B. läuft noch
            // ein altes Fenster), bleibt für diesen Start der alte Ordner in Gebrauch – es geht nichts verloren.
            try { if (!Directory.Exists(Data) && Directory.Exists(legacyData)) Directory.Move(legacyData, Data); }
            catch { }
            try { if (!Directory.Exists(Data) && Directory.Exists(legacyData)) Data = legacyData; } catch { }
        }

        /// <summary>Gespeicherte Pfade in den früheren Einstellungsordner (geplante Aufgaben, Warteschlange, Verlauf) auf den neuen umlenken.</summary>
        public static string Fix(string path)
        {
            try
            {
                if (Portable || string.IsNullOrEmpty(path) || string.Equals(Data, legacyData, StringComparison.OrdinalIgnoreCase)) return path;
                string p = path.Trim().Trim('"');
                if (p.Length > legacyData.Length && p.StartsWith(legacyData, StringComparison.OrdinalIgnoreCase) &&
                    (p[legacyData.Length] == '\\' || p[legacyData.Length] == '/') && !File.Exists(p) && !Directory.Exists(p))
                    return Data + p.Substring(legacyData.Length);
            }
            catch { }
            return path;
        }

        /// <summary>
        /// Umgebungsvariablen für die Testumgebung (Linux/Mono). Unter Windows werden sie ignoriert –
        /// sonst könnte eine Variable im Benutzerprofil ein mit Administratorrechten laufendes Programm umlenken.
        /// </summary>
        public static string TestEnv(string name)
        {
            try { return Environment.OSVersion.Platform == PlatformID.Win32NT ? null : Environment.GetEnvironmentVariable(name); }
            catch { return null; }
        }

        public static string Logs => Path.Combine(Data, "Protokolle");
        public static string Languages => Path.Combine(Data, "Sprachen");
        public static string Help => Path.Combine(Data, "Hilfe");

        /// <summary>Ordner für automatische Berichte, wenn kein eigener gewählt ist.</summary>
        public static string Reports => reports ?? (reports = FindReports());
        private static string reports;

        private static string FindReports()
        {
            if (Portable) return Path.Combine(Data, "Berichte");
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string now = Path.Combine(docs, "HPC CopySync Berichte"), old = Path.Combine(docs, LegacyName + " Berichte");
            try { if (!Directory.Exists(now) && Directory.Exists(old)) Directory.Move(old, now); } catch { }
            try { if (!Directory.Exists(now) && Directory.Exists(old)) return old; } catch { }
            return now;
        }
    }
}
