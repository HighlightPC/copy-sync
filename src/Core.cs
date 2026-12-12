using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace RobocopyUI
{
    /// <summary>Alle Einstellungen. Feldnamen = JSON-Schlüssel (kompatibel zur PowerShell-Version).</summary>
    [DataContract]
    public sealed class Settings
    {
        [DataMember] public string Source;
        [DataMember] public string Destination;
        [DataMember] public string Mode;          // Copy | Move | Mirror
        [DataMember] public string CopyFlags;     // DAT | DATS | DATSOU
        [DataMember] public bool DirTimes;
        [DataMember] public bool FixDirTimes;
        [DataMember] public bool FFT;
        [DataMember] public bool DST;
        [DataMember] public string Subdirs;       // E | S | None
        [DataMember] public int Threads;
        [DataMember] public int Retries;
        [DataMember] public int Wait;
        [DataMember] public bool Restartable;
        [DataMember] public bool SkipOlder;
        [DataMember] public bool SkipJunctions;
        [DataMember] public string FileFilter;
        [DataMember] public string ExcludeFiles;
        [DataMember] public string ExcludeDirs;
        [DataMember] public string LogFile;
        [DataMember] public bool LogAppend;
        [DataMember] public bool NoProgress;
        [DataMember] public bool SummaryOnly;
        [DataMember] public string ExtraArgs;
        // ab 1.2
        [DataMember] public bool Compress;        // /COMPRESS
        [DataMember] public int Ipg;              // /IPG:ms (0 = aus)
        [DataMember] public string RunHours;      // /RH:hhmm-hhmm ("" = aus)
        [DataMember] public string Priority;      // Priorität des robocopy-Prozesses: Normal | Low | Idle  (ab 1.6)
        [DataMember] public bool Unbuffered;      // /J – große Dateien ungepuffert kopieren  (ab 1.6)
        [DataMember] public int RateMB;           // Limit in MB/s: /IoRate bzw. /IPG (0 = aus)  (ab 1.6)
        [DataMember] public int MaxAgeDays, MinAgeDays, MaxSizeMB, MinSizeMB;
        [DataMember] public string Verify;        // Off | Quick | Content
        [DataMember] public bool PreScan;         // Fortschritt vorab berechnen
        [DataMember] public string AfterRun;      // None | Notify | Shutdown
        // ab 1.4
        [DataMember] public bool Versioning;      // gelöschte/überschriebene Dateien im Ziel aufheben
        [DataMember] public string VersionDir;    // Ordnername im Ziel oder absoluter Pfad
        [DataMember] public int VersionDays;      // Versionen so viele Tage aufheben (0 = immer)
        // ab 1.5
        [DataMember] public string ReportMode;    // "" | Html | Pdf – Bericht nach jedem Lauf
        [DataMember] public string ReportDir;     // Ordner für automatische Berichte ("" = Dokumente\HPC CopySync Berichte)
        [DataMember] public bool BackupMode;      // /B bzw. /ZB – Sicherungsmodus (nur als Administrator)
        // ab 2.0
        [DataMember] public bool DeleteGuard;     // Löschbremse: nicht löschen, wenn auffällig viel wegfiele
        [DataMember] public int DeleteGuardPercent;   // Schwelle in Prozent (Standard 50)
        [DataMember] public bool TwoWayDeletes;   // Modus „Abgleichen“: Löschungen auf die andere Seite übertragen
        [DataMember] public bool ShadowCopy;      // Quelle über eine Schattenkopie lesen (geöffnete Dateien) – nur als Administrator

        public Settings() { SetDefaults(); }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext c) { SetDefaults(); }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext c)
        {
            Source ??= ""; Destination ??= ""; Mode ??= "Copy"; CopyFlags ??= "DAT"; Subdirs ??= "E";
            FileFilter ??= "*.*"; ExcludeFiles ??= ""; ExcludeDirs ??= ""; LogFile ??= ""; ExtraArgs ??= "";
            RunHours ??= ""; Verify ??= "Quick"; AfterRun ??= "Notify"; Priority ??= "Normal";
            if (string.IsNullOrWhiteSpace(VersionDir)) VersionDir = "_Versionen";
            ReportMode ??= ""; ReportDir ??= "";
            if (DeleteGuardPercent < 1 || DeleteGuardPercent > 100) DeleteGuardPercent = 50;
        }

        public void SetDefaults()
        {
            Source = ""; Destination = ""; Mode = "Copy"; CopyFlags = "DAT";
            DirTimes = true; FixDirTimes = true; FFT = false; DST = false;
            Subdirs = "E"; Threads = 8; Retries = 3; Wait = 5;
            Restartable = false; SkipOlder = false; SkipJunctions = true;
            FileFilter = "*.*"; ExcludeFiles = ""; ExcludeDirs = "";
            LogFile = ""; LogAppend = false; NoProgress = true; SummaryOnly = false; ExtraArgs = "";
            Compress = false; Ipg = 0; RunHours = ""; Priority = "Normal"; Unbuffered = false; RateMB = 0; MaxAgeDays = MinAgeDays = MaxSizeMB = MinSizeMB = 0;
            Verify = "Quick"; PreScan = true; AfterRun = "Notify";
            Versioning = false; VersionDir = "_Versionen"; VersionDays = 30;
            ReportMode = ""; ReportDir = ""; BackupMode = false;
            DeleteGuard = true; DeleteGuardPercent = 50; TwoWayDeletes = false; ShadowCopy = false;
        }

        public Settings Clone() => (Settings)MemberwiseClone();

        /// <summary>Versionsordner beider Seiten (Abgleich in beide Richtungen).</summary>
        public List<string> TwoWayVersionRoots()
        {
            var o = Clone();
            o.Source = Destination; o.Destination = Source;
            var list = new List<string> { VersionRoot() };
            string other = o.VersionRoot();
            if (!string.Equals(other, list[0], StringComparison.OrdinalIgnoreCase)) list.Add(other);
            return list;
        }

        /// <summary>Ordner für Versionen: Name im Ziel (Standard „_Versionen“) oder absoluter Pfad.</summary>
        public string VersionRoot()
        {
            string v = Robo.NormalizePath(VersionDir);
            if (v.Length == 0) v = "_Versionen";
            bool rooted = v.StartsWith("\\\\") || (v.Length > 1 && v[1] == ':') || v.StartsWith("/");
            return rooted ? v : Robo.JoinRel(Robo.NormalizePath(Destination), v.TrimStart('\\', '/'));
        }

        /// <summary>Ordner für automatische Berichte.</summary>
        /// <summary>Ein Tempolimit ist gesetzt – robocopy kopiert dann mit einem Thread.</summary>
        public bool Throttled => RateMB > 0 || Ipg > 0;

        public string ReportFolder() => string.IsNullOrWhiteSpace(ReportDir)
            ? AppPaths.Reports
            : Robo.NormalizePath(ReportDir);

        public bool Recurse => Mode == "Mirror" || Mode == "TwoWay" || Subdirs != "None";

        /// <summary>Abgleich in beide Richtungen: erst Quelle → Ziel, dann Ziel → Quelle; jeweils gewinnt die neuere Datei.</summary>
        public bool TwoWay => Mode == "TwoWay";

        /// <summary>Einstellungen für einen der beiden Durchgänge des Abgleichs (back = Ziel → Quelle).</summary>
        public Settings TwoWayPass(bool back)
        {
            var c = Clone();
            c.Mode = "Copy"; c.Subdirs = "E"; c.SkipOlder = true; c.ShadowCopy = false;
            if (back) { c.Source = Destination; c.Destination = Source; }
            // Die Versionsordner beider Seiten gehören nie zum Abgleich – auch nicht, wenn die Versionierung gerade aus ist
            foreach (var v in TwoWayVersionRoots())
                c.ExcludeDirs = string.IsNullOrWhiteSpace(c.ExcludeDirs) ? v : c.ExcludeDirs.TrimEnd(';', ' ') + "; " + v;
            return c;
        }

        public static Settings Load(string path)
        {
            string text = File.ReadAllText(path, Encoding.UTF8).Trim().TrimStart('﻿');
            var ser = new DataContractJsonSerializer(typeof(Settings));
            using var ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
            return (Settings)ser.ReadObject(ms);
        }

        public void Save(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var ser = new DataContractJsonSerializer(typeof(Settings));
            using var fs = File.Create(path);
            using var w = JsonReaderWriterFactory.CreateJsonWriter(fs, new UTF8Encoding(false), true, true, "  ");
            ser.WriteObject(w, this);
            w.Flush();
        }
    }

    /// <summary>Einfache Platzhalter-Prüfung (* und ?), ohne Groß-/Kleinschreibung.</summary>
    public sealed class PatternSet
    {
        private readonly List<Regex> _rx = new List<Regex>();
        public PatternSet(IEnumerable<string> patterns)
        {
            foreach (var p0 in patterns)
            {
                string p = p0 == "*.*" ? "*" : p0;
                string rx = "^" + Regex.Escape(p).Replace(@"\*", ".*").Replace(@"\?", ".") + "$";
                _rx.Add(new Regex(rx, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
            }
        }
        public bool IsEmpty => _rx.Count == 0;
        public bool Match(string s) => _rx.Any(r => r.IsMatch(s));
    }

    public sealed class DirTime
    {
        public string Rel;
        public int Depth;
        public DateTime C, W, A;
    }

    public static class Robo
    {
        public static readonly string Exe = Path.Combine(Environment.SystemDirectory, "robocopy.exe");

        /// <summary>Pfadtrenner des Systems (unter Windows immer '\\').</summary>
        public static readonly char Sep = Path.DirectorySeparatorChar;

        [DllImport("kernel32.dll")] private static extern uint GetOEMCP();

        public static Encoding OemEncoding()
        {
            try { return Encoding.GetEncoding((int)GetOEMCP()); } catch (Exception dx) { Diag.Ignored(dx); }
            try { return Encoding.GetEncoding(850); } catch (Exception dx) { Diag.Ignored(dx); }
            return Encoding.Default;
        }

        public static bool IsAdmin()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch (Exception dx) { Diag.Ignored(dx); return false; }
        }

        public static string NormalizePath(string p)
        {
            if (p == null) return "";
            p = p.Trim().Trim('"').Trim();
            if (Regex.IsMatch(p, @"^[A-Za-z]:\\?$")) return p.Substring(0, 2) + "\\";
            return p.Length > 1 ? p.TrimEnd('\\', Sep) : p;
        }

        public static bool IsRootPath(string p) =>
            Regex.IsMatch(p, @"^[A-Za-z]:\\?$") || Regex.IsMatch(p, @"^\\\\[^\\]+\\[^\\]+\\?$");

        public static string JoinRel(string root, string rel)
        {
            string r = root.TrimEnd('\\', Sep);
            return string.IsNullOrEmpty(rel) ? r + Sep : r + Sep + rel;
        }

        public static List<string> SplitList(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new List<string>();
            return text.Split(';').Select(x => x.Trim().Trim('"').Trim()).Where(x => x.Length > 0).ToList();
        }

        /// <summary>Programm aus System32 mit vollem Pfad (nicht über den Suchpfad – dort könnte eine fremde Datei gleichen Namens liegen).</summary>
        public static string SysExe(string name)
        {
            try { string p = Path.Combine(Environment.SystemDirectory, name); if (File.Exists(p)) return p; } catch (Exception dx) { Diag.Ignored(dx); }
            return name;
        }

        /// <summary>Programm aus dem Windows-Ordner mit vollem Pfad (explorer.exe).</summary>
        public static string WinExe(string name)
        {
            try { string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), name); if (File.Exists(p)) return p; } catch (Exception dx) { Diag.Ignored(dx); }
            return name;
        }

        /// <summary>Anzeigename der Betriebsart.</summary>
        public static string ModeName(string mode) =>
            mode == "Move" ? "Verschieben" : mode == "Mirror" ? "Synchronisieren" : mode == "TwoWay" ? "Abgleichen" : "Kopieren";

        private static bool HasExtraSwitch(Settings s, params string[] names) =>
            SplitExtra(s.ExtraArgs).Any(x => names.Contains(x.Trim().ToUpperInvariant()));

        /// <summary>Löscht der Lauf im Ziel, was in der Quelle fehlt – durch den Modus oder durch /MIR bzw. /PURGE unter „Weitere Parameter“?</summary>
        public static bool PurgesDestination(Settings s) => s.Mode == "Mirror" || HasExtraSwitch(s, "/MIR", "/PURGE");

        /// <summary>Löscht der Lauf in der Quelle – durch den Modus oder durch /MOV bzw. /MOVE unter „Weitere Parameter“?</summary>
        public static bool DeletesSource(Settings s) => s.Mode == "Move" || HasExtraSwitch(s, "/MOV", "/MOVE");

        /// <summary>Erster Eintrag in Dateifilter oder Ausschlüssen, der wie ein Schalter aussieht („/…“) – sonst null.</summary>
        public static string SwitchInLists(Settings s) =>
            SplitList(s.FileFilter).Concat(SplitList(s.ExcludeFiles)).Concat(SplitList(s.ExcludeDirs)).FirstOrDefault(x => x.StartsWith("/"));

        public static List<string> SplitExtra(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new List<string>();
            return Regex.Matches(text, "(?:[^\\s\"]+|\"[^\"]*\")+").Cast<Match>()
                        .Select(m => m.Value.Replace("\"", "")).Where(x => x.Length > 0).ToList();
        }

        /// <summary>Ein Argument nach den Windows-Regeln (CommandLineToArgvW) quoten.</summary>
        public static string Quote(string a)
        {
            if (!string.IsNullOrEmpty(a) && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return a;
            var sb = new StringBuilder("\"");
            int bs = 0;
            foreach (char c in a ?? "")
            {
                if (c == '\\') { bs++; continue; }
                if (c == '"') { sb.Append('\\', bs * 2 + 1).Append('"'); bs = 0; continue; }
                sb.Append('\\', bs).Append(c);
                bs = 0;
            }
            sb.Append('\\', bs * 2).Append('"');
            return sb.ToString();
        }

        public static string FormatArgs(IEnumerable<string> args) => string.Join(" ", args.Select(Quote));

        public static List<string> BuildArgs(Settings s, bool dryRun)
        {
            var a = new List<string> { NormalizePath(s.Source), NormalizePath(s.Destination) };

            var filters = SplitList(s.FileFilter);
            if (!(filters.Count == 0 || (filters.Count == 1 && filters[0] == "*.*"))) a.AddRange(filters);

            if (s.Mode == "Move") a.Add("/MOVE");
            else if (s.Mode == "Mirror") a.Add("/MIR");
            if (s.Mode == "TwoWay") a.Add("/E");
            else if (s.Mode != "Mirror")
            {
                if (s.Subdirs == "E") a.Add("/E");
                else if (s.Subdirs == "S") a.Add("/S");
            }

            a.Add("/COPY:" + s.CopyFlags);
            if (s.DirTimes) a.Add("/DCOPY:DAT");
            if (s.BackupMode) a.Add(s.Restartable ? "/ZB" : "/B");
            else if (s.Restartable) a.Add("/Z");
            if (s.Threads > 0 && !s.Throttled) a.Add("/MT:" + s.Threads);   // /MT und eine Bremse (/IPG) schließen sich aus
            if (s.RateMB > 0) a.Add(IoRateSupported ? "/IoRate:" + s.RateMB + "M" : "/IPG:" + IpgForRate(s.RateMB));
            else if (s.Ipg > 0) a.Add("/IPG:" + s.Ipg);
            if (s.Unbuffered) a.Add("/J");
            if (s.Compress) a.Add("/COMPRESS");
            if (!string.IsNullOrEmpty(s.RunHours)) a.Add("/RH:" + s.RunHours);
            a.Add("/R:" + s.Retries);
            a.Add("/W:" + s.Wait);
            if (s.FFT) a.Add("/FFT");
            if (s.DST) a.Add("/DST");
            if (s.SkipOlder || s.Mode == "TwoWay") a.Add("/XO");
            if (s.SkipJunctions) a.Add("/XJ");

            if (s.MaxAgeDays > 0) a.Add("/MAXAGE:" + s.MaxAgeDays);
            if (s.MinAgeDays > 0) a.Add("/MINAGE:" + s.MinAgeDays);
            if (s.MaxSizeMB > 0) a.Add("/MAX:" + (long)s.MaxSizeMB * 1024 * 1024);
            if (s.MinSizeMB > 0) a.Add("/MIN:" + (long)s.MinSizeMB * 1024 * 1024);

            var xf = SplitList(s.ExcludeFiles);
            if (xf.Count > 0) { a.Add("/XF"); a.AddRange(xf); }
            var xd = SplitList(s.ExcludeDirs);
            if (s.Versioning && s.Destination.Trim().Length > 0) xd.Add(s.VersionRoot());   // Versionsordner nie löschen oder überschreiben
            if (xd.Count > 0) { a.Add("/XD"); a.AddRange(xd); }

            if (s.NoProgress) a.Add("/NP");
            if (s.SummaryOnly) { a.Add("/NFL"); a.Add("/NDL"); }
            if (dryRun) a.Add("/L");

            string log = (s.LogFile ?? "").Trim();
            if (log.Length > 0)
            {
                a.Add((s.LogAppend ? "/UNILOG+:" : "/UNILOG:") + log);
                a.Add("/TEE");
            }
            a.AddRange(SplitExtra(s.ExtraArgs));
            return a;
        }

        /// <summary>Kennt dieses robocopy die Drosselung /IoRate (Windows 11, Server 2022)? Sonst wird das Limit über /IPG angenähert.</summary>
        public static bool IoRateSupported
        {
            get
            {
                if (ioRate.HasValue) return ioRate.Value;
                bool ok = false;
                try
                {
                    string env = AppPaths.TestEnv("HPC_COPYSYNC_IORATE");
                    if (env == "0" || env == "1") ok = env == "1";
                    else
                    {
                        var psi = new System.Diagnostics.ProcessStartInfo(Exe, "/?")
                        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = OemEncoding() };
                        using var p = System.Diagnostics.Process.Start(psi);
                        var read = p.StandardOutput.ReadToEndAsync();
                        if (!p.WaitForExit(5000)) { try { p.Kill(); } catch (Exception dx) { Diag.Ignored(dx); } }
                        else ok = read.Wait(2000) && read.Result.IndexOf("/IORATE", StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                }
                catch (Exception dx) { Diag.Ignored(dx); }
                ioRate = ok;
                return ok;
            }
            set { ioRate = value; }
        }
        private static bool? ioRate;

        /// <summary>Pause zwischen den 64-KB-Blöcken (/IPG in ms), die ungefähr dieses Tempo ergibt – für robocopy ohne /IoRate.</summary>
        public static int IpgForRate(int rateMB) => Math.Max(1, (int)Math.Round(62.5 / Math.Max(1, rateMB)));

        /// <summary>Schnelle Vorab-Analyse: nur auflisten (/L), Ordnerzeilen und Zusammenfassung, exakte Bytes, ohne Protokoll und Zeitfenster.</summary>
        public static List<string> BuildScanArgs(Settings s)
        {
            var a = BuildArgs(s, true);
            a.RemoveAll(x =>
            {
                string u = x.ToUpperInvariant();
                return u.StartsWith("/LOG") || u.StartsWith("/UNILOG") || u == "/TEE" || u.StartsWith("/RH:") || u.StartsWith("/IPG:") || u.StartsWith("/IORATE:") || u == "/J"
                    || u == "/NP" || u == "/NFL" || u == "/NDL" || u == "/NJH" || u == "/NJS" || u == "/BYTES" || u == "/V" || u == "/ETA";
            });
            if (s.Threads <= 0 || s.Throttled) a.Add("/MT:8");
            // Ordnerzeilen bleiben an (kein /NDL): Sie nennen je Ordner die Zahl der Dateien – daraus entsteht der Zwischenstand
            a.AddRange(new[] { "/NFL", "/NJH", "/NP", "/BYTES" });
            return a;
        }

        public static string ExitCodeText(int c)
        {
            if (c < 0) return "Unbekannt (Vorgang wurde abgebrochen).";
            if (c == 0) return "Keine Änderungen – Quelle und Ziel waren bereits identisch.";
            if (c >= 16) return "Schwerer Fehler – es wurde nichts kopiert (Pfade, Rechte oder Parameter prüfen).";
            var p = new List<string>();
            if ((c & 1) != 0) p.Add("Dateien wurden kopiert");
            if ((c & 2) != 0) p.Add("zusätzliche Dateien/Ordner im Ziel vorhanden");
            if ((c & 4) != 0) p.Add("abweichende Dateien/Ordner gefunden");
            if ((c & 8) != 0) p.Add("einige Dateien/Ordner konnten NICHT kopiert werden (siehe Ausgabe)");
            string t = string.Join(", ", p) + ".";
            return char.ToUpper(t[0]) + t.Substring(1);
        }

        /// <summary>Zeitstempel aller Ordner der Quelle erfassen (Junctions werden übersprungen).</summary>
        public static List<DirTime> CollectDirTimes(string root, bool recurse, PatternSet excludeDirs,
                                                    Func<bool> stop, IProgress<int> progress)
        {
            var list = new List<DirTime>();
            var ri = new DirectoryInfo(JoinRel(root, ""));
            list.Add(new DirTime { Rel = "", Depth = 0, C = ri.CreationTimeUtc, W = ri.LastWriteTimeUtc, A = ri.LastAccessTimeUtc });
            if (!recurse) return list;

            var stack = new Stack<string>();
            stack.Push("");
            int n = 0;
            while (stack.Count > 0)
            {
                if (stop()) return null;
                string rel = stack.Pop();
                DirectoryInfo[] subs;
                try { subs = new DirectoryInfo(JoinRel(root, rel)).GetDirectories(); }
                catch { continue; }
                foreach (var sd in subs)
                {
                    if ((sd.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if (excludeDirs.Match(sd.Name) || excludeDirs.Match(sd.FullName)) continue;
                    string r = rel.Length > 0 ? rel + Sep + sd.Name : sd.Name;
                    list.Add(new DirTime { Rel = r, Depth = r.Split(Sep).Length, C = sd.CreationTimeUtc, W = sd.LastWriteTimeUtc, A = sd.LastAccessTimeUtc });
                    stack.Push(r);
                    if (++n % 500 == 0) progress?.Report(n);
                }
            }
            return list;
        }

        /// <summary>Erfasste Ordner-Zeitstempel im Ziel setzen – tiefste Ordner zuerst.</summary>
        public static (int ok, int fail, int missing) ApplyDirTimes(List<DirTime> list, string destRoot,
                                                                    Action<string> log, IProgress<int> progress,
                                                                    CloudState.Keeper keep = null)
        {
            int ok = 0, fail = 0, missing = 0, i = 0;
            foreach (var e in list.OrderByDescending(x => x.Depth))
            {
                if (++i % 500 == 0) progress?.Report(i);
                string p = JoinRel(destRoot, e.Rel);
                bool native = CloudState.NativeTimes;
                if (!native && !Directory.Exists(p)) { missing++; continue; }
                try
                {
                    bool wasSync = false;
                    if (keep != null) try { wasSync = keep.Before(p); } catch (Exception dx) { Diag.Ignored(dx); }
                    // Ein Zugriff je Ordner statt vier (Prüfen + drei Zeitstempel). Gelingt das nicht, der bisherige Weg.
                    int rc = 1;
                    if (native) try { rc = CloudState.SetDirTimes(p, e.C, e.W, e.A); } catch { rc = 1; }
                    if (rc == -1) { missing++; continue; }
                    if (rc != 0)
                    {
                        if (native && !Directory.Exists(p)) { missing++; continue; }
                        Directory.SetCreationTimeUtc(p, e.C);
                        Directory.SetLastWriteTimeUtc(p, e.W);
                        Directory.SetLastAccessTimeUtc(p, e.A);
                    }
                    ok++;
                    if (wasSync) try { keep.After(p); } catch (Exception dx) { Diag.Ignored(dx); }
                }
                catch (Exception ex)
                {
                    fail++;
                    if (fail <= 20) log($"    Fehler bei {p}: {ex.Message}");
                }
            }
            return (ok, fail, missing);
        }

        /// <summary>Ordner, deren „Geändert“ im Ziel nicht (mehr) dem erfassten Wert der Quelle entspricht – z. B. weil ein
        /// Synchronisierungsdienst (OneDrive) den Ordner nach dem Kopieren angefasst hat.</summary>
        public static List<DirTime> ChangedDirTimes(List<DirTime> list, string destRoot, double tolSeconds = 2.5)
        {
            var changed = new List<DirTime>();
            foreach (var e in list)
            {
                try
                {
                    var di = new DirectoryInfo(JoinRel(destRoot, e.Rel));
                    if (di.Exists && Math.Abs((di.LastWriteTimeUtc - e.W).TotalSeconds) > tolSeconds) changed.Add(e);
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            }
            return changed;
        }

        public static string CompareTimes(FileSystemInfo a, FileSystemInfo b, double tol, bool dst)
        {
            var msgs = new List<string>();
            void Check(string name, DateTime x, DateTime y)
            {
                double diff = Math.Abs((x - y).TotalSeconds);
                if (dst && Math.Abs(diff - 3600) <= tol) return;
                if (diff > tol)
                    msgs.Add($"{name}: Quelle {x.ToLocalTime():dd.MM.yyyy HH:mm:ss} / Ziel {y.ToLocalTime():dd.MM.yyyy HH:mm:ss}");
            }
            Check("Geändert", a.LastWriteTimeUtc, b.LastWriteTimeUtc);
            Check("Erstellt", a.CreationTimeUtc, b.CreationTimeUtc);
            return msgs.Count > 0 ? string.Join(";  ", msgs) : null;
        }
    }
}
