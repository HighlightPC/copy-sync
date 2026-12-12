using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text;
using System.Text.RegularExpressions;

namespace RobocopyUI
{
    // =========================================================================
    //  Zusammenfassung am Ende der robocopy-Ausgabe (sprachunabhängig)
    // =========================================================================
    /// <summary>
    /// Die drei Zeilen Verzeichnisse / Dateien / Bytes mit den Spalten
    /// Insgesamt, Kopiert, Übersprungen, Keine Übereinstimmung, Fehler, Extras.
    /// Erkannt wird nur über die Reihenfolge – die Beschriftung hängt von der Windows-Sprache ab.
    /// </summary>
    public sealed class RoboSummary
    {
        public long[] Dirs, Files, Bytes;   // je 6 Werte
        public bool Valid => Files != null && Bytes != null;

        public long FilesTotal => Files?[0] ?? 0;
        public long FilesCopied => Files?[1] ?? 0;
        public long FilesSkipped => Files?[2] ?? 0;
        public long FilesMismatch => Files?[3] ?? 0;
        public long FilesFailed => Files?[4] ?? 0;
        public long FilesExtra => Files?[5] ?? 0;
        public long BytesCopied => Bytes?[1] ?? 0;
        public long BytesSkipped => Bytes?[2] ?? 0;
        public long DirsFailed => Dirs?[4] ?? 0;

        private const string Num = @"(\d[\d.,]*(?:\s[kmgtKMGT])?)";
        private static readonly Regex Row = new Regex(@"^\s*[^:\d\t]+?\s*:\s+" + Num + @"\s+" + Num + @"\s+" + Num + @"\s+" + Num + @"\s+" + Num + @"\s+" + Num + @"\s*$");

        /// <summary>Eine Zeile der Zusammenfassung (6 Zahlenspalten) erkennen.</summary>
        public static bool TryParseRow(string line, out long[] values)
        {
            values = null;
            var m = Row.Match(line ?? "");
            if (!m.Success) return false;
            values = new long[6];
            for (int i = 0; i < 6; i++) values[i] = ParseSize(m.Groups[i + 1].Value);
            return true;
        }

        public static RoboSummary Parse(IEnumerable<string> lines)
        {
            var rows = new List<long[]>();
            foreach (var line in lines)
            {
                if (line == null) continue;
                if (line.TrimStart().StartsWith("---")) { rows.Clear(); continue; }   // nur der letzte Block zählt
                var m = Row.Match(line);
                if (!m.Success) continue;
                var v = new long[6];
                for (int i = 0; i < 6; i++) v[i] = ParseSize(m.Groups[i + 1].Value);
                rows.Add(v);
            }
            var s = new RoboSummary();
            if (rows.Count >= 3) { s.Dirs = rows[0]; s.Files = rows[1]; s.Bytes = rows[2]; }
            return s;
        }

        /// <summary>"4.2 m", "4,2 m", "12345", "1.234" (Tausender) → Bytes.</summary>
        public static long ParseSize(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return 0;
            char unit = char.ToLowerInvariant(text[text.Length - 1]);
            double mult = unit == 'k' ? 1024d : unit == 'm' ? 1024d * 1024 : unit == 'g' ? 1024d * 1024 * 1024 : unit == 't' ? 1024d * 1024 * 1024 * 1024 : 0;
            if (mult > 0)
            {
                string n = text.Substring(0, text.Length - 1).Trim().Replace(',', '.');
                return double.TryParse(n, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? (long)(d * mult) : 0;
            }
            string digits = new string(text.Where(char.IsDigit).ToArray());
            return long.TryParse(digits, out long l) ? l : 0;
        }
    }

    // =========================================================================
    //  Live-Auswertung der robocopy-Ausgabe (Fortschritt + Liste kopierter Dateien)
    // =========================================================================
    public sealed class CopiedFile
    {
        public string Rel;     // relativ zur Quelle, mit Robo.Sep
        public long Size;
    }

    public sealed class RunTracker
    {
        private readonly object sync = new object();
        private readonly string srcRoot;
        private readonly Queue<string> tail = new Queue<string>();
        private string currentDir = "";

        public readonly long TotalFiles, TotalBytes;     // aus der Vorab-Analyse, sonst 0
        public long DoneFiles, DoneBytes, Extras, ErrorLines;
        public readonly List<CopiedFile> Copied = new List<CopiedFile>();
        public readonly List<string> Errors = new List<string>();
        public bool HasTotals => TotalFiles > 0 || TotalBytes > 0;

        private static readonly Regex SizeRx = new Regex(@"^\d[\d.,]*(\s?[kmgtKMGT])?$");
        private static readonly Regex PctRx = new Regex(@"^\s*(\d{1,3}(?:[.,]\d+)?)%\s*$");
        private long curSize;          // Datei, die robocopy gerade kopiert (ohne /MT steht ihre Zeile vor dem Kopieren)
        private double curPct = -1;    // Fortschritt innerhalb dieser Datei, -1 = unbekannt
        /// <summary>true ohne /MT: robocopy schreibt die Dateizeile vor dem Kopieren, mit /MT erst danach.</summary>
        public bool LinesBeforeCopy;
        /// <summary>Zeichen, die robocopy ausgegeben hat – sie stecken mit in den Schreib-Bytes des Prozesses.</summary>
        public long OutputChars;
        /// <summary>Dateien, die robocopy nach allen Wiederholungen nicht kopieren konnte (nur ohne /MT erkennbar).</summary>
        public long FailedFiles;

        // Wiederholungen: robocopy beginnt eine Datei nach einem Fehler von vorn. Was der gescheiterte Versuch
        // schon geschrieben hatte, steckt in den Schreib-Bytes des Prozesses und darf nicht als Fortschritt zählen.
        private bool curError;         // laufende Datei hatte einen Fehler und ist seither nicht bei 100 % angekommen
        private bool sawPercent;       // robocopy gibt Prozentzeilen aus (ohne /NP) – nur dann ist „fertig“ erkennbar
        private bool retryReset;       // beim nächsten Abruf die verlorenen Bytes neu bestimmen
        private long rawWritten = -1;  // zuletzt gelesene Schreib-Bytes des Prozesses
        private long wasted;           // Bytes gescheiterter Versuche
        private long shown;            // höchster angezeigter Stand – die Anzeige läuft nie rückwärts

        /// <summary>Fortschrittszeile von robocopy innerhalb einer Datei („ 12.5%“) – nur ohne /NP und ohne /MT.</summary>
        public static bool IsProgressLine(string line) => line != null && PctRx.IsMatch(line);

        private static readonly Regex ErrorRx = new Regex(@"^\d{4}/\d{2}/\d{2} \d{2}:\d{2}:\d{2} \S+ \d+ \(0x[0-9A-Fa-f]+\)");

        public RunTracker(string sourceRoot, long totalFiles, long totalBytes)
        {
            srcRoot = (sourceRoot ?? "").TrimEnd('\\', '/');
            TotalFiles = totalFiles; TotalBytes = totalBytes;
        }

