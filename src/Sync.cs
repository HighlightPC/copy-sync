using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace RobocopyUI
{
    // =========================================================================
    //  Löschbremse (neu in 2.0): auffällig viele Löschungen nicht ungefragt ausführen
    // =========================================================================
    public sealed class GuardResult
    {
        public bool Hit, SourceEmpty;
        public long Deletes, Basis;
        public int Percent;         // Anteil der Löschungen
        public int Limit;           // eingestellte Schwelle
    }

    public static class DeleteGuard
    {
        /// <summary>Unter dieser Anzahl greift die Prozent-Schwelle nicht – kleine Ordner sollen keinen Fehlalarm auslösen.</summary>
        public const int MinCount = 10;

        /// <summary>
        /// deletes = Dateien, die gelöscht würden. basis = womit verglichen wird (Dateien der Quelle bzw. bisheriger Bestand).
        /// sourceFiles = Dateien auf der Seite, die das Löschen auslöst: 0 heißt „Quelle leer“ – der typische Fall eines nicht eingehängten Laufwerks.
        /// </summary>
        public static GuardResult Check(long deletes, long basis, long sourceFiles, int limit)
        {
            if (limit < 1 || limit > 100) limit = 50;
            long b = Math.Max(basis, deletes);
            var r = new GuardResult { Deletes = deletes, Basis = b, Limit = limit, Percent = b > 0 ? (int)Math.Min(100, deletes * 100 / b) : 0 };
            if (deletes <= 0) return r;
            if (sourceFiles <= 0) { r.Hit = r.SourceEmpty = true; return r; }
            r.Hit = deletes >= MinCount && deletes * 100 >= (long)limit * b;
            return r;
        }

        /// <summary>Löschbremse für „Synchronisieren“ aus der Zusammenfassung des Auflistens.</summary>
        public static GuardResult Check(RoboSummary sum, int limit) =>
            sum == null || !sum.Valid ? new GuardResult { Limit = limit }
                                      : Check(sum.FilesExtra, Math.Max(sum.FilesTotal, sum.FilesExtra + sum.FilesSkipped), sum.FilesTotal, limit);

        /// <summary>inSource = gelöscht würde in der Quelle (nur beim Abgleichen), sonst im Ziel.</summary>
        public static string Describe(GuardResult r, bool inSource)
        {
            if (r.SourceEmpty)
                return inSource ? $"Das Ziel enthält keine Dateien – in der Quelle würden {Pl(r.Deletes)} gelöscht."
                                : $"Die Quelle enthält keine Dateien – im Ziel würden {Pl(r.Deletes)} gelöscht.";
            return $"{(inSource ? "In der Quelle" : "Im Ziel")} würden {Pl(r.Deletes)} gelöscht – das sind {r.Percent} % (Schwelle der Löschbremse: {r.Limit} %).";
        }

        private static string Pl(long n) => n == 1 ? "1 Datei" : $"{n:N0} Dateien";
    }

    // =========================================================================
    //  Abgleich in beide Richtungen (neu in 2.0): gemerkter Stand, damit Löschungen erkannt werden
    // =========================================================================
    public struct SyncEntry
    {
        public long Size, Ticks;    // Ticks = Änderungszeit (UTC)
    }

    public sealed class SyncScan
    {
        public readonly Dictionary<string, SyncEntry> Files = new Dictionary<string, SyncEntry>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int Errors;          // Ordner, die sich nicht lesen ließen – dann ist der Bestand unvollständig
        public bool RootMissing, Stopped;
        public string FirstError = "";
    }

    public sealed class SyncDelete
    {
        public string Rel;
        public bool InSource;       // true: in der Quelle löschen (wurde im Ziel gelöscht), false: im Ziel löschen
        public long Size;
    }

    public sealed class SyncPlan
    {
        public readonly List<SyncDelete> Deletes = new List<SyncDelete>();
        public readonly List<string> EmptyDirsSource = new List<string>(), EmptyDirsDest = new List<string>();
        public readonly List<string> Conflicts = new List<string>();    // auf einer Seite gelöscht, auf der anderen geändert → bleibt erhalten
        public int InSource => Deletes.Count(d => d.InSource);
        public int InDest => Deletes.Count(d => !d.InSource);
    }

    public static class SyncState
    {
        private const string Magic = "HPC-CopySync-Stand 1";

        public static string Folder => Path.Combine(AppPaths.Data, "Abgleich");

        /// <summary>Datei mit dem gemerkten Stand für dieses Ordnerpaar (unabhängig von der Reihenfolge).</summary>
        public static string FileFor(string a, string b)
        {
            string ka = Key(a), kb = Key(b);
            if (string.CompareOrdinal(ka, kb) > 0) { var t = ka; ka = kb; kb = t; }
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes(ka + "|" + kb));
                return Path.Combine(Folder, BitConverter.ToString(h, 0, 10).Replace("-", "").ToLowerInvariant() + ".stand");
            }
        }

        private static string Key(string p)
        {
            string n = Robo.NormalizePath(p);
            try { n = NetShare.ToUnc(n) ?? n; } catch (Exception dx) { Diag.Ignored(dx); }
            return n.TrimEnd('\\', '/').ToUpperInvariant();
        }

        public static bool Exists(string a, string b) { try { return File.Exists(FileFor(a, b)); } catch (Exception dx) { Diag.Ignored(dx); return false; } }

        public static void Forget(string a, string b) { try { File.Delete(FileFor(a, b)); } catch (Exception dx) { Diag.Ignored(dx); } }

        /// <summary>Gemerkter Stand oder null (erster Lauf, Datei unlesbar).</summary>
        public static SyncScan Load(string a, string b)
        {
            try
            {
                string f = FileFor(a, b);
                if (!File.Exists(f)) return null;
                var st = new SyncScan();
                using (var fs = File.OpenRead(f))
                using (var gz = new GZipStream(fs, CompressionMode.Decompress))
                using (var rd = new StreamReader(gz, Encoding.UTF8))
                {
                    string head = rd.ReadLine();
                    if (head == null || !head.StartsWith(Magic)) return null;
                    string line;
                    while ((line = rd.ReadLine()) != null)
                    {
                        if (line.Length < 3) continue;
                        if (line[0] == 'D') { st.Dirs.Add(line.Substring(2)); continue; }
                        var p = line.Split(new[] { '\t' }, 4);
                        if (p.Length == 4 && p[0] == "F" && long.TryParse(p[1], out long size) && long.TryParse(p[2], out long ticks))
                            st.Files[p[3]] = new SyncEntry { Size = size, Ticks = ticks };
                    }
                }
                return st;
            }
            catch (Exception dx) { Diag.Ignored(dx); return null; }
        }

        public static bool Save(string a, string b, SyncScan st)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string f = FileFor(a, b), tmp = f + ".tmp";
                using (var fs = File.Create(tmp))
                using (var gz = new GZipStream(fs, CompressionLevel.Fastest))
                using (var wr = new StreamWriter(gz, new UTF8Encoding(false)))
                {
                    wr.Write(Magic + "\t" + Robo.NormalizePath(a) + "\t" + Robo.NormalizePath(b) + "\n");
                    foreach (var d in st.Dirs) wr.Write("D\t" + d + "\n");
                    foreach (var kv in st.Files) wr.Write("F\t" + kv.Value.Size + "\t" + kv.Value.Ticks + "\t" + kv.Key + "\n");
                }
                if (File.Exists(f)) File.Delete(f);
                File.Move(tmp, f);
                return true;
            }
            catch (Exception dx) { Diag.Ignored(dx); return false; }
        }

        /// <summary>Gleich groß und gleich alt (2 Sekunden Toleranz für FAT/NAS; mit /DST auch genau eine Stunde Abweichung).</summary>
        public static bool Same(SyncEntry x, SyncEntry y, bool dst)
        {
            if (x.Size != y.Size) return false;
            double d = Math.Abs((x.Ticks - y.Ticks) / (double)TimeSpan.TicksPerSecond);
            return d <= 2.0 || (dst && Math.Abs(d - 3600) <= 2.0);
        }

        /// <summary>
        /// Bestand eines Ordners erfassen – mit denselben Namensfiltern wie der Kopierlauf. Verknüpfte Ordner werden nie betreten.
        /// skip = Ordner (voller Pfad), die nicht zum Abgleich gehören (Versionsordner).
        /// </summary>
        public static SyncScan Scan(string root, Settings s, IEnumerable<string> skip, Func<bool> stop)
        {
            var sc = new SyncScan();
            string r0 = Robo.JoinRel(Robo.NormalizePath(root), "");
            if (!Directory.Exists(r0)) { sc.RootMissing = true; return sc; }
            var inc = Robo.SplitList(s.FileFilter);
            var incSet = inc.Count == 0 || inc.Contains("*.*") || inc.Contains("*") ? null : new PatternSet(inc);
            var xf = new PatternSet(Robo.SplitList(s.ExcludeFiles));
            var xd = new PatternSet(Robo.SplitList(s.ExcludeDirs));
            var skipSet = new HashSet<string>((skip ?? new string[0]).Select(p => p.TrimEnd('\\', '/')), StringComparer.OrdinalIgnoreCase);
            var stack = new Stack<string>();
            stack.Push("");
            while (stack.Count > 0)
            {
                if (stop != null && stop()) { sc.Stopped = true; return sc; }
                string rel = stack.Pop();
                FileSystemInfo[] items;
                try { items = new DirectoryInfo(Robo.JoinRel(r0, rel)).GetFileSystemInfos(); }
                catch (Exception ex)
                {
                    sc.Errors++;
                    if (sc.FirstError.Length == 0) sc.FirstError = (rel.Length == 0 ? r0 : rel) + ": " + ex.Message;
                    continue;
                }
                foreach (var it in items)
                {
                    string r = rel.Length > 0 ? rel + Robo.Sep + it.Name : it.Name;
                    if (it is DirectoryInfo)
                    {
                        if ((it.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        if (xd.Match(it.Name) || xd.Match(it.FullName) || skipSet.Contains(it.FullName.TrimEnd('\\', '/'))) continue;
                        sc.Dirs.Add(r);
                        stack.Push(r);
                    }
                    else if (it is FileInfo fi)
                    {
                        if (incSet != null && !incSet.Match(fi.Name)) continue;
                        if (xf.Match(fi.Name) || xf.Match(fi.FullName)) continue;
                        long ticks;
                        try { ticks = fi.LastWriteTimeUtc.Ticks; } catch { ticks = 0; }
                        sc.Files[r] = new SyncEntry { Size = fi.Length, Ticks = ticks };
                    }
                }
            }
            return sc;
        }

        /// <summary>
        /// Was seit dem letzten Abgleich auf einer Seite gelöscht wurde, soll auch auf der anderen verschwinden –
        /// aber nur, wenn die Datei dort seither unverändert ist. Sonst bleibt sie (Konflikt) und wird zurückkopiert.
        /// </summary>
        public static SyncPlan Plan(SyncScan state, SyncScan a, SyncScan b, bool dst)
        {
            var plan = new SyncPlan();
            if (state == null) return plan;
            foreach (var kv in state.Files)
            {
                bool inA = a.Files.TryGetValue(kv.Key, out var ea), inB = b.Files.TryGetValue(kv.Key, out var eb);
                if (inA == inB) continue;                          // beide da oder beide weg
                var other = inA ? ea : eb;
                if (Same(other, kv.Value, dst)) plan.Deletes.Add(new SyncDelete { Rel = kv.Key, InSource = inA, Size = other.Size });
                else if (plan.Conflicts.Count < 500) plan.Conflicts.Add(kv.Key);
            }
            foreach (var d in state.Dirs)
            {
                bool inA = a.Dirs.Contains(d), inB = b.Dirs.Contains(d);
                if (inA && !inB) plan.EmptyDirsSource.Add(d);
                else if (inB && !inA) plan.EmptyDirsDest.Add(d);
            }
            return plan;
        }

        /// <summary>Nach dem Lauf: gemerkt wird nur, was auf beiden Seiten gleich vorhanden ist.</summary>
        public static SyncScan Common(SyncScan a, SyncScan b, bool dst)
        {
            var st = new SyncScan();
            foreach (var kv in a.Files)
                if (b.Files.TryGetValue(kv.Key, out var eb) && Same(kv.Value, eb, dst)) st.Files[kv.Key] = kv.Value;
            foreach (var d in a.Dirs) if (b.Dirs.Contains(d)) st.Dirs.Add(d);
            return st;
        }

        /// <summary>Geplante Löschungen ausführen. Mit Versionsordner wird verschoben statt gelöscht.</summary>
        public static (int done, int failed, List<string> messages) Apply(SyncPlan plan, bool inSource, string root, string versionStampDir, Func<bool> stop)
        {
            int done = 0, failed = 0;
            var msgs = new List<string>();
            var items = plan.Deletes.Where(d => d.InSource == inSource).ToList();
            if (versionStampDir != null)
            {
                var vp = new VersionPlan();
                foreach (var d in items) vp.Items.Add(new VersionItem { Rel = d.Rel, IsDir = false, Extra = true });
                var mv = Versioner.Move(vp, root, versionStampDir, stop ?? (() => false));
                done = mv.moved; failed = mv.failed;
                msgs.AddRange(mv.messages);
            }
            else
            {
                foreach (var d in items)
                {
                    if (stop != null && stop()) break;
                    string p = Robo.JoinRel(root, d.Rel);
                    try
                    {
                        if (!File.Exists(p)) continue;
                        File.SetAttributes(p, FileAttributes.Normal);
                        File.Delete(p);
                        done++;
                        if (msgs.Count < 200) msgs.Add("    gelöscht   " + p);
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        if (msgs.Count < 200) msgs.Add("    FEHLER beim Löschen   " + p + "   " + ex.Message);
                    }
                }
            }
            // Ordner, die auf der anderen Seite gelöscht wurden: entfernen, wenn sie jetzt leer sind (tiefste zuerst)
            foreach (var d in (inSource ? plan.EmptyDirsSource : plan.EmptyDirsDest).OrderByDescending(x => x.Length))
            {
                if (stop != null && stop()) break;
                try
                {
                    string p = Robo.JoinRel(root, d);
                    if (Directory.Exists(p) && !Directory.EnumerateFileSystemEntries(p).Any()) Directory.Delete(p, false);
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            }
            return (done, failed, msgs);
        }
    }

    // =========================================================================
    //  Vorschau (neu in 2.0): Liste der Änderungen aus dem Auflisten (/L)
    // =========================================================================
    public enum ChangeKind { New, Changed, Delete }

    public sealed class ChangeItem
    {
        public ChangeKind Kind;
        public string Rel;
        public long Size;
        public bool IsDir;
        public bool Back;           // Abgleich: Richtung Ziel → Quelle bzw. Löschung in der Quelle
        public string TopDir => Rel.IndexOf(Robo.Sep) > 0 ? Rel.Substring(0, Rel.IndexOf(Robo.Sep)) : "";
    }

    public static class ChangeList
    {
        private static readonly Regex SizeRx = new Regex(@"^\d[\d.,]*(\s?[kmgtKMGT])?$");
        private static readonly string[] OverwriteClasses = { "newer", "neuer", "older", "älter", "changed", "geändert", "tweaked", "optimiert", "modified" };

        /// <summary>Zeilen von robocopy /L /FP /BYTES auswerten. purge = Überzähliges im Ziel wird gelöscht.</summary>
        public static List<ChangeItem> Parse(IEnumerable<string> lines, string srcRoot, string dstRoot, bool purge, bool back = false)
        {
            var list = new List<ChangeItem>();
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
                    if (!extra || !purge) continue;
                    string r = Versioner.RelOf(last, dstRoot);
                    if (!string.IsNullOrEmpty(r) && seen.Add("D|" + r)) list.Add(new ChangeItem { Kind = ChangeKind.Delete, Rel = r, IsDir = true, Back = back });
                    continue;
                }
                if (parts.Length < 3 || !SizeRx.IsMatch(parts[parts.Length - 2])) continue;
                if (extra && !purge) continue;
                string c = cls.ToLowerInvariant().TrimStart('*').Trim();
                string rel = extra ? Versioner.RelOf(last, dstRoot) : Versioner.RelOf(last, srcRoot) ?? Versioner.RelOf(last, dstRoot);
                if (string.IsNullOrEmpty(rel) || !seen.Add((extra ? "X|" : "F|") + rel)) continue;
                list.Add(new ChangeItem
                {
                    Kind = extra ? ChangeKind.Delete : OverwriteClasses.Contains(c) ? ChangeKind.Changed : ChangeKind.New,
                    Rel = rel, Size = RoboSummary.ParseSize(parts[parts.Length - 2]), Back = back
                });
            }
            return list;
        }
    }

    // =========================================================================
    //  Schattenkopie (neu in 2.0): Quelle über einen Volumeschattenkopie-Schnappschuss lesen,
    //  damit auch geöffnete Dateien (Outlook-PST, Datenbanken) kopiert werden. Nur lokal und als Administrator.
    // =========================================================================
    public sealed class ShadowCopy : IDisposable
    {
        public string Id = "", Link = "", Volume = "";
        /// <summary>Quelle innerhalb der Schattenkopie.</summary>
        public string SourcePath = "";

        public static bool Simulated => AppPaths.TestEnv("HPC_COPYSYNC_TEST_VSS") == "1";
        private static string Leftovers => Path.Combine(AppPaths.Data, "schattenkopien.txt");

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateSymbolicLinkW(string lpSymlinkFileName, string lpTargetFileName, int dwFlags);

        /// <summary>null = möglich, sonst der Grund, warum es nicht geht.</summary>
        public static string Obstacle(string source)
        {
            string p = Robo.NormalizePath(source);
            if (Simulated) return AppPaths.TestEnv("HPC_COPYSYNC_TEST_VSS_FAIL");
            if (p.StartsWith("\\\\")) return "Die Quelle liegt im Netzwerk – Schattenkopien gibt es nur für lokale Laufwerke.";
            try
            {
                var di = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(p)));
                if (di.DriveType != DriveType.Fixed && di.DriveType != DriveType.Removable)
                    return "Die Quelle liegt nicht auf einem lokalen Laufwerk – Schattenkopien gibt es nur dort.";
            }
            catch (Exception dx) { Diag.Ignored(dx); return "Das Laufwerk der Quelle ließ sich nicht bestimmen."; }
            if (!Robo.IsAdmin()) return "Das Programm läuft nicht als Administrator (Menü Datei › Als Administrator neu starten; bei Aufgaben: „Mit höchsten Rechten ausführen“).";
            return null;
        }

        /// <summary>Schattenkopie des Quell-Laufwerks anlegen und als Ordner einhängen. Fehler kommen als Text zurück.</summary>
        public static (ShadowCopy shadow, string error) Create(string source)
        {
            string why = Obstacle(source);
            if (why != null) return (null, why);
            var sc = new ShadowCopy();
            try
            {
                string full = Simulated ? Robo.NormalizePath(source) : Path.GetFullPath(Robo.NormalizePath(source));
                sc.Volume = Path.GetPathRoot(full);
                string rest = full.Substring(sc.Volume.Length).TrimStart('\\', '/');
                string device;
                if (Simulated) { sc.Id = "{" + Guid.NewGuid().ToString().ToUpperInvariant() + "}"; device = sc.Volume; }
                else
                {
                    CleanupLeftovers();
                    sc.Id = WmiCreate(sc.Volume, out device);
                    Remember(sc.Id, true);
                }
                sc.Link = Path.Combine(Path.GetTempPath(), "HPC-CopySync-VSS-" + sc.Id.Trim('{', '}').Substring(0, 8));
                try { if (Directory.Exists(sc.Link)) Directory.Delete(sc.Link, false); } catch (Exception dx) { Diag.Ignored(dx); }
                if (Simulated)
                {
                    using (var p = Process.Start(new ProcessStartInfo("ln", "-s \"" + device + "\" \"" + sc.Link + "\"") { UseShellExecute = false })) p.WaitForExit();
                    if (!Directory.Exists(sc.Link)) throw new IOException("Verknüpfung nicht angelegt");
                }
                else if (!CreateSymbolicLinkW(sc.Link, device.TrimEnd('\\') + "\\", 1))
                    throw new IOException("Verknüpfung zur Schattenkopie nicht angelegt (Windows-Fehler " + Marshal.GetLastWin32Error() + ")");
                sc.SourcePath = rest.Length > 0 ? Path.Combine(sc.Link, rest) : sc.Link + Path.DirectorySeparatorChar;
                if (!Directory.Exists(sc.SourcePath)) throw new IOException("Quelle in der Schattenkopie nicht gefunden");
                return (sc, null);
            }
            catch (Exception ex)
            {
                sc.Dispose();
                return (null, ex.Message);
            }
        }

        public void Dispose()
        {
            try
            {
                if (Link.Length > 0)
                {
                    if (Simulated) { try { File.Delete(Link); } catch (Exception dx) { Diag.Ignored(dx); } }
                    if (Directory.Exists(Link)) Directory.Delete(Link, false);     // entfernt nur die Verknüpfung
                }
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            Link = "";
            if (Id.Length > 0 && !Simulated)
            {
                try { WmiDelete(Id); Remember(Id, false); } catch (Exception dx) { Diag.Ignored(dx); }
            }
            Id = "";
        }

        /// <summary>Schattenkopien eines abgestürzten Laufs entfernen – sie belegen sonst Speicherplatz.</summary>
        public static int CleanupLeftovers()
        {
            int n = 0;
            try
            {
                if (Simulated || !File.Exists(Leftovers)) return 0;
                foreach (var id in File.ReadAllLines(Leftovers).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList())
                {
                    try { WmiDelete(id); n++; } catch (Exception dx) { Diag.Ignored(dx); }
                    Remember(id, false);
                }
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            return n;
        }

        private static void Remember(string id, bool add)
        {
            try
            {
                var ids = File.Exists(Leftovers) ? File.ReadAllLines(Leftovers).Select(x => x.Trim()).Where(x => x.Length > 0).ToList() : new List<string>();
                ids.RemoveAll(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase));
                if (add) ids.Add(id);
                if (ids.Count == 0) File.Delete(Leftovers);
                else { Directory.CreateDirectory(AppPaths.Data); File.WriteAllLines(Leftovers, ids); }
            }
            catch (Exception dx) { Diag.Ignored(dx); }
        }

        private static string CreateError(uint rc)
        {
            switch (rc)
            {
                case 1: return "Zugriff verweigert";
                case 3: return "Laufwerk nicht gefunden";
                case 4: return "Dieses Laufwerk unterstützt keine Schattenkopien";
                case 6: return "Zu wenig Speicherplatz für die Schattenkopie";
                case 7: return "Das Laufwerk wird gerade verwendet";
                case 8: return "Die Höchstzahl an Schattenkopien ist erreicht";
                case 9: return "Es läuft bereits eine andere Schattenkopie";
                default: return "Windows meldet Fehler " + rc + " beim Anlegen der Schattenkopie";
            }
        }

        // WMI steht nur unter Windows bereit – diese Methoden werden sonst nie aufgerufen.
        private static string WmiCreate(string volume, out string device)
        {
            string id;
            using (var cls = new System.Management.ManagementClass(new System.Management.ManagementPath(@"\\.\root\cimv2:Win32_ShadowCopy")))
            using (var inp = cls.GetMethodParameters("Create"))
            {
                inp["Volume"] = volume;
                inp["Context"] = "ClientAccessible";
                using (var res = cls.InvokeMethod("Create", inp, null))
                {
                    uint rc = Convert.ToUInt32(res["ReturnValue"]);
                    if (rc != 0) throw new InvalidOperationException(CreateError(rc));
                    id = Convert.ToString(res["ShadowID"]);
                }
            }
            device = null;
            using (var q = new System.Management.ManagementObjectSearcher(@"root\cimv2", "SELECT DeviceObject FROM Win32_ShadowCopy WHERE ID='" + id + "'"))
                foreach (System.Management.ManagementObject o in q.Get())
                    using (o) device = Convert.ToString(o["DeviceObject"]);
            if (string.IsNullOrEmpty(device))
            {
                try { WmiDelete(id); } catch (Exception dx) { Diag.Ignored(dx); }
                throw new InvalidOperationException("Die Schattenkopie wurde angelegt, ist aber nicht auffindbar");
            }
            return id;
        }

        private static void WmiDelete(string id)
        {
            using (var q = new System.Management.ManagementObjectSearcher(@"root\cimv2", "SELECT * FROM Win32_ShadowCopy WHERE ID='" + id.Replace("'", "") + "'"))
                foreach (System.Management.ManagementObject o in q.Get())
                    using (o) o.Delete();
        }
    }

    // =========================================================================
    //  Überwachung (neu in 2.0): bei Änderungen in einem Ordner automatisch starten
    // =========================================================================
    public sealed class FolderWatch : IDisposable
    {
        private readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        private readonly HashSet<string> ignore = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private long lastTicks;
        private int dirty;
        public string Error = "";

        public bool Dirty => System.Threading.Volatile.Read(ref dirty) != 0;
        public DateTime LastEvent => new DateTime(System.Threading.Interlocked.Read(ref lastTicks), DateTimeKind.Utc);
        public int Count => watchers.Count;

        /// <summary>ignoreDirs = Ordner, deren Änderungen nicht zählen (Versionsordner).</summary>
        public FolderWatch(IEnumerable<string> roots, IEnumerable<string> ignoreDirs)
        {
            foreach (var d in ignoreDirs ?? new string[0]) ignore.Add(d.TrimEnd('\\', '/'));
            foreach (var r in roots)
            {
                try
                {
                    var w = new FileSystemWatcher(Robo.JoinRel(Robo.NormalizePath(r), ""))
                    {
                        IncludeSubdirectories = true, InternalBufferSize = 64 * 1024,
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size
                    };
                    w.Changed += OnEvent; w.Created += OnEvent; w.Deleted += OnEvent; w.Renamed += (s, e) => OnEvent(s, e);
                    w.Error += (s, e) => Mark();       // Puffer übergelaufen: es hat sich jedenfalls etwas geändert
                    w.EnableRaisingEvents = true;
                    watchers.Add(w);
                }
                catch (Exception ex) { Error = ex.Message; }
            }
        }

        private void OnEvent(object sender, FileSystemEventArgs e)
        {
            string p = e.FullPath ?? "";
            foreach (var ig in ignore)
                if (p.Length >= ig.Length && p.StartsWith(ig, StringComparison.OrdinalIgnoreCase)) return;
            Mark();
        }

        private void Mark()
        {
            System.Threading.Interlocked.Exchange(ref lastTicks, DateTime.UtcNow.Ticks);
            System.Threading.Volatile.Write(ref dirty, 1);
        }

        public void Reset() => System.Threading.Volatile.Write(ref dirty, 0);

        public void Dispose()
        {
            foreach (var w in watchers) { try { w.EnableRaisingEvents = false; w.Dispose(); } catch (Exception dx) { Diag.Ignored(dx); } }
            watchers.Clear();
        }
    }
}
