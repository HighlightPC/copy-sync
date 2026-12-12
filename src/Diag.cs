using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace RobocopyUI
{
    // =========================================================================
    //  Diagnoseprotokoll: Fehler, die das Programm abfängt und übergeht, landen hier statt spurlos zu verschwinden.
    //  Datei: <Datenordner>\Protokolle\Diagnose.log (höchstens 1 MB, danach Diagnose.alt.log).
    //  Nur auf diesem Rechner – es wird nichts verschickt. Für den Support: Hilfe › Diagnoseprotokoll öffnen.
    // =========================================================================
    public static class Diag
    {
        public const long MaxBytes = 1024 * 1024;
        /// <summary>Höchstens so viele Einträge je Stelle im Code und Programmstart – Schleifen sollen das Protokoll nicht fluten.</summary>
        public const int PerSiteLimit = 20;
        /// <summary>Höchstens so viele Einträge je Programmstart.</summary>
        public const int SessionLimit = 1000;

        private static readonly object sync = new object();
        private static readonly Dictionary<string, int> perSite = new Dictionary<string, int>(StringComparer.Ordinal);
        private static int written;
        private static bool headerDone;
        private static string fileOverride;

        /// <summary>Pfad des Protokolls (für Tests umlenkbar).</summary>
        public static string File
        {
            get => fileOverride ?? Path.Combine(AppPaths.Logs, "Diagnose.log");
            internal set { lock (sync) { fileOverride = value; perSite.Clear(); written = 0; headerDone = false; } }
        }

        public static string OldFile => Path.Combine(Path.GetDirectoryName(File) ?? ".", "Diagnose.alt.log");

        /// <summary>
        /// Abgefangener Fehler, nach dem das Programm normal weiterarbeitet (z. B. ein Ordnerdatum ließ sich nicht lesen).
        /// Stelle im Code (Datei, Zeile, Methode) ergänzt der Compiler.
        /// </summary>
        public static void Ignored(Exception ex, string note = null,
                                   [CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            if (ex == null) return;
            string site = SafeFileName(file) + ":" + line;
            Write(site, $"[{site} {member}]  {ex.GetType().Name}: {OneLine(ex.Message)}" + (string.IsNullOrEmpty(note) ? "" : "  –  " + note));
        }

        /// <summary>Schwerer Fehler (unbehandelte Ausnahme) – mit vollständigem Stack, ohne Mengenbegrenzung je Stelle.</summary>
        public static void Error(string what, Exception ex)
        {
            Write(null, "FEHLER  " + what + (ex != null ? "\r\n" + ex : ""));
        }

        /// <summary>Hinweis ohne Ausnahme, z. B. „Update-Prüfung: keine Verbindung“.</summary>
        public static void Info(string text,
                                [CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            string site = SafeFileName(file) + ":" + line;
            Write(site, $"[{site} {member}]  {OneLine(text)}");
        }

        private static void Write(string site, string text)
        {
            try
            {
                lock (sync)
                {
                    if (written >= SessionLimit) return;
                    if (site != null)
                    {
                        perSite.TryGetValue(site, out int n);
                        perSite[site] = ++n;
                        if (n > PerSiteLimit) return;
                        if (n == PerSiteLimit) text += "  (weitere Meldungen dieser Stelle bis zum nächsten Start nicht mehr protokolliert)";
                    }
                    written++;
                    if (written == SessionLimit) text += "\r\n(Grenze von " + SessionLimit + " Einträgen je Start erreicht – bis zum nächsten Start keine weiteren Einträge)";
                    string f = File;
                    Directory.CreateDirectory(Path.GetDirectoryName(f) ?? ".");
                    Rotate(f);
                    var sb = new StringBuilder();
                    if (!headerDone)
                    {
                        headerDone = true;
                        sb.Append("\r\n=== ").Append(DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss")).Append("  ").Append(Header()).Append(" ===\r\n");
                    }
                    sb.Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append("  ").Append(text).Append("\r\n");
                    System.IO.File.AppendAllText(f, sb.ToString(), new UTF8Encoding(false));
                }
            }
            catch { /* Das Diagnoseprotokoll selbst darf nie einen Fehler auslösen */ }
        }

        private static void Rotate(string f)
        {
            var fi = new FileInfo(f);
            if (!fi.Exists || fi.Length < MaxBytes) return;
            string old = OldFile;
            if (System.IO.File.Exists(old)) System.IO.File.Delete(old);
            System.IO.File.Move(f, old);
        }

        /// <summary>Kopfzeile je Programmstart: Version, Windows, Rechte, Speicherort – ohne Benutzer- oder Rechnernamen.</summary>
        private static string Header()
        {
            string ver = typeof(Diag).Assembly.GetName().Version?.ToString(3) ?? "?";
            string admin;
            try { admin = Robo.IsAdmin() ? "Administrator" : "Standardbenutzer"; } catch { admin = "?"; }
            string mode;
            try { mode = AppPaths.Portable ? "portabel" : "installiert"; } catch { mode = "?"; }
            return $"HPC Copy&Sync {ver}  ·  {Environment.OSVersion.VersionString}{(Environment.Is64BitOperatingSystem ? " 64-Bit" : "")}  ·  " +
                   $".NET {Environment.Version}  ·  {admin}  ·  {mode}";
        }

        private static string SafeFileName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "?";
            int i = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
            return i >= 0 ? path.Substring(i + 1) : path;
        }

        private static string OneLine(string s) => (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
    }
}