        public void Feed(string line)
        {
            if (line == null) return;
            Interlocked.Add(ref OutputChars, line.Length + 2);
            var pm = PctRx.Match(line);
            if (pm.Success)
            {
                if (double.TryParse(pm.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Float,
                                    System.Globalization.CultureInfo.InvariantCulture, out double pct))
                    lock (sync)
                    {
                        curPct = Math.Max(0, Math.Min(100, pct));
                        sawPercent = true;
                        if (curPct >= 100) curError = false;    // (wieder) vollständig kopiert
                    }
                return;
            }
            lock (sync)
            {
                tail.Enqueue(line);
                if (tail.Count > 60) tail.Dequeue();

                if (ErrorRx.IsMatch(line))
                {
                    ErrorLines++;
                    if (Errors.Count < 200) Errors.Add(line.Trim());
                    // Fehler mitten in einer Datei (ohne /MT): Sie beginnt beim nächsten Versuch von vorn
                    if (LinesBeforeCopy && curSize > 0 && curPct < 100) { curError = true; curPct = -1; }
                    if (!LinesBeforeCopy) DropFailedAttempt(line);
                    retryReset = true;
                    return;
                }
                if (line.IndexOf('\t') < 0) return;

                var parts = line.Split('\t').Select(p => p.Trim()).Where(p => p.Length > 0).ToArray();
                if (parts.Length < 2) return;
                // Mit /MT hängt robocopy bei einem neuen Versuch „ Wiederholung...“ an die Dateizeile – das gehört nicht zum Namen
                string last = RetrySuffix.Replace(parts[parts.Length - 1], "");

                // Ordnerzeile:  "<Klasse> <Anzahl>\t<Pfad>\"
                if (last.EndsWith("\\") || last.EndsWith("/"))
                {
                    if (parts[0].IndexOf("EXTRA", StringComparison.OrdinalIgnoreCase) < 0) currentDir = last;
                    return;
                }
                // Dateizeile:  "<Klasse>\t<Größe>\t<Name>"
                if (parts.Length < 3 || !SizeRx.IsMatch(parts[parts.Length - 2])) return;
                long size = RoboSummary.ParseSize(parts[parts.Length - 2]);
                if (parts[0].IndexOf("EXTRA", StringComparison.OrdinalIgnoreCase) >= 0) { Extras++; return; }

                DropFailedFile();
                DoneFiles++;
                DoneBytes += size;
                curSize = size; curPct = -1;
                string full = IsRooted(last) ? last : currentDir + last;
                string rel = RelativeToSource(full);
                if (rel != null && Copied.Count < 2_000_000) Copied.Add(new CopiedFile { Rel = rel, Size = size });
            }
        }

        private static readonly Regex RetrySuffix = new Regex(@"\s+(Wiederholung|Retrying)\s*\.\.\.\s*$", RegexOptions.IgnoreCase);

        /// <summary>
        /// Mit /MT nennt robocopy eine Datei bei jedem Versuch erneut und meldet danach den Fehler. Der gescheiterte Versuch
        /// kommt wieder aus der Zählung – sonst stünde eine Datei bei drei Wiederholungen viermal in der Liste der kopierten Dateien.
        /// Gelingt ein späterer Versuch, zählt dessen Zeile.
        /// </summary>
        private void DropFailedAttempt(string errorLine)
        {
            var err = FailureCollector.ParseErrorLine(errorLine);
            if (err == null || err.IsDir || err.Path.Length == 0) return;
            string rel = RelativeToSource(err.Path);
            if (rel == null) return;
            for (int i = Copied.Count - 1, seen = 0; i >= 0 && seen < 4096; i--, seen++)
            {
                if (!string.Equals(Copied[i].Rel, rel, StringComparison.OrdinalIgnoreCase)) continue;
                DoneFiles = Math.Max(0, DoneFiles - 1);
                DoneBytes = Math.Max(0, DoneBytes - Copied[i].Size);
                Copied.RemoveAt(i);
                return;
            }
        }

        /// <summary>
        /// robocopy meldet Dateien, die es nur im Ziel gibt, in jedem Modus als „*EXTRA“. Gelöscht werden sie nur beim
        /// Synchronisieren (/MIR, /PURGE) – beim Kopieren bleiben sie unangetastet, und so muss es auch dastehen.
        /// </summary>
        public static string ExtrasText(long extras, bool purges, bool dryRun) =>
            !purges ? $"{extras:N0} nur im Ziel vorhanden (bleiben erhalten)"
            : dryRun ? $"{extras:N0} würden gelöscht" : $"{extras:N0} im Ziel gelöscht";

        private static bool IsRooted(string p) => p.StartsWith("\\\\") || (p.Length > 2 && p[1] == ':');

        private string RelativeToSource(string full)
        {
            if (!full.StartsWith(srcRoot, StringComparison.OrdinalIgnoreCase)) return null;
            string rel = full.Substring(srcRoot.Length).TrimStart('\\', '/');
            return rel.Length == 0 ? null : rel.Replace('\\', Robo.Sep).Replace('/', Robo.Sep);
        }

        public List<string> Tail() { lock (sync) return tail.ToList(); }

        /// <summary>
        /// Macht robocopy-Zeilen mit Tabulatoren für die Ausgabe kompakt, damit Dateinamen sichtbar bleiben:
        /// „	    Neue Datei  		   4.2 m	IMG.jpg“ → „  Neue Datei        4.2 m  IMG.jpg“.
        /// </summary>
        public static string Pretty(string line)
        {
            if (string.IsNullOrEmpty(line) || line.IndexOf('\t') < 0) return line;
            var parts = line.Split('\t').Select(p => p.Trim()).Where(p => p.Length > 0).ToArray();
            if (parts.Length == 0) return "";
            string last = parts[parts.Length - 1];
            if (parts.Length == 2 && (last.EndsWith("\\") || last.EndsWith("/")))
                return $"{parts[0],8}  {last}";
            if (parts.Length >= 3 && SizeRx.IsMatch(parts[parts.Length - 2]))
                return $"  {string.Join(" ", parts.Take(parts.Length - 2)),-16}{parts[parts.Length - 2],9}  {last}";
            return "  " + string.Join("  ", parts);
        }

        /// <summary>
        /// Die vorige Datei ist nach allen Wiederholungen gescheitert (Fehler, danach keine 100 % mehr):
        /// Sie war beim Nennen schon mitgezählt und kommt wieder heraus. Ohne Prozentzeilen (/NP) nicht erkennbar.
        /// </summary>
        private void DropFailedFile()
        {
            if (!curError || !sawPercent || !LinesBeforeCopy) { curError = false; return; }
            DoneFiles = Math.Max(0, DoneFiles - 1);
            DoneBytes = Math.Max(0, DoneBytes - curSize);
            FailedFiles++;
            curError = false; curSize = 0; curPct = -1;
        }

        /// <summary>Am Ende des Laufs: auch die letzte Datei kann gescheitert sein.</summary>
        public void Finish() { lock (sync) DropFailedFile(); }

