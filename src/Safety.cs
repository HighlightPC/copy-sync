using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace RobocopyUI
{
    // =========================================================================
    //  Fehlerliste (neu in 1.4): Dateien und Ordner, die nicht kopiert werden konnten
    // =========================================================================
    public sealed class FailedItem
    {
        public string Path = "", Rel = "", Action = "", Reason = "", Kind = "robocopy", Time = "";
        public int Code;
        public bool IsDir;
        public Settings Job;          // Auftrag, aus dem der Fehler stammt (für „Erneut versuchen“)
        public string JobName = "";

        public string Display => string.IsNullOrEmpty(Rel) ? Path : Rel;
        public string ErrorText => Kind == "robocopy"
            ? (Code > 0 ? $"{Code} – " : "") + (Reason.Length > 0 ? Reason : Action)
            : Reason;
        public string Hint => ErrorHints.For(Code, Kind);
    }

    public static class ErrorHints
    {
        /// <summary>Was der Benutzer bei einem Windows-Fehlercode tun kann (kurz, für die Fehlerliste).</summary>
        public static string For(int code, string kind = "robocopy")
        {
            if (kind == "Prüfung") return "Erneut versuchen kopiert die Datei noch einmal.";
            switch (code)
            {
                case 2: return "Datei wurde während des Kopierens gelöscht oder umbenannt.";
                case 3: return "Ordner nicht (mehr) vorhanden – Pfad prüfen.";
                case 5: return "Zugriff verweigert – Rechte prüfen oder als Administrator neu starten (Sicherungsmodus /B).";
                case 32: case 33: return "Datei ist geöffnet – Programm schließen und erneut versuchen.";
                case 53: case 67: return "Netzwerkpfad nicht erreichbar – Verbindung zum NAS prüfen.";
                case 59: case 64: case 121: case 1231: return "Netzwerk unterbrochen – erneut versuchen, ggf. Option /Z.";
                case 80: case 183: return "Ziel existiert bereits – erneut versuchen.";
                case 87: return "Ungültiger Parameter – Einstellungen prüfen.";
                case 112: case 39: return "Ziel ist voll – Speicherplatz freigeben.";
                case 123: return "Name enthält Zeichen, die das Ziel nicht erlaubt.";
                case 223: return "Datei ist für dieses Laufwerk zu groß – bei WebDAV begrenzt Windows die Dateigröße (meist 50 MB, höchstens 4 GB); über SMB verbinden. Wiederholen hilft nicht.";
                case 206: return "Pfad zu lang – kürzeren Zielpfad wählen.";
                case 1314: return "Recht fehlt – Kopierumfang „Daten, Attribute, Zeitstempel“ wählen.";
                case 1392: case 1393: return "Datei beschädigt – Datenträger prüfen (chkdsk).";
                case 1920: return "Datei nicht lesbar (z. B. OneDrive „nur online“) – erst herunterladen.";
                case 0: return "";
                default: return "Erneut versuchen; bleibt der Fehler, Ursache prüfen.";
            }
        }
    }

    /// <summary>
    /// Wertet robocopy-Fehlerblöcke aus. robocopy schreibt je Versuch:
    ///   „2026/12/08 19:41:07 FEHLER 32 (0x00000020) Datei wird kopiert D:\Fotos\a.jpg“
    ///   „Der Prozess kann nicht auf die Datei zugreifen …“
    ///   „Wartezeit von 5 Sekunden... Wiederholung...“  bzw. am Ende „FEHLER: Wiederholungsgrenze überschritten.“
    /// Nur endgültig gescheiterte Dateien kommen in die Liste – gelingt ein späterer Versuch, fällt sie heraus.
    /// </summary>
    public sealed class FailureCollector
    {
        private static readonly Regex ErrRx = new Regex(@"^(\d{4}/\d{2}/\d{2} \d{2}:\d{2}:\d{2}) (\S+) (\d+) \((0x[0-9A-Fa-f]+)\) (.*)$");
        private static readonly Regex PathRx = new Regex(@"(\\\\[^\\]+\\|[A-Za-z]:\\|/)");
        private readonly object sync = new object();
        private readonly string src, dst;
        private readonly List<FailedItem> final = new List<FailedItem>();
        private readonly Dictionary<string, FailedItem> byPath = new Dictionary<string, FailedItem>(StringComparer.OrdinalIgnoreCase);
        private FailedItem pending, lastRetried;
        private int stage;   // 1 = Beschreibung erwartet, 2 = Ausgang (Wiederholung oder endgültig) erwartet

        public FailureCollector(string sourceRoot, string destRoot)
        {
            src = Trim(sourceRoot); dst = Trim(destRoot);
        }

        private static string Trim(string p) => (p ?? "").TrimEnd('\\', '/');

        public static bool IsRetryLimit(string t) =>
            t.IndexOf("RETRY LIMIT", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("Wiederholungsgrenze", StringComparison.OrdinalIgnoreCase) >= 0;

        public static bool IsRetry(string t) =>
            !IsRetryLimit(t) && (t.StartsWith("Waiting ", StringComparison.OrdinalIgnoreCase) || t.StartsWith("Wartezeit", StringComparison.OrdinalIgnoreCase) ||
                                 t.IndexOf("Retrying", StringComparison.OrdinalIgnoreCase) >= 0);

        public static FailedItem ParseErrorLine(string line)
        {
            var m = ErrRx.Match((line ?? "").Trim());
            if (!m.Success) return null;
            var it = new FailedItem { Time = m.Groups[1].Value, Code = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) };
            string rest = m.Groups[5].Value.Trim();
            var pm = PathRx.Match(rest);
            if (pm.Success && pm.Index > 0) { it.Action = rest.Substring(0, pm.Index).Trim(); it.Path = rest.Substring(pm.Index).Trim(); }
            else { it.Action = rest; it.Path = ""; }
            it.IsDir = it.Path.EndsWith("\\") || it.Path.EndsWith("/") ||
                       it.Action.IndexOf("Verzeichnis", StringComparison.OrdinalIgnoreCase) >= 0 || it.Action.IndexOf("Directory", StringComparison.OrdinalIgnoreCase) >= 0;
            return it;
        }

        public void Feed(string line)
        {
            if (line == null) return;
            string t = line.Trim();
            if (t.Length == 0) return;
            lock (sync)
            {
                var err = ParseErrorLine(t);
                if (err != null)
                {
                    if (pending != null) Finalize(pending);
                    pending = err; stage = 1;
                    return;
                }
                if (pending != null && stage == 1) { pending.Reason = t; stage = 2; return; }
                if (pending != null && stage == 2)
                {
                    if (IsRetry(t)) { lastRetried = pending; pending = null; stage = 0; return; }
                    Finalize(pending); pending = null; stage = 0;
                    return;
                }
                if (IsRetryLimit(t) && lastRetried != null) { Finalize(lastRetried); lastRetried = null; }
            }
        }

        private void Finalize(FailedItem it)
        {
            string key = it.Path.Length > 0 ? it.Path : it.Action;
            it.Rel = Relative(it.Path);
            if (byPath.TryGetValue(key, out var old)) final.Remove(old);
            byPath[key] = it;
            if (final.Count < 5000) final.Add(it);
            if (lastRetried != null && string.Equals(lastRetried.Path, it.Path, StringComparison.OrdinalIgnoreCase)) lastRetried = null;
        }

        private string Relative(string full)
        {
            string p = Trim(full);
            foreach (var root in new[] { src, dst })
            {
                if (root.Length == 0) continue;
                if (string.Equals(p, root, StringComparison.OrdinalIgnoreCase)) return "";
                if (p.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) || p.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
                    return p.Substring(root.Length + 1).Replace('\\', Robo.Sep).Replace('/', Robo.Sep);
            }
            return null;
        }

        /// <summary>Ende der Ausgabe: offene Fehler gelten als endgültig.</summary>
        public List<FailedItem> Finish()
        {
            lock (sync)
            {
                if (pending != null) { Finalize(pending); pending = null; }
                return final.ToList();
            }
        }
    }

    // =========================================================================
    //  Versionierung (neu in 1.4): statt löschen/überschreiben in _Versionen\<Zeitpunkt> verschieben
    // =========================================================================
    public sealed class VersionItem
    {
        public string Rel;
        public bool IsDir, Extra;   // Extra = wird im Ziel gelöscht, sonst überschrieben
    }

    public sealed class VersionPlan
    {
        public readonly List<VersionItem> Items = new List<VersionItem>();
        public int Files => Items.Count(i => !i.IsDir);
        public int Dirs => Items.Count(i => i.IsDir);
        public int Deleted => Items.Count(i => i.Extra);
        public int Overwritten => Items.Count(i => !i.Extra);
    }

    public static class Versioner
    {
        public const string StampFormat = "yyyy-MM-dd_HH-mm-ss";
        private static readonly Regex SizeRx = new Regex(@"^\d[\d.,]*(\s?[kmgtKMGT])?$");
        private static readonly string[] OverwriteClasses = { "newer", "neuer", "older", "älter", "changed", "geändert", "tweaked", "optimiert" };

        /// <summary>Auflisten wie der echte Lauf (/L), aber mit vollen Pfaden (/FP) und ohne Protokoll.</summary>
        public static List<string> BuildListArgs(Settings s)
        {
            var a = Robo.BuildArgs(s, true);
            a.RemoveAll(x =>
            {
                string u = x.ToUpperInvariant();
                return u.StartsWith("/LOG") || u.StartsWith("/UNILOG") || u == "/TEE" || u.StartsWith("/RH:") || u.StartsWith("/IPG:") || u.StartsWith("/IORATE:") || u == "/J"
                    || u == "/NP" || u == "/NFL" || u == "/NDL" || u == "/NJH" || u == "/NJS" || u == "/BYTES" || u == "/V" || u == "/ETA" || u == "/FP"
                    || u == "/NC" || u == "/NS" || u == "/TS";      // ohne Klasse und Größe ließe sich die Liste nicht auswerten – es würde nichts versioniert
            });
            if (s.Threads <= 0 || s.Throttled) a.Add("/MT:8");
            a.AddRange(new[] { "/FP", "/NJH", "/NP", "/BYTES" });      // mit Zusammenfassung: sie liefert die Summen, die sonst eine zweite Analyse zählen müsste
            return a;
        }

        public static string RelOf(string full, string root) => Rel(full, root);

        private static string Rel(string full, string root)
        {
            string p = (full ?? "").TrimEnd('\\', '/');
            string r = (root ?? "").TrimEnd('\\', '/');
            if (p.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase) || p.StartsWith(r + "/", StringComparison.OrdinalIgnoreCase))
                return p.Substring(r.Length + 1).Replace('\\', Robo.Sep).Replace('/', Robo.Sep);
            if (!(p.StartsWith("\\\\") || (p.Length > 1 && p[1] == ':') || p.StartsWith("/")) && p.Length > 0)
                return p.Replace('\\', Robo.Sep).Replace('/', Robo.Sep);    // schon relativ
            return null;
        }

        /// <summary>Aus der /L-Ausgabe ermitteln, was im Ziel gelöscht (*EXTRA) oder überschrieben (Neuer/Älter/Geändert) würde.</summary>
        public static VersionPlan Parse(IEnumerable<string> lines, string srcRoot, string dstRoot)
        {
            var plan = new VersionPlan();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in lines)
            {
                if (string.IsNullOrEmpty(line) || line.IndexOf('\t') < 0) continue;
                var parts = line.Split('\t').Select(p => p.Trim()).Where(p => p.Length > 0).ToArray();
                if (parts.Length < 2) continue;
                string cls = parts[0], last = parts[parts.Length - 1];
                bool extra = cls.IndexOf("EXTRA", StringComparison.OrdinalIgnoreCase) >= 0;
                if (parts.Length == 2 && (last.EndsWith("\\") || last.EndsWith("/")))
                {
                    if (!extra) continue;
                    string r = Rel(last, dstRoot);
                    if (!string.IsNullOrEmpty(r) && seen.Add(r)) plan.Items.Add(new VersionItem { Rel = r, IsDir = true, Extra = true });
                    continue;
                }
                if (parts.Length < 3 || !SizeRx.IsMatch(parts[parts.Length - 2])) continue;
                string c = cls.ToLowerInvariant().TrimStart('*');
                if (!extra && !OverwriteClasses.Contains(c)) continue;
                string rel = extra ? Rel(last, dstRoot) : Rel(last, srcRoot) ?? Rel(last, dstRoot);
                if (!string.IsNullOrEmpty(rel) && seen.Add(rel)) plan.Items.Add(new VersionItem { Rel = rel, IsDir = false, Extra = extra });
            }
            // Dateien in Ordnern, die ohnehin als Ganzes versioniert werden, nicht doppelt
            var dirs = new HashSet<string>(plan.Items.Where(i => i.IsDir).Select(i => i.Rel.TrimEnd(Robo.Sep)), StringComparer.OrdinalIgnoreCase);
            if (dirs.Count > 0)
                plan.Items.RemoveAll(i => !i.IsDir && HasParentIn(i.Rel, dirs));
            return plan;
        }

        /// <summary>Betroffene Dateien und Ordner aus dem Ziel in den Versionsordner verschieben – Zeitstempel bleiben erhalten.</summary>
        public static (int moved, int failed, List<string> messages) Move(VersionPlan plan, string dstRoot, string stampDir, Func<bool> stop)
        {
            int moved = 0, failed = 0;
            var msgs = new List<string>();
            foreach (var it in plan.Items.OrderByDescending(i => i.IsDir))
            {
                if (stop()) break;
                string from = Robo.JoinRel(dstRoot, it.Rel), to = Robo.JoinRel(stampDir, it.Rel);
                try
                {
                    if (it.IsDir ? !Directory.Exists(from) : !File.Exists(from)) continue;   // inzwischen weg
                    string parent = Path.GetDirectoryName(to);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    bool sameVolume = string.Equals(Root(from), Root(to), StringComparison.OrdinalIgnoreCase);
                    if (it.IsDir)
                    {
                        if (sameVolume) Directory.Move(from, to);   // Umbenennen auf dem Server – schnell, Zeitstempel bleiben
                        else { CopyDirKeepTimes(from, to); DeleteDir(from); }
                    }
                    else
                    {
                        if (sameVolume) File.Move(from, to);
                        else { CopyFileKeepTimes(from, to); File.SetAttributes(from, FileAttributes.Normal); File.Delete(from); }
                    }
                    moved++;
                    if (msgs.Count < 200) msgs.Add($"    versioniert   {it.Rel}{(it.IsDir ? Robo.Sep.ToString() : "")}   ({(it.Extra ? "wäre gelöscht worden" : "wird überschrieben")})");
                }
                catch (Exception ex)
                {
                    failed++;
                    if (msgs.Count < 400) msgs.Add($"    FEHLER        {it.Rel}   –   {ex.Message}");
                }
            }
            return (moved, failed, msgs);
        }

        private static string Root(string p)
        {
            var m = Regex.Match(p, @"^(\\\\[^\\/]+[\\/][^\\/]+|[A-Za-z]:)");
            return m.Success ? m.Value : (Path.GetPathRoot(p) ?? "");
        }

        private static void CopyFileKeepTimes(string a, string b)
        {
            File.Copy(a, b, true);
            var fi = new FileInfo(a);
            File.SetCreationTimeUtc(b, fi.CreationTimeUtc);
            File.SetLastWriteTimeUtc(b, fi.LastWriteTimeUtc);
        }

        private static void CopyDirKeepTimes(string a, string b)
        {
            Directory.CreateDirectory(b);
            foreach (var f in Directory.GetFiles(a)) CopyFileKeepTimes(f, Path.Combine(b, Path.GetFileName(f)));
            foreach (var d in Directory.GetDirectories(a)) CopyDirKeepTimes(d, Path.Combine(b, Path.GetFileName(d)));
            var di = new DirectoryInfo(a);
            Directory.SetCreationTimeUtc(b, di.CreationTimeUtc);
            Directory.SetLastWriteTimeUtc(b, di.LastWriteTimeUtc);
        }

        /// <summary>Liegt die Datei in einem der Ordner (oder darunter)? Geht die übergeordneten Ordner der Datei durch.</summary>
        private static bool HasParentIn(string rel, HashSet<string> dirs)
        {
            for (int i = rel.LastIndexOf(Robo.Sep); i > 0; i = rel.LastIndexOf(Robo.Sep, i - 1))
                if (dirs.Contains(rel.Substring(0, i))) return true;
            return false;
        }

        private static void DeleteDir(string d)
        {
            // Schreibschutz aufheben, sonst scheitert das Löschen. Verknüpfte Ordner (Junctions, symbolische Links)
            // werden nicht betreten – Directory.Delete entfernt dort nur die Verknüpfung, nicht deren Ziel.
            var stack = new Stack<string>();
            stack.Push(d);
            while (stack.Count > 0)
            {
                string cur = stack.Pop();
                try
                {
                    foreach (var f in Directory.EnumerateFiles(cur))
                        try { var a = File.GetAttributes(f); if ((a & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, a & ~FileAttributes.ReadOnly); } catch (Exception dx) { Diag.Ignored(dx); }
                    foreach (var sub in Directory.EnumerateDirectories(cur))
                        try { if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0) stack.Push(sub); } catch (Exception dx) { Diag.Ignored(dx); }
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            }
            Directory.Delete(d, true);
        }

        public static bool TryParseStamp(string name, out DateTime t) =>
            DateTime.TryParseExact(name, StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out t);

        /// <summary>Versionen älter als <paramref name="days"/> Tage löschen (nur Ordner im Zeitstempel-Format).</summary>
        public static (int removed, int failed) Prune(string root, int days, DateTime now)
        {
            int removed = 0, failed = 0;
            if (days <= 0 || !Directory.Exists(root)) return (0, 0);
            foreach (var d in Directory.GetDirectories(root))
            {
                if (!TryParseStamp(Path.GetFileName(d), out var t) || t >= now.AddDays(-days)) continue;
                try { DeleteDir(d); removed++; } catch { failed++; }
            }
            return (removed, failed);
        }
    }
}