        public (long files, long bytes, long extras, long errors) Snapshot()
        {
            lock (sync) return (DoneFiles, TrackedBytes(), Extras, ErrorLines);
        }

        /// <summary>
        /// Ohne /MT meldet robocopy eine Datei vor dem Kopieren: den noch fehlenden Teil abziehen –
        /// laut Prozentzeilen, ohne diese (/NP) die ganze Datei. Mit /MT steht die Zeile erst nach dem Kopieren.
        /// </summary>
        private long TrackedBytes()
        {
            long open = !LinesBeforeCopy ? 0 : curPct >= 0 ? (long)(curSize * (100 - curPct) / 100) : curSize;
            return Math.Max(0, DoneBytes - open);
        }

        /// <summary>
        /// Fortschritt in Bytes für die Anzeige: das Größere aus der Ausgabe von robocopy und den tatsächlich
        /// geschriebenen Bytes des Prozesses (zeigt den Fortschritt auch innerhalb großer Dateien und mit /MT).
        /// processWritten = Schreib-Bytes des robocopy-Prozesses (-1 = gerade nicht lesbar, der letzte Wert gilt weiter);
        /// outputFactor = wie oft jedes ausgegebene Zeichen darin steckt (Fenster 1, plus Protokoll 1 bzw. Unicode 2).
        /// Nach einem Fehler zählen die Bytes des gescheiterten Versuchs nicht. Der Wert wird nie kleiner.
        /// </summary>
        public long Progress(long processWritten, int outputFactor)
        {
            lock (sync)
            {
                long tracked = TrackedBytes();
                if (processWritten >= 0) rawWritten = processWritten;
                long live = 0;
                if (rawWritten > 0)
                {
                    long net = Math.Max(0, rawWritten - Interlocked.Read(ref OutputChars) * Math.Max(0, outputFactor));
                    if (retryReset)
                    {
                        // Was bis jetzt sicher fertig ist; alles darüber hinaus gehört zum gescheiterten Versuch.
                        // Mit /MT sind das nur die gemeldeten Dateien – die Anzeige wartet dann, bis der echte Fortschritt aufholt.
                        wasted = Math.Max(wasted, net - tracked);
                        retryReset = false;
                    }
                    live = Math.Max(0, net - wasted);
                }
                shown = Math.Max(shown, Math.Max(tracked, live));
                return shown;
            }
        }

        public List<CopiedFile> CopiedSnapshot() { lock (sync) return Copied.ToList(); }

        /// <summary>
        /// Dateien für die Prüfung nach dem Kopieren: jede nur einmal, und ohne die, die robocopy endgültig nicht kopieren konnte –
        /// die stehen schon als Fehler in der Liste und würden sonst zusätzlich als „fehlt im Ziel“ gemeldet.
        /// </summary>
        public static List<CopiedFile> ForVerify(IEnumerable<CopiedFile> copied, IEnumerable<FailedItem> failed, out int skipped)
        {
            var bad = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (failed != null) foreach (var f in failed) if (!f.IsDir && !string.IsNullOrEmpty(f.Rel)) bad.Add(f.Rel);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<CopiedFile>();
            skipped = 0;
            foreach (var c in copied)
            {
                if (bad.Contains(c.Rel)) { if (seen.Add(c.Rel)) skipped++; continue; }
                if (seen.Add(c.Rel)) list.Add(c);
            }
            return list;
        }
        /// <summary>Nur der Anfang der Liste (für den Bericht) und die Gesamtzahl – die ganze Liste kann danach freigegeben werden.</summary>
        public (List<CopiedFile> head, int count) CopiedHead(int max) { lock (sync) return (Copied.Take(max).ToList(), Math.Max(copiedCount, Copied.Count)); }
        private int copiedCount;
        /// <summary>Dateiliste nach dem Lauf freigeben (bei 500.000 Dateien rund 90 MB).</summary>
        public void ReleaseCopied() { lock (sync) { copiedCount = Math.Max(copiedCount, Copied.Count); Copied.Clear(); Copied.TrimExcess(); } }
    }

    // =========================================================================
    //  Zwischenstand einer Analyse (robocopy /L): Ordnerzeilen nennen die Zahl der Dateien im Ordner
    // =========================================================================
    public sealed class ScanProgress
    {
        private long dirs, files;
        // „\t                   12\tC:\Quelle\Sub\“ bzw. „\t  Neues Verz.         3\tC:\…\“ – Zahl am Ende der vorletzten Spalte
        private static readonly Regex CountRx = new Regex(@"(-?\d+)\s*$");

        public (long dirs, long files) Counts => (Interlocked.Read(ref dirs), Interlocked.Read(ref files));

        /// <summary>Zeile auswerten. true = Ordnerzeile (für die Zusammenfassung nicht gebraucht).</summary>
        public bool Feed(string line)
        {
            if (line == null || line.IndexOf('\t') < 0) return false;
            var parts = line.Split('\t').Select(p => p.Trim()).Where(p => p.Length > 0).ToArray();
            if (parts.Length != 2 || !(parts[1].EndsWith("\\") || parts[1].EndsWith("/"))) return false;
            if (parts[0].IndexOf("EXTRA", StringComparison.OrdinalIgnoreCase) >= 0) return true;   // nur im Ziel – nicht durchsucht
            var m = CountRx.Match(parts[0]);
            if (!m.Success) return false;
            Interlocked.Increment(ref dirs);
            if (long.TryParse(m.Groups[1].Value, out long n) && n > 0) Interlocked.Add(ref files, n);
            return true;
        }
    }

    // =========================================================================
    //  Prüfung nach dem Kopieren
    // =========================================================================
    public sealed class VerifyResult
    {
        public int Ok, Missing, SizeDiff, TimeDiff, ContentDiff, Errors;
        public long Bytes;
        public readonly List<string> Messages = new List<string>();
        public readonly List<(string Rel, string Text)> Failed = new List<(string Rel, string Text)>();
        public int Problems => Missing + SizeDiff + TimeDiff + ContentDiff + Errors;
    }

    public static class Verifier
    {
        /// <summary>Kopierte Dateien prüfen: vorhanden, gleiche Größe, gleicher Zeitstempel – optional Inhalt Byte für Byte.</summary>
        public static VerifyResult Run(IList<CopiedFile> files, string srcRoot, string dstRoot, bool content, double tol, bool dst,
                                       Func<bool> stop, IProgress<(int done, long bytes)> progress)
        {
            var r = new VerifyResult();
            void Problem(string text, string rel = null, string why = null)
            {
                if (r.Messages.Count < 500) r.Messages.Add(text);
                if (rel != null && r.Failed.Count < 5000) r.Failed.Add((rel, why));
            }
            var buf1 = new byte[1 << 20];
            var buf2 = new byte[1 << 20];
            int i = 0;
            var lastReport = Stopwatch.StartNew();
            foreach (var f in files)
            {
                if (stop()) break;
                i++;
                if (lastReport.ElapsedMilliseconds > 200) { progress?.Report((i, r.Bytes)); lastReport.Restart(); }
                string sp = Robo.JoinRel(srcRoot, f.Rel), dp = Robo.JoinRel(dstRoot, f.Rel);
                try
                {
                    var si = new FileInfo(sp);
                    var di = new FileInfo(dp);
                    if (!di.Exists) { r.Missing++; Problem("FEHLT          " + f.Rel, f.Rel, "Fehlt im Ziel"); continue; }
                    if (!si.Exists) { r.Ok++; continue; }  // Quelle inzwischen gelöscht – nichts zu vergleichen
                    if (si.Length != di.Length) { r.SizeDiff++; Problem($"GRÖSSE         {f.Rel}   –   Quelle {si.Length:N0} / Ziel {di.Length:N0} Bytes", f.Rel, $"Größe weicht ab ({si.Length:N0} / {di.Length:N0} Bytes)"); continue; }
                    double diff = Math.Abs((si.LastWriteTimeUtc - di.LastWriteTimeUtc).TotalSeconds);
                    if (diff > tol && !(dst && Math.Abs(diff - 3600) <= tol))
                    { r.TimeDiff++; Problem($"ZEITSTEMPEL    {f.Rel}   –   Quelle {si.LastWriteTime:dd.MM.yyyy HH:mm:ss} / Ziel {di.LastWriteTime:dd.MM.yyyy HH:mm:ss}", f.Rel, "Zeitstempel weicht ab"); continue; }
                    if (content && !SameContent(sp, dp, buf1, buf2, stop, ref r.Bytes))
                    {
                        if (stop()) break;
                        r.ContentDiff++; Problem("INHALT         " + f.Rel + "   –   Inhalt weicht ab!", f.Rel, "Inhalt weicht ab"); continue;
                    }
                    if (!content) r.Bytes += si.Length;
                    r.Ok++;
                }
                catch (Exception ex) { r.Errors++; Problem("LESEFEHLER     " + f.Rel + "   –   " + ex.Message, f.Rel, "Lesefehler: " + ex.Message); }
            }
            progress?.Report((i, r.Bytes));
            return r;
        }

        private static bool SameContent(string a, string b, byte[] b1, byte[] b2, Func<bool> stop, ref long bytes)
        {
            using var fa = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan);
            using var fb = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan);
            while (true)
            {
                if (stop()) return false;
                int na = ReadFull(fa, b1), nb = ReadFull(fb, b2);
                if (na != nb) return false;
                if (na == 0) return true;
                for (int i = 0; i < na; i++) if (b1[i] != b2[i]) return false;
                bytes += na;
            }
        }

        private static int ReadFull(Stream s, byte[] buf)
        {
            int total = 0;
            while (total < buf.Length)
            {
                int n = s.Read(buf, total, buf.Length - total);
                if (n == 0) break;
                total += n;
            }
            return total;
        }
    }

    // =========================================================================
    //  Prozess anhalten / fortsetzen
    // =========================================================================
    public static class ProcessControl
    {
        [DllImport("ntdll.dll")] private static extern int NtSuspendProcess(IntPtr processHandle);
        [DllImport("ntdll.dll")] private static extern int NtResumeProcess(IntPtr processHandle);

        public static bool IsWindows => Environment.OSVersion.Platform == PlatformID.Win32NT;

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
            public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS counters);

        /// <summary>
        /// Bytes, die der Prozess bisher geschrieben hat (Dateien, Netzwerkfreigaben, Ausgabe) – auch mitten in einer Datei
        /// und mit /MT. -1, wenn nicht ermittelbar (nicht Windows, Prozess beendet).
        /// </summary>
        public static long WrittenBytes(Process p)
        {
            if (!IsWindows || p == null) return -1;
            try { return GetProcessIoCounters(p.Handle, out var c) ? (long)Math.Min(c.WriteTransferCount, long.MaxValue) : -1; }
            catch (Exception dx) { Diag.Ignored(dx); return -1; }
        }

        public static void Suspend(Process p)
        {
            if (IsWindows) { int s = NtSuspendProcess(p.Handle); if (s != 0) throw new InvalidOperationException("Status 0x" + s.ToString("X8")); }
            else Process.Start("kill", "-STOP " + p.Id)?.WaitForExit();   // nur für die Linux-Testumgebung
        }

        public static void Resume(Process p)
        {
            if (IsWindows) { int s = NtResumeProcess(p.Handle); if (s != 0) throw new InvalidOperationException("Status 0x" + s.ToString("X8")); }
            else Process.Start("kill", "-CONT " + p.Id)?.WaitForExit();
        }
    }

    // =========================================================================
    //  Vorhandenen robocopy-Befehl einlesen
    // =========================================================================
    public static class CommandParser
    {
        /// <summary>Befehlszeile in Windows-Argumente zerlegen (CommandLineToArgvW-Regeln).</summary>
        public static List<string> SplitArgs(string cmd)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            bool inQ = false, any = false;
            cmd = (cmd ?? "").Replace("\r", " ").Replace("\n", " ").Replace("^ ", " ");
            for (int i = 0; i < cmd.Length; i++)
            {
                char c = cmd[i];
                if (c == '\\')
                {
                    int n = 0;
                    while (i < cmd.Length && cmd[i] == '\\') { n++; i++; }
                    if (i < cmd.Length && cmd[i] == '"')
                    {
                        sb.Append('\\', n / 2);
                        if (n % 2 == 1) { sb.Append('"'); any = true; continue; }
                        i--; any = true; continue;
                    }
                    sb.Append('\\', n); i--; any = true; continue;
                }
                if (c == '"')
                {
                    if (inQ && i + 1 < cmd.Length && cmd[i + 1] == '"') { sb.Append('"'); i++; continue; }
                    inQ = !inQ; any = true; continue;
                }
                if (!inQ && (c == ' ' || c == '\t'))
                {
                    if (any) { list.Add(sb.ToString()); sb.Clear(); any = false; }
                    continue;
                }
                sb.Append(c); any = true;
            }
            if (any) list.Add(sb.ToString());
            return list;
        }

        /// <summary>Liest einen robocopy-Befehl ein. Unbekannte Schalter landen in „Weitere Parameter“.</summary>
        /// <summary>„10M“, „512K“, „1G“ oder Bytes pro Sekunde in ganze MB/s umrechnen (mindestens 1).</summary>
        internal static bool TryRateMB(string val, out int mb)
        {
            mb = 0;
            var m = Regex.Match((val ?? "").Trim(), @"^(\d{1,12})([KMG]?)$", RegexOptions.IgnoreCase);
            if (!m.Success || !double.TryParse(m.Groups[1].Value, out double n) || n <= 0) return false;
            string u = m.Groups[2].Value.ToUpperInvariant();
            double v = u == "G" ? n * 1024 : u == "M" ? n : u == "K" ? n / 1024 : n / 1048576;
            mb = (int)Math.Max(1, Math.Min(100000, Math.Round(v)));
            return true;
        }

        public static Settings Parse(string cmd, Settings baseSettings, List<string> notes)
        {
            var a = SplitArgs(cmd);
            if (a.Count > 0 && Regex.IsMatch(a[0], @"(^|[\\/])robocopy(\.exe)?$", RegexOptions.IgnoreCase)) a.RemoveAt(0);
            if (a.Count < 2) throw new FormatException("Es wurden keine Quell- und Zielangabe gefunden.");

            var s = new Settings();
            // Programmeigene Einstellungen beibehalten, die robocopy nicht kennt
            s.FixDirTimes = baseSettings.FixDirTimes; s.Verify = baseSettings.Verify;
            s.PreScan = baseSettings.PreScan; s.AfterRun = baseSettings.AfterRun; s.Priority = baseSettings.Priority;
            s.Retries = baseSettings.Retries; s.Wait = baseSettings.Wait;
            s.Threads = 0; s.DirTimes = false; s.SkipJunctions = false; s.NoProgress = false; s.Subdirs = "None";

            int i = 0;
            var files = new List<string>();
            var positional = new List<string>();
            while (i < a.Count && !a[i].StartsWith("/")) positional.Add(a[i++]);
            if (positional.Count < 2) throw new FormatException("Quelle und Ziel müssen am Anfang stehen.");
            s.Source = positional[0];
            s.Destination = positional[1];
            files.AddRange(positional.Skip(2));
            s.FileFilter = files.Count > 0 ? string.Join("; ", files) : "*.*";

            var extra = new List<string>();
            bool nfl = false, ndl = false, retriesSet = false, waitSet = false;
            List<string> ReadList()
            {
                var l = new List<string>();
                while (i + 1 < a.Count && !a[i + 1].StartsWith("/")) l.Add(a[++i]);
                return l;
            }

            for (; i < a.Count; i++)
            {
                string arg = a[i], up = arg.ToUpperInvariant();
                string val = up.Contains(":") ? arg.Substring(arg.IndexOf(':') + 1) : "";
                if (up == "/MIR") s.Mode = "Mirror";
                else if (up == "/MOVE") s.Mode = "Move";
                else if (up == "/E") s.Subdirs = "E";
                else if (up == "/S") s.Subdirs = "S";
                else if (up.StartsWith("/COPY:") && (val.ToUpperInvariant() == "DAT" || val.ToUpperInvariant() == "DATS" || val.ToUpperInvariant() == "DATSOU")) s.CopyFlags = val.ToUpperInvariant();
                else if (up == "/COPYALL") s.CopyFlags = "DATSOU";
                else if (up == "/SEC") s.CopyFlags = "DATS";
                else if (up.StartsWith("/DCOPY:"))
                {
                    s.DirTimes = val.ToUpperInvariant().Contains("T");
                    if (!s.DirTimes) extra.Add(arg);
                }
                else if (up == "/Z") s.Restartable = true;
                else if (up == "/B") s.BackupMode = true;
                else if (up == "/ZB") { s.BackupMode = true; s.Restartable = true; }
                else if (up == "/MT") s.Threads = 8;
                else if (up.StartsWith("/MT:") && int.TryParse(val, out int mt)) s.Threads = Math.Max(1, Math.Min(128, mt));
                else if (up.StartsWith("/R:") && int.TryParse(val, out int r)) { s.Retries = Math.Min(9999, r); retriesSet = true; }
                else if (up.StartsWith("/W:") && int.TryParse(val, out int w)) { s.Wait = Math.Min(3600, w); waitSet = true; }
                else if (up == "/FFT") s.FFT = true;
                else if (up == "/DST") s.DST = true;
                else if (up == "/XO") s.SkipOlder = true;
                else if (up == "/XJ") s.SkipJunctions = true;
                else if (up == "/XF") s.ExcludeFiles = string.Join("; ", ReadList());
                else if (up == "/XD") s.ExcludeDirs = string.Join("; ", ReadList());
                else if (up == "/NP") s.NoProgress = true;
                else if (up == "/NFL") nfl = true;
                else if (up == "/NDL") ndl = true;
                else if (up == "/L") notes.Add("/L (nur auflisten) wurde nicht übernommen – dafür gibt es den Testlauf (F6).");
                else if (up == "/TEE") { }
                else if (up.StartsWith("/LOG:") || up.StartsWith("/UNILOG:")) { s.LogFile = val; s.LogAppend = false; }
                else if (up.StartsWith("/LOG+:") || up.StartsWith("/UNILOG+:")) { s.LogFile = val; s.LogAppend = true; }
                else if (up == "/COMPRESS") s.Compress = true;
                else if (up == "/J") s.Unbuffered = true;
                else if (up.StartsWith("/IORATE:") && TryRateMB(val, out int rate)) s.RateMB = rate;
                else if (up.StartsWith("/IPG:") && int.TryParse(val, out int ipg)) s.Ipg = Math.Min(60000, ipg);
                else if (up.StartsWith("/RH:") && Regex.IsMatch(val, @"^\d{4}-\d{4}$")) s.RunHours = val;
                else if (up.StartsWith("/MAXAGE:") && int.TryParse(val, out int maxa) && maxa < 1900) s.MaxAgeDays = maxa;
                else if (up.StartsWith("/MINAGE:") && int.TryParse(val, out int mina) && mina < 1900) s.MinAgeDays = mina;
                else if (up.StartsWith("/MAX:") && long.TryParse(val, out long mx) && mx % (1024 * 1024) == 0) s.MaxSizeMB = (int)Math.Min(int.MaxValue, mx / (1024 * 1024));
                else if (up.StartsWith("/MIN:") && long.TryParse(val, out long mn) && mn % (1024 * 1024) == 0) s.MinSizeMB = (int)Math.Min(int.MaxValue, mn / (1024 * 1024));
                else extra.Add(arg);
            }
            if (s.Mode == "Mirror") s.Subdirs = "E";
            s.SummaryOnly = nfl && ndl;
            if (nfl ^ ndl) extra.Add(nfl ? "/NFL" : "/NDL");
            if (!retriesSet) notes.Add($"/R nicht angegeben – es gilt der Wert {s.Retries} (robocopy würde 1 Million Mal wiederholen).");
            if (!waitSet) notes.Add($"/W nicht angegeben – es gilt der Wert {s.Wait} Sek.");
            if (!s.DirTimes) notes.Add("Ordner-Zeitstempel (/DCOPY:DAT) waren im Befehl nicht aktiv – Ordner würden das aktuelle Datum erhalten.");
            s.ExtraArgs = Robo.FormatArgs(extra);
            if (extra.Count > 0) notes.Add("Unter „Weitere Parameter“ übernommen: " + s.ExtraArgs);
            return s;
        }
    }

    // =========================================================================
    //  Export als PowerShell-Skript (inkl. Korrektur der Ordner-Zeitstempel)
    // =========================================================================
    public static class ScriptExport
    {
        // PowerShell behandelt auch die typografischen Anführungszeichen ‘ ’ ‚ ‛ wie ' – alle verdoppeln
        private static string Q(string s) => "'" + System.Text.RegularExpressions.Regex.Replace(s ?? "", "['\u2018\u2019\u201A\u201B]", "$0$0") + "'";

        public static string PowerShell(Settings s, string appName, string version)
        {
            var args = Robo.BuildArgs(s, false);
            string src = Robo.NormalizePath(s.Source), dst = Robo.NormalizePath(s.Destination);
            bool fix = s.DirTimes && s.FixDirTimes && s.Mode != "Move";
            var xd = Robo.SplitList(s.ExcludeDirs);
            var sb = new StringBuilder();
            sb.AppendLine($"# {appName} {version} – exportiert am {DateTime.Now:dd.MM.yyyy HH:mm}");
            sb.AppendLine("# Kopiert mit robocopy und setzt danach die Zeitstempel aller Ordner aus der Quelle.");
            sb.AppendLine("# Start: Rechtsklick → „Mit PowerShell ausführen“ oder über die gleichnamige .cmd-Datei.");
            if (s.Versioning)
                sb.AppendLine("# Hinweis: Das Aufheben von Versionen gibt es nur in HPC Copy&Sync selbst – dieses Skript löscht bzw. überschreibt direkt.");
            sb.AppendLine();
            sb.AppendLine("$ErrorActionPreference = 'Continue'");
            sb.AppendLine("$Quelle  = " + Q(src));
            sb.AppendLine("$Ziel    = " + Q(dst));
            sb.AppendLine("$Ordnerzeiten = $" + (fix ? "true" : "false"));
            sb.AppendLine("$Unterordner  = $" + (s.Recurse ? "true" : "false"));
            sb.AppendLine("$OrdnerAusschluss = @(" + string.Join(", ", xd.Select(Q)) + ")");
            sb.AppendLine("$RoboArgs = @(");
            sb.AppendLine("    " + string.Join(",\r\n    ", args.Select(Q)));
            sb.AppendLine(")");
            sb.AppendLine();
            sb.AppendLine(@"function Test-Ausgeschlossen($Ordner) {
    foreach ($m in $OrdnerAusschluss) { if ($Ordner.Name -like $m -or $Ordner.FullName -like $m) { return $true } }
    return $false
}

# 1) Ordner-Zeitstempel der Quelle merken (Verknüpfungspunkte werden übersprungen)
$Zeiten = New-Object System.Collections.Generic.List[object]
if ($Ordnerzeiten) {
    $root = Get-Item -LiteralPath $Quelle -Force
    $basis = $root.FullName.TrimEnd('\').Length
    $Zeiten.Add([pscustomobject]@{ Rel = ''; Tiefe = 0; C = $root.CreationTimeUtc; W = $root.LastWriteTimeUtc; A = $root.LastAccessTimeUtc })
    if ($Unterordner) {
        $stapel = New-Object System.Collections.Stack
        $stapel.Push($root)
        while ($stapel.Count -gt 0) {
            $d = $stapel.Pop()
            try { $subs = $d.GetDirectories() } catch { continue }
            foreach ($sd in $subs) {
                if ($sd.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
                if (Test-Ausgeschlossen $sd) { continue }
                $rel = $sd.FullName.Substring($basis).TrimStart('\')
                $Zeiten.Add([pscustomobject]@{ Rel = $rel; Tiefe = ($rel -split '\\').Count; C = $sd.CreationTimeUtc; W = $sd.LastWriteTimeUtc; A = $sd.LastAccessTimeUtc })
                $stapel.Push($sd)
            }
        }
    }
    Write-Host (""Ordner-Zeitstempel der Quelle erfasst: {0} Ordner"" -f $Zeiten.Count)
}

# 2) robocopy
& (Join-Path $env:SystemRoot 'System32\robocopy.exe') @RoboArgs
$code = $LASTEXITCODE

# 3) Ordner-Zeitstempel im Ziel setzen – tiefste Ordner zuerst
if ($Ordnerzeiten -and $code -lt 16) {
    $zielIstStamm = $Ziel -match '^[A-Za-z]:\\?$' -or $Ziel -match '^\\\\[^\\]+\\[^\\]+\\?$'
    $ok = 0; $fehler = 0
    foreach ($t in ($Zeiten | Sort-Object Tiefe -Descending)) {
        if ($t.Rel -eq '' -and $zielIstStamm) { continue }
        $p = if ($t.Rel) { Join-Path $Ziel $t.Rel } else { $Ziel }
        if (-not (Test-Path -LiteralPath $p -PathType Container)) { continue }
        try {
            $i = Get-Item -LiteralPath $p -Force
            $i.CreationTimeUtc = $t.C; $i.LastWriteTimeUtc = $t.W; $i.LastAccessTimeUtc = $t.A
            $ok++
        } catch { $fehler++; Write-Warning (""Ordner-Zeitstempel nicht gesetzt: $p – "" + $_.Exception.Message) }
    }
    Write-Host (""Ordner-Zeitstempel übernommen: {0} gesetzt, {1} Fehler"" -f $ok, $fehler)
}

Write-Host (""robocopy beendet mit Exitcode {0} (0–7 = erfolgreich, ab 8 = Fehler)"" -f $code)
exit $code");
            return sb.ToString();
        }

        public static string CmdLauncher(string ps1FileName) =>
            "@echo off\r\n" +
            "rem Startet das PowerShell-Skript daneben (ohne die Ausführungsrichtlinie dauerhaft zu ändern).\r\n" +
            $"powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"%~dp0{ps1FileName}\"\r\n" +
            "set code=%errorlevel%\r\n" +
            "if not \"%1\"==\"/q\" pause\r\n" +
            "exit /b %code%\r\n";
    }

    // =========================================================================
    //  Farben im Ausgabefenster: jede Zeile wird nach Inhalt eingestuft
    // =========================================================================
    public enum LineKind { Normal, Dim, Header, Info, Dir, File, Ok, Warn, Error, Delete }

    /// <summary>
    /// Stuft Zeilen der Ausgabe ein (deutsche und englische robocopy-Texte sowie eigene Meldungen).
    /// Zustandsbehaftet: Die Zeile nach einer robocopy-Fehlerzeile ist deren Beschreibung und wird ebenfalls rot.
    /// </summary>
    public sealed class OutputClassifier
    {
        private bool afterError, afterOwn;

        private static readonly Regex RoboError = new Regex(@"^\d{4}/\d{2}/\d{2} \d{2}:\d{2}:\d{2} (FEHLER|ERROR) \d+ \(0x", RegexOptions.IgnoreCase);
        private static readonly Regex DirLine = new Regex(@"^\s*\d+\s{2,}\S.*[\\/]$");
        private static readonly Regex ExitCode = new Regex(@"Exitcode (-?\d+)");
        private static readonly Regex AuftragRx = new Regex(@"^>>> Auftrag \d+ von \d+:");
        private static readonly Regex WinExit = new Regex(@"Exitcode für Windows: (\d+)");
        private static readonly Regex Stamp = new Regex(@"^\d{2}\.\d{2}\.\d{4} \d{2}:\d{2}:\d{2}\s");
        private static readonly Regex ErrCount = new Regex(@"(^|\D)[1-9][\d.]* Fehler");
        private static readonly Regex ZeroProblems = new Regex(@"(^|\D)0 (Abweichungen|Fehler\b)|\D0 abweichend, 0 fehlen im Ziel, 0 Lesefehler");

        private static bool Starts(string t, params string[] p) { foreach (var x in p) if (t.StartsWith(x, StringComparison.OrdinalIgnoreCase)) return true; return false; }
        private static bool Has(string t, params string[] p) { foreach (var x in p) if (t.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }

        public LineKind Classify(string line)
        {
            var k = ClassifyCore(line);
            string t = (line ?? "").Trim();
            // Folgezeile einer eigenen Meldung: genau vier Leerzeichen eingerückt („    z. B. …“) und sonst nicht einzuordnen
            bool indented = afterOwn && t.Length > 0 && line.StartsWith("    ") && !char.IsWhiteSpace(line[4]);
            afterOwn = t.StartsWith(">>>") || indented;
            return indented && k == LineKind.Normal ? LineKind.Info : k;
        }

        private LineKind ClassifyCore(string line)
        {
            string t = (line ?? "").Trim();
            if (t.Length == 0) return LineKind.Normal;
            bool wasAfterError = afterError;
            afterError = false;

            // --- robocopy: Fehler, Wiederholungen ---
            if (RoboError.IsMatch(t)) { afterError = true; return LineKind.Error; }
            if (Starts(t, "FEHLER:", "ERROR:", "Fehler bei ", "LESEFEHLER", "FEHLT ", "INHALT ", "GRÖSSE ", "FEHLER ")) return LineKind.Error;
            if (Starts(t, "ZEITSTEMPEL ", "ABWEICHT ")) return LineKind.Warn;
            if (Has(t, "Wartezeit", "Waiting ", "Wiederholung", "Retrying")) return LineKind.Warn;
            if (wasAfterError && !t.StartsWith(">>>")) return LineKind.Error;

            // --- eigene Meldungen ---
            if (t.StartsWith(">>>"))
            {
                if (AuftragRx.IsMatch(t)) return LineKind.Header;
                var we = WinExit.Match(t);
                if (we.Success) return int.Parse(we.Groups[1].Value) < 8 ? LineKind.Ok : LineKind.Error;
                if (Has(t, "Aufgabe geplant", "erneut aus der Quelle gesetzt")) return LineKind.Ok;
                if (Has(t, "-Status der Ordner", "-Status:"))          // Cloud-Status (neu in 1.7.1)
                    return Has(t, "nicht änderbar", "nicht wieder setzen") ? LineKind.Warn : Has(t, "gekennzeichnet", "sind synchronisiert") && !Has(t, "unverändert gelassen") ? LineKind.Ok : LineKind.Info;
                if (t.StartsWith(">>> Ergebnis:")) return ErrCount.IsMatch(t) ? LineKind.Error : LineKind.Ok;
                if (Has(t, "übernommen:") && !ZeroProblems.IsMatch(t) && !Has(t, "abgebrochen", "Befehl übernommen")) return ErrCount.IsMatch(t) || Has(t, "nicht im Ziel") ? LineKind.Warn : LineKind.Ok;
                if (Has(t, "Netzlaufwerk")) return Has(t, "nicht eingebunden", "Keine gespeicherten") ? LineKind.Warn : Has(t, " eingebunden (") ? LineKind.Ok : LineKind.Info;
                if (Has(t, "Fehler in der Befehlszeile")) return LineKind.Error;
                var ec = ExitCode.Match(t);
                if (ec.Success && t.IndexOf("beendet", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    int c = int.Parse(ec.Groups[1].Value);
                    return c >= 8 || c < 0 ? LineKind.Error : LineKind.Ok;
                }
                if (Has(t, "Fehler:", "Fehler beim", "nicht möglich", "konnte nicht", "nicht gestartet")) return LineKind.Error;
                if (Has(t, "stimmen überein", "Befehl übernommen", "Fortgesetzt")) return LineKind.Ok;
                if (Has(t, "Prüfung (", "übernommen:", "Geprüft:")) return ZeroProblems.IsMatch(t) && !Has(t, "abgebrochen") ? LineKind.Ok : LineKind.Warn;
                if (Has(t, "Angehalten", "abgebrochen", "übersprungen", "Hinweis", "heruntergefahren")) return LineKind.Warn;
                return LineKind.Info;
            }
            if (t.StartsWith("•")) return LineKind.Warn;
            if (Starts(t, "OK  ")) return LineKind.Ok;
            if (Starts(t, "AUSGELASSEN ")) return LineKind.Dim;

            // --- Kopfzeilen, Trennlinien ---
            if (t.StartsWith("===") || t.StartsWith("---") || t.StartsWith("…") || t.StartsWith("[…")) return LineKind.Dim;
            if (Stamp.IsMatch(t)) return LineKind.Header;
            if (Starts(t, "robocopy ", "Quelle:", "Ziel:", "Geprüft werden")) return LineKind.Dim;
            if (Starts(t, "Analyse", "Ordner-Zeitstempel der Quelle", "Tipp:", "HPC CopySync", "Protokoll gespeichert")) return LineKind.Info;

            // --- Zusammenfassung: Zeile rot, wenn die Spalte FEHLER > 0 ist ---
            if (RoboSummary.TryParseRow(t, out var v)) return v[4] > 0 ? LineKind.Error : LineKind.Normal;
            if (Starts(t, "Insgesamt", "Total ", "Zeiten", "Times", "Geschwindigkeit", "Speed", "Beendet", "Ended", "Gestartet", "Started",
                       "ROBOCOPY", "Quelle :", "Ziel :", "Source :", "Dest :", "Dateien :", "Files :", "Optionen :", "Options :", "Ausgeschl.", "Exc ",
                       "Protokolldatei", "Log File"))
                return LineKind.Dim;

            // --- Datei- und Ordnerzeilen ---
            if (t.StartsWith("*EXTRA", StringComparison.OrdinalIgnoreCase)) return LineKind.Delete;
            if (DirLine.IsMatch(line ?? "") || Starts(t, "Neues Verz", "New Dir")) return LineKind.Dir;
            if (Starts(t, "Neue Datei", "New File", "Neuer", "Newer", "Geändert", "Changed", "Älter", "Older", "Optimiert", "Tweaked", "Modified")) return LineKind.File;
            if (Starts(t, "Gleich", "same", "Identisch")) return LineKind.Dim;
            if (Starts(t, "Konflikt", "Mismatch", "Abgleich")) return LineKind.Warn;
            return LineKind.Normal;
        }
    }

    // =========================================================================
    //  Befehlszeile der exe:  HPC-CopySync.exe [Profil.json …] [/start] [/testlauf] [/beenden] …
    // =========================================================================
    public sealed class CliOptions
    {
        public readonly List<string> Profiles = new List<string>();
        public readonly List<string> Errors = new List<string>();
        public bool Start, DryRun, Exit, Minimized, StopOnError, Help, Restart, Retarget, Watch, SetAlwaysAdmin;
        public string LogFile, Source, Dest, TaskName, Seal;
        public bool Any => Profiles.Count > 0 || Start || DryRun || Exit || Minimized || Help || Restart || Watch || LogFile != null || Source != null || Dest != null;

        public const string Usage =
@"HPC-CopySync.exe  [Profil.json …]  [Schalter]

Profil.json  –  ein oder mehrere gespeicherte Profile; mehrere laufen nacheinander (Warteschlange)
/quelle:Ordner  /ziel:Ordner  –  Quelle bzw. Ziel vorgeben (so startet auch das Explorer-Kontextmenü)
/start  –  sofort starten, ohne Rückfragen
/testlauf  –  nur Testlauf (robocopy /L), nichts wird verändert
/beenden  –  nach dem Lauf schließen; der Exitcode geht an Windows
/minimiert  –  Fenster minimiert starten
/stopp-bei-fehler  –  Warteschlange beim ersten Auftrag mit Fehlern anhalten
/ueberwachen  –  geöffnet bleiben und bei jeder Änderung in der Quelle automatisch starten (beim Abgleichen: Quelle oder Ziel)
/protokoll:Datei  –  Ausgabe in diese Datei schreiben (sonst bei /start unter %APPDATA%\HPC CopySync\Protokolle)
/aufgabe:Name  –  Optionen einer geplanten Aufgabe anwenden (Warten, Wiederholen, Befehle, Meldungen) – setzt die Aufgabenplanung selbst
/?  –  diese Hilfe

Bericht:  ist im Profil ein automatischer Bericht eingestellt (Optionen › Protokoll), entsteht er auch bei /start

Exitcode:  0–7 = erfolgreich (wie robocopy),  8 = Fehler oder Prüfung mit Abweichungen,  16 = nicht gestartet (Profil fehlt, Quelle nicht erreichbar)

Beispiel:  HPC-CopySync.exe ""D:\Profile\Fotos.json"" /start /beenden /minimiert";

        public static CliOptions Parse(IEnumerable<string> args)
        {
            var o = new CliOptions();
            var list = (args ?? Enumerable.Empty<string>()).Select(x => (x ?? "").Trim()).ToList();
            for (int i = 0; i < list.Count; i++)
            {
                string a = list[i];
                if (a.Length == 0) continue;
                bool isSwitch = (a[0] == '/' || a[0] == '-') && !File.Exists(a) && !Directory.Exists(a) && !a.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
                if (!isSwitch)
                {
                    // Ordner statt Profil: erst Quelle, dann Ziel
                    if (!a.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && Directory.Exists(a.Trim('"')))
                    {
                        if (o.Source == null) o.Source = a.Trim('"'); else if (o.Dest == null) o.Dest = a.Trim('"');
                        else o.Errors.Add("Zu viele Ordner: " + a);
                    }
                    else o.Profiles.Add(AppPaths.Fix(a));
                    continue;
                }
                string body = a.Substring(1).TrimStart('-');
                int colon = body.IndexOf(':');
                string key = (colon >= 0 ? body.Substring(0, colon) : body).ToLowerInvariant();
                string val = colon >= 0 ? body.Substring(colon + 1).Trim('"') : null;
                switch (key)
                {
                    case "start": case "run": o.Start = true; break;
                    case "testlauf": case "test": case "dryrun": case "l": o.DryRun = true; o.Start = true; break;
                    case "beenden": case "exit": case "close": case "quit": o.Exit = true; break;
                    case "minimiert": case "min": case "minimized": o.Minimized = true; break;
                    case "stopp-bei-fehler": case "stoppbeifehler": case "stoponerror": o.StopOnError = true; break;
                    case "ueberwachen": case "überwachen": case "watch": o.Watch = true; break;
                    case "protokoll": case "log":
                        if (string.IsNullOrWhiteSpace(val)) o.Errors.Add("/protokoll braucht einen Dateinamen, z. B. /protokoll:C:\\Logs\\fotos.log");
                        else o.LogFile = val;
                        break;
                    case "profil": case "profile":
                        if (string.IsNullOrWhiteSpace(val)) o.Errors.Add("/profil braucht einen Dateinamen.");
                        else o.Profiles.Add(AppPaths.Fix(val));
                        break;
                    case "quelle": case "source": case "src":
                    case "ziel": case "dest": case "destination": case "dst":
                    {
                        // „/quelle:D:\Fotos“ oder „/quelle "D:\Fotos"“
                        if (string.IsNullOrWhiteSpace(val) && i + 1 < list.Count && !(list[i + 1].StartsWith("/") && !Directory.Exists(list[i + 1])))
                            val = list[++i].Trim('"');
                        if (string.IsNullOrWhiteSpace(val)) { o.Errors.Add($"/{key} braucht einen Ordner, z. B. /{key}:D:\\Fotos"); break; }
                        if (val.Length == 2 && val[1] == ':') val += "\\";        // „D:"“ aus dem Explorer (Laufwerk)
                        if (key == "quelle" || key == "source" || key == "src") o.Source = val; else o.Dest = val;
                        break;
                    }
                    case "aufgabe": case "task":                                   // von der Aufgabenplanung: Optionen der Aufgabe laden
                        if (string.IsNullOrWhiteSpace(val)) o.Errors.Add("/aufgabe braucht den Namen der geplanten Aufgabe.");
                        else o.TaskName = val;
                        break;
                    case "siegel": case "seal": o.Seal = val; break;               // von der Aufgabenplanung: Prüfsumme von Profil und Optionen (höchste Rechte)
                    case "neustart": case "restart": o.Restart = true; break;      // intern: Neustart als Administrator
                    case "immer-admin": case "always-admin": o.SetAlwaysAdmin = true; break;   // vom Setup: „Immer als Administrator starten“ einschalten
                    case "aufgaben-umstellen": o.Retarget = true; break;          // intern: vom Installer aufgerufen
                    case "?": case "h": case "hilfe": case "help": o.Help = true; break;
                    default: o.Errors.Add("Unbekannter Schalter: " + a); break;
                }
            }
            return o;
        }

        /// <summary>Exitcode für Windows/Aufgabenplanung aus dem Ergebnis eines Laufs.</summary>
        public static int ExitCodeFor(int roboCode, bool stopped, int verifyProblems)
        {
            if (roboCode < 0) return 16;
            int c = roboCode;
            if ((stopped || verifyProblems > 0) && c < 8) c = 8;
            return c;
        }
    }

    // =========================================================================
    //  Formatierung
    // =========================================================================
    public static class Fmt
    {
        public static string Bytes(long b)
        {
            if (b < 1024) return b.ToString("N0") + " B";
            double v = b;
            string[] u = { "KB", "MB", "GB", "TB", "PB" };
            int i = -1;
            do { v /= 1024; i++; } while (v >= 1024 && i < u.Length - 1);
            return v.ToString(v >= 100 ? "N0" : "N1") + " " + u[i];
        }

        public static string Duration(TimeSpan t) =>
            t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00} h" : $"{t.Minutes}:{t.Seconds:00} min";
    }
}
