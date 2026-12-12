using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RobocopyUI
{
    // =========================================================================
    //  Synchronisierte Ordner erkennen (OneDrive und andere Cloud-Dienste) – neu in 1.6.2.
    //  Solche Dienste fassen neue Ordner nach dem Kopieren an; dabei bekommt der Ordner das aktuelle Datum.
    // =========================================================================
    public static class CloudSync
    {
        [DllImport("cldapi.dll", CharSet = CharSet.Unicode)]
        private static extern int CfGetSyncRootInfoByPath(string path, int infoClass, IntPtr buffer, int length, out int returned);

        /// <summary>Name des Dienstes, der den Ordner synchronisiert („OneDrive“, „Cloud-Abgleich“) – sonst null.</summary>
        public static string Provider(string path)
        {
            string test = AppPaths.TestEnv("HPC_COPYSYNC_TEST_CLOUD");     // nur für Tests außerhalb von Windows
            if (!string.IsNullOrEmpty(test)) return test;
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return null;
            try
            {
                string full = Path.GetFullPath(path).TrimEnd('\\') + "\\";
                foreach (var root in OneDriveRoots())
                    if (full.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return "OneDrive";

                string probe = full.TrimEnd('\\');
                while (!string.IsNullOrEmpty(probe) && !Directory.Exists(probe)) probe = Path.GetDirectoryName(probe);
                if (string.IsNullOrEmpty(probe)) return null;
                IntPtr buf = Marshal.AllocHGlobal(64);
                try { if (CfGetSyncRootInfoByPath(probe, 0, buf, 64, out int _) == 0) return "Cloud-Abgleich"; }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch (Exception dx) { Diag.Ignored(dx); }      // ältere Windows-Version ohne cldapi.dll, ungültiger Pfad …
            return null;
        }

        private static IEnumerable<string> OneDriveRoots()
        {
            var roots = new List<string>();
            foreach (var name in new[] { "OneDrive", "OneDriveCommercial", "OneDriveConsumer" })
            {
                string v = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrWhiteSpace(v)) roots.Add(v);
            }
            void FromRegistry(string keyPath, string valueName)
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(keyPath))
                    {
                        if (key == null) return;
                        foreach (var sub in key.GetSubKeyNames())
                            using (var k = key.OpenSubKey(sub))
                            {
                                string v = k?.GetValue(valueName) as string;
                                if (!string.IsNullOrWhiteSpace(v)) roots.Add(v);
                            }
                    }
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            }
            FromRegistry(@"Software\Microsoft\OneDrive\Accounts", "UserFolder");
            FromRegistry(@"Software\SyncEngines\Providers\OneDrive", "MountPoint");     // auch synchronisierte SharePoint-Bibliotheken
            return roots.Distinct(StringComparer.OrdinalIgnoreCase);
        }
    }

    // =========================================================================
    //  Sync-Status von Cloud-Ordnern („synchronisiert“ / „Synchronisierung ausstehend“) – neu in 1.7.1.
    //  Wird das Datum eines bereits synchronisierten Ordners geändert, nimmt Windows dem Ordner das Merkmal
    //  „synchronisiert“. OneDrive hat danach nichts hochzuladen (Ordnerdaten werden nicht übertragen) und setzt
    //  das Merkmal nicht immer wieder – der Ordner zeigt dann dauerhaft die blauen Pfeile.
    // =========================================================================
    public static class CloudState
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetFileTime(IntPtr handle, ref long creation, ref long access, ref long write);
        [DllImport("cldapi.dll")]
        private static extern int CfGetPlaceholderInfo(IntPtr handle, int infoClass, IntPtr buffer, int length, out int returned);
        [DllImport("cldapi.dll")]
        private static extern int CfSetInSyncState(IntPtr handle, int state, int flags, IntPtr usn);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern void SHChangeNotify(int eventId, int flags, string item, IntPtr item2);

        private static readonly IntPtr Invalid = new IntPtr(-1);
        private const int BufLen = 4096 + 64;          // CF_PLACEHOLDER_BASIC_INFO mit größtmöglicher Kennung
        private static bool off;                       // cldapi.dll fehlt (Windows vor 10/1709)

        // --- nur für Tests außerhalb von Windows: HPC_COPYSYNC_TEST_CLOUD gesetzt, HPC_COPYSYNC_TEST_PENDING = Namensenden mit „|“ getrennt
        private static readonly bool Test = !string.IsNullOrEmpty(AppPaths.TestEnv("HPC_COPYSYNC_TEST_CLOUD"));
        private static readonly HashSet<string> testPending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> testDone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static string Key(string p) => p.TrimEnd('\\', '/');
        private static bool TestInSync(string p)
        {
            p = Key(p);
            lock (testPending)
            {
                if (testPending.Contains(p)) return false;
                if (testDone.Contains(p)) return true;
                string list = AppPaths.TestEnv("HPC_COPYSYNC_TEST_PENDING") ?? "";
                return !list.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Any(x => p.EndsWith(x, StringComparison.OrdinalIgnoreCase));
            }
        }

        public static bool Available => Test || (Environment.OSVersion.Platform == PlatformID.Win32NT && !off);

        private static IntPtr Open(string path, uint access, out int error, uint flags = 0x02000000 | 0x00200000)
        {
            string p = path.TrimEnd('\\', '/');
            if (p.Length == 2 && p[1] == ':') p += "\\";
            if (p.Length >= 240 && !p.StartsWith(@"\\?\"))
                p = p.StartsWith(@"\\") ? @"\\?\UNC\" + p.Substring(2) : @"\\?\" + p;
            // FILE_FLAG_BACKUP_SEMANTICS (Ordner öffnen) | FILE_FLAG_OPEN_REPARSE_POINT (nichts aus der Cloud nachladen)
            IntPtr h = CreateFileW(p, access, 7, IntPtr.Zero, 3, flags, IntPtr.Zero);
            error = h == Invalid ? Marshal.GetLastWin32Error() : 0;
            return h;
        }

        /// <summary>true = die drei Zeitstempel eines Ordners lassen sich mit einem einzigen Zugriff setzen (nur unter Windows).</summary>
        public static bool NativeTimes => !Test && Environment.OSVersion.Platform == PlatformID.Win32NT;

        /// <summary>„Erstellt“, „Geändert“ und „Zugriff“ eines Ordners mit EINEM Öffnen setzen – statt je einem Öffnen pro Zeitstempel
        /// (auf einem NAS mit vielen Ordnern spart das Minuten). 0 = gesetzt, -1 = Ordner fehlt, sonst der Fehlercode von Windows.</summary>
        public static int SetDirTimes(string path, DateTime creationUtc, DateTime writeUtc, DateTime accessUtc)
        {
            long c = creationUtc.ToFileTimeUtc(), w = writeUtc.ToFileTimeUtc(), a = accessUtc.ToFileTimeUtc();
            // FILE_WRITE_ATTRIBUTES, FILE_FLAG_BACKUP_SEMANTICS (Ordner öffnen; Verknüpfungen wie bisher auflösen)
            IntPtr h = Open(path, 0x100, out int err, 0x02000000);
            if (h == Invalid) return err == 2 || err == 3 ? -1 : err == 0 ? 31 : err;
            try { return SetFileTime(h, ref c, ref a, ref w) ? 0 : Math.Max(1, Marshal.GetLastWin32Error()); }
            finally { CloseHandle(h); }
        }

        /// <summary>true = synchronisiert, false = Synchronisierung ausstehend, null = kein Cloud-Element (oder nicht ermittelbar).</summary>
        public static bool? InSync(string path)
        {
            if (Test) return TestInSync(path);
            if (!Available) return null;
            IntPtr h = Open(path, 0x80, out int _);                     // FILE_READ_ATTRIBUTES
            if (h == Invalid) return null;
            IntPtr buf = Marshal.AllocHGlobal(BufLen);
            try
            {
                if (CfGetPlaceholderInfo(h, 0, buf, BufLen, out int _) != 0) return null;
                return Marshal.ReadInt32(buf, 4) == 1;                  // CF_PLACEHOLDER_BASIC_INFO.InSyncState
            }
            catch (DllNotFoundException) { off = true; return null; }
            catch (EntryPointNotFoundException) { off = true; return null; }
            finally { Marshal.FreeHGlobal(buf); CloseHandle(h); }
        }

        /// <summary>Ordner oder Datei als „synchronisiert“ kennzeichnen. 0 = gelungen, sonst der Fehlercode von Windows.</summary>
        public static int SetInSync(string path)
        {
            if (Test) { lock (testPending) { testPending.Remove(Key(path)); testDone.Add(Key(path)); } return 0; }
            if (!Available) return unchecked((int)0x80004001);
            int hr = unchecked((int)0x80004005);
            // FILE_READ_ATTRIBUTES | FILE_WRITE_ATTRIBUTES – bei „Zugriff verweigert“ zusätzlich WRITE_DAC bzw. FILE_WRITE_DATA
            foreach (uint access in new uint[] { 0x180, 0x40180, 0x182 })
            {
                IntPtr h = Open(path, access, out int err);
                if (h == Invalid) { hr = unchecked((int)0x80070000) | (err & 0xFFFF); if (err == 5) continue; break; }
                try
                {
                    long same = 0, keep = -1;                           // -1: dieser Zugriff verändert „Geändert“/„Zugriff“ nicht
                    SetFileTime(h, ref same, ref keep, ref keep);
                    hr = CfSetInSyncState(h, 1, 0, IntPtr.Zero);        // CF_IN_SYNC_STATE_IN_SYNC
                }
                catch (DllNotFoundException) { off = true; return unchecked((int)0x80004001); }
                catch (EntryPointNotFoundException) { off = true; return unchecked((int)0x80004001); }
                finally { CloseHandle(h); }
                if (hr == 0)
                {
                    Refresh(path);
                    return 0;
                }
                if (hr != unchecked((int)0x80070005)) break;
            }
            return hr;
        }

        /// <summary>Den Explorer bitten, das Symbol des Ordners neu zu zeichnen.</summary>
        public static void Refresh(string path)
        {
            if (Test || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            try { SHChangeNotify(0x00002000, 0x0005, path.TrimEnd('\\', '/'), IntPtr.Zero); } catch (Exception dx) { Diag.Ignored(dx); }      // SHCNE_UPDATEITEM, SHCNF_PATHW
        }

        /// <summary>Merkt sich vor einer Datumsänderung, ob ein Ordner synchronisiert war, und stellt das danach wieder her.</summary>
        public sealed class Keeper
        {
            public int Restored, Failed, LastError;
            public bool Before(string path) => InSync(path) == true;
            public void After(string path)
            {
                if (Test) lock (testPending) { testDone.Remove(Key(path)); testPending.Add(Key(path)); }
                if (InSync(path) != false) return;                     // die Änderung hat den Status nicht berührt
                int hr = SetInSync(path);
                if (hr == 0) Restored++; else { Failed++; LastError = hr; }
            }
        }

        public struct Result
        {
            public int Checked, Marked, Pending, Failed, LastError;
            public string FirstPending;
        }

        /// <summary>Ordner (tiefste zuerst), deren Inhalt vollständig synchronisiert ist, die selbst aber noch „ausstehend“ zeigen,
        /// als synchronisiert kennzeichnen. Ordner mit noch nicht synchronisiertem Inhalt bleiben unberührt.</summary>
        public static Result Settle(IEnumerable<string> dirsDeepestFirst, Func<bool> stop = null, bool refreshShell = false)
        {
            var r = new Result();
            foreach (string d in dirsDeepestFirst)
            {
                if (stop != null && stop()) break;
                bool? s = InSync(d);
                if (s == null) continue;
                r.Checked++;
                if (s == true) { if (refreshShell) Refresh(d); continue; }
                if (!ChildrenInSync(d)) { r.Pending++; if (r.FirstPending == null) r.FirstPending = d; continue; }
                int hr = SetInSync(d);
                if (hr == 0) r.Marked++; else { r.Failed++; r.LastError = hr; }
            }
            return r;
        }

        private static bool ChildrenInSync(string dir)
        {
            try
            {
                foreach (var e in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                {
                    const FileAttributes hiddenSystem = FileAttributes.Hidden | FileAttributes.System;
                    if ((e.Attributes & hiddenSystem) == hiddenSystem) continue;       // desktop.ini, Thumbs.db – werden nicht synchronisiert
                    if (InSync(e.FullName) != true) return false;
                }
                return true;
            }
            catch (Exception dx) { Diag.Ignored(dx); return false; }
        }

        /// <summary>Alle Ordner unter „root“ (einschließlich root), tiefste zuerst. Nur-online-Ordner werden nicht geöffnet.</summary>
        public static List<string> Tree(string root, Func<bool> stop = null)
        {
            var all = new List<(string path, int depth)> { (root, 0) };
            var stack = new Stack<(string path, int depth)>();
            stack.Push((root, 0));
            while (stack.Count > 0)
            {
                if (stop != null && stop()) break;
                var (p, depth) = stack.Pop();
                DirectoryInfo[] subs;
                try { subs = new DirectoryInfo(p).GetDirectories(); } catch { continue; }
                foreach (var sd in subs)
                {
                    int a = (int)sd.Attributes;
                    if ((a & 0x400) != 0 && InSync(sd.FullName) == null) continue;     // Verknüpfung (Junction), kein Cloud-Ordner
                    all.Add((sd.FullName, depth + 1));
                    if ((a & 0x1000) != 0 || (a & 0x40000) != 0) continue;             // nur online: Inhalt nicht aus der Cloud abrufen
                    stack.Push((sd.FullName, depth + 1));
                }
            }
            return all.OrderByDescending(x => x.depth).Select(x => x.path).ToList();
        }

        public static string Describe(string cloud, Result r)
        {
            if (r.Checked == 0) return $">>> {cloud}-Status der Ordner: nicht ermittelbar – die Ordner sind von {cloud} noch nicht erfasst.";
            if (r.Marked == 0 && r.Pending == 0 && r.Failed == 0) return $">>> {cloud}-Status der Ordner: alle {r.Checked:N0} Ordner sind synchronisiert.";
            var parts = new List<string>();
            if (r.Marked > 0) parts.Add($"{r.Marked:N0} als synchronisiert gekennzeichnet");
            if (r.Pending > 0) parts.Add($"{r.Pending:N0} mit noch nicht synchronisiertem Inhalt unverändert gelassen");
            if (r.Failed > 0) parts.Add($"{r.Failed:N0} nicht änderbar (Windows-Fehler 0x{r.LastError:X8})");
            return $">>> {cloud}-Status der Ordner: {r.Checked:N0} geprüft – " + string.Join(", ", parts) + ".";
        }
    }

    // =========================================================================
    //  WebDAV-Laufwerke: Windows (Dienst „WebClient“) begrenzt dort die Dateigröße – größere Dateien scheitern mit Fehler 223
    // =========================================================================
    public static class WebDav
    {
        public const long DefaultLimit = 50000000;           // Vorgabe von Windows: 50 MB
        public const long MaxLimit = 4294967295;             // mehr lässt der Dienst nicht zu (4 GB)

        /// <summary>true für Pfade, die Windows über WebDAV anspricht: „\\server@SSL\DavWWWRoot\…“, „\\server@8080\…“.</summary>
        public static bool IsDavUnc(string unc)
        {
            if (Regex.IsMatch(unc ?? "", @"^https?://", RegexOptions.IgnoreCase)) return true;     // „net use Z: https://…“
            var m = Regex.Match(unc ?? "", @"^\\\\([^\\/]+)([\\/]([^\\/]+))?");
            if (!m.Success) return false;
            string host = m.Groups[1].Value, share = m.Groups[3].Value;
            return host.IndexOf("@SSL", StringComparison.OrdinalIgnoreCase) >= 0 || Regex.IsMatch(host, @"@\d+$")
                || share.Equals("DavWWWRoot", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Wie <see cref="IsDavUnc"/>, löst aber vorher den Laufwerksbuchstaben auf (Z: → \\server@SSL\DavWWWRoot).</summary>
        public static bool IsDav(string path)
        {
            try
            {
                string unc = NetShare.ToUnc(path);
                if (IsDavUnc(unc)) return true;
                // Ist Port 445 gesperrt, verbindet Windows „\\Server\Freigabe“ stillschweigend über WebDAV – am Pfad ist das nicht
                // zu sehen, nur am Netzwerkanbieter der Verbindung.
                return unc.StartsWith("\\\\") && IsDavProvider(NetShare.ProviderOf(unc), ProviderName());
            }
            catch (Exception dx) { Diag.Ignored(dx); return false; }
        }

        /// <summary>Name, unter dem Windows den WebDAV-Anbieter führt (Dienst „WebClient“).</summary>
        public static string ProviderName()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\WebClient\NetworkProvider"))
                    return key?.GetValue("Name") as string;
            }
            catch (Exception dx) { Diag.Ignored(dx); return null; }
        }

        /// <summary>Gehört die Verbindung dem WebDAV-Anbieter? davName = sein Name auf diesem Computer (Registry), sonst der übliche.</summary>
        public static bool IsDavProvider(string provider, string davName)
        {
            if (string.IsNullOrWhiteSpace(provider)) return false;
            provider = provider.Trim();
            return (!string.IsNullOrWhiteSpace(davName) && provider.Equals(davName.Trim(), StringComparison.OrdinalIgnoreCase))
                || provider.Equals("Web Client Network", StringComparison.OrdinalIgnoreCase);
        }

        public static string ConnectedNote(string server) =>
            $"Achtung: Die Verbindung läuft über WebDAV, nicht über SMB – Port 445 zu {server} ist von diesem Computer aus offenbar nicht erreichbar, Windows ist deshalb auf WebDAV ausgewichen. " +
            $"Darüber kopiert Windows langsam und nur Dateien bis {Fmt.Bytes(Limit())} (höchstens 4 GB); größere scheitern mit Fehler 223.";

        /// <summary>Grenze aus der Registry (FileSizeLimitInBytes), sonst die Vorgabe von Windows.</summary>
        public static long Limit()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\WebClient\Parameters"))
                    return LimitFrom(key?.GetValue("FileSizeLimitInBytes"));
            }
            catch (Exception dx) { Diag.Ignored(dx); return DefaultLimit; }
        }

        /// <summary>Der Wert ist ein DWORD – .NET liefert ihn als int, ab 2 GB also negativ.</summary>
        public static long LimitFrom(object value)
        {
            long v = value is int i ? (uint)i : value is long l ? l : 0;
            return v <= 0 ? DefaultLimit : Math.Min(v, MaxLimit);
        }

        /// <summary>Analyse nur der Dateien über der Grenze: wie die normale Analyse, mit /MIN.</summary>
        public static List<string> OversizeArgs(Settings s, long limit)
        {
            var a = Robo.BuildScanArgs(s);
            long min = limit + 1;
            foreach (var x in a)
                if (x.StartsWith("/MIN:", StringComparison.OrdinalIgnoreCase) && long.TryParse(x.Substring(5), out long own)) min = Math.Max(min, own);
            a.RemoveAll(x => x.StartsWith("/MIN:", StringComparison.OrdinalIgnoreCase));
            a.Add("/MIN:" + min);
            return a;
        }

        public static string Advice(long limit) =>
            $"Windows begrenzt bei WebDAV-Laufwerken die Dateigröße – hier auf {Fmt.Bytes(limit)} (Dienst „WebClient“, Wert FileSizeLimitInBytes, höchstens 4 GB). " +
            "Größere Dateien scheitern mit Fehler 223, auch nach Wiederholungen. Empfehlung: die Freigabe über SMB verbinden (\\\\Server\\Freigabe) statt über WebDAV.";
    }

    // =========================================================================
    //  Anmeldung an Netzwerkfreigaben (neu in 1.4)
    // =========================================================================
    public static class NetShare
    {
        /// <summary>„\\Server\Freigabe“ aus einem UNC-Pfad, sonst null.</summary>
        public static string ShareRoot(string path)
        {
            var m = Regex.Match(Robo.NormalizePath(path ?? ""), @"^\\\\[^\\/]+[\\/][^\\/]+");
            return m.Success ? m.Value : null;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetGetConnection(string localName, System.Text.StringBuilder remoteName, ref int length);

        /// <summary>„Z:\Ordner“ → „\\Server\Freigabe\Ordner“, wenn Z: ein verbundenes Netzlaufwerk ist; sonst unverändert.
        /// Wichtig beim Neustart als Administrator: Dort sind die Laufwerksbuchstaben des Benutzers nicht verbunden.</summary>
        public static string ToUnc(string path)
        {
            string p = Robo.NormalizePath(path ?? "");
            var m = Regex.Match(p, @"^([A-Za-z]:)(.*)$");
            if (!m.Success) return p;
            try
            {
                var sb = new System.Text.StringBuilder(512);
                int len = sb.Capacity;
                if (WNetGetConnection(m.Groups[1].Value, sb, ref len) != 0 || sb.Length == 0) return p;
                string rest = m.Groups[2].Value.TrimStart('\\');
                return sb.ToString().TrimEnd('\\') + (rest.Length > 0 ? "\\" + rest : "");
            }
            catch (Exception dx) { Diag.Ignored(dx); return p; }      // z. B. kein Windows
        }

        // ---------------------------------------------------------------------
        //  Netzlaufwerke des Benutzers nachträglich einbinden (neu in 1.6.1)
        //  Läuft das Programm als Administrator (oder als geplante Aufgabe ohne Anmeldung), kennt Windows dort die
        //  Laufwerksbuchstaben des Benutzers nicht. Dauerhaft verbundene Laufwerke stehen aber in der Registry
        //  (HKCU\Network\<Buchstabe>\RemotePath) – die verbinden wir für diese Sitzung selbst.
        // ---------------------------------------------------------------------
        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WTSQuerySessionInformation(IntPtr server, int session, int infoClass, out IntPtr buffer, out int bytes);

        [DllImport("wtsapi32.dll")]
        private static extern void WTSFreeMemory(IntPtr memory);

        /// <summary>Nur für Tests außerhalb von Windows: „Z:=\\NAS\Daten;Y:=\\SRV\offline“.</summary>
        private static string TestDrives => AppPaths.TestEnv("HPC_COPYSYNC_TEST_NETDRIVES");
        public static bool TestMode => TestDrives != null;
        private static readonly HashSet<string> testConnected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>„Z:“ aus „Z:\Ordner“, sonst null.</summary>
        public static string DriveLetter(string path)
        {
            var m = Regex.Match(Robo.NormalizePath(path ?? ""), "^[A-Za-z]:");
            return m.Success ? m.Value.ToUpperInvariant() : null;
        }

        /// <summary>Dauerhaft verbundene Netzlaufwerke des angemeldeten Benutzers (Buchstabe, \\Server\Freigabe).</summary>
        public static List<(string Letter, string Remote)> RememberedDrives()
        {
            var list = new List<(string Letter, string Remote)>();
            if (TestMode)
            {
                foreach (var part in TestDrives.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int i = part.IndexOf('=');
                    if (i > 0) list.Add((part.Substring(0, i).Trim().ToUpperInvariant(), part.Substring(i + 1).Trim()));
                }
                return list;
            }
            try
            {
                using (var key = OpenNetworkKey())
                {
                    if (key == null) return list;
                    foreach (var name in key.GetSubKeyNames())
                    {
                        if (name.Length != 1 || !char.IsLetter(name[0])) continue;
                        using (var k = key.OpenSubKey(name))
                        {
                            string remote = (k?.GetValue("RemotePath") as string ?? "").Trim().TrimEnd('\\');
                            if (remote.StartsWith(@"\\") && remote.Length > 4) list.Add((char.ToUpperInvariant(name[0]) + ":", remote));
                        }
                    }
                }
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            return list.OrderBy(d => d.Letter).ToList();
        }

        /// <summary>Davon die, die es in dieser Sitzung (noch) nicht gibt.</summary>
        public static List<(string Letter, string Remote)> MissingDrives()
        {
            var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (TestMode) lock (testConnected) have.UnionWith(testConnected);
            else
                try { foreach (var d in Environment.GetLogicalDrives()) if (d.Length >= 2) have.Add(d.Substring(0, 2)); } catch (Exception dx) { Diag.Ignored(dx); }
            return RememberedDrives().Where(d => !have.Contains(d.Letter)).ToList();
        }

        /// <summary>Laufwerk nur für diese Sitzung verbinden (nichts wird dauerhaft geändert). Rückgabe: null oder der Grund.</summary>
        public static string ConnectDrive(string letter, string remote)
        {
            if (TestMode)
            {
                System.Threading.Thread.Sleep(600);
                if (remote.IndexOf("offline", StringComparison.OrdinalIgnoreCase) >= 0) return "Server oder Freigabe nicht erreichbar.";
                lock (testConnected) testConnected.Add(letter);
                return null;
            }
            try
            {
                int rc = WNetAddConnection2(new NETRESOURCE { lpLocalName = letter, lpRemoteName = remote }, null, null, 0);      // ohne Kennwort: Windows nimmt die Anmeldung bzw. gespeicherte Anmeldedaten
                if (rc == 0) return null;
                if (rc == 85) return string.Equals(ToUnc(letter + "\\").TrimEnd('\\'), remote, StringComparison.OrdinalIgnoreCase)
                    ? null : "Der Laufwerksbuchstabe ist hier schon anders belegt.";
                if (rc == 53 || rc == 67 || rc == 51 || rc == 1203 || rc == 1231 || rc == 1232)
                    return "Server oder Freigabe nicht erreichbar.";
                if (rc == 5 || rc == 86 || rc == 1326 || rc == 1219 || rc == 2202 || rc == 1223)
                    return "Anmeldung abgelehnt – das Laufwerk braucht eigene Anmeldedaten (Extras › Mit Netzwerkfreigabe verbinden).";
                return new System.ComponentModel.Win32Exception(rc).Message + " (Code " + rc + ")";
            }
            catch (Exception ex) { return ex.Message; }
        }

        /// <summary>Registry-Zweig „Network“ des am Bildschirm angemeldeten Benutzers – auch wenn das Programm mit einem
        /// anderen Administratorkonto gestartet wurde; sonst der des eigenen Kontos.</summary>
        private static RegistryKey OpenNetworkKey()
        {
            try
            {
                string sid = InteractiveUserSid();
                if (sid != null)
                {
                    var k = Registry.Users.OpenSubKey(sid + @"\Network");
                    if (k != null) return k;
                }
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            return Registry.CurrentUser.OpenSubKey("Network");
        }

        private static string InteractiveUserSid()
        {
            string user = SessionInfo(5), domain = SessionInfo(7);          // WTSUserName, WTSDomainName
            if (string.IsNullOrEmpty(user)) return null;
            var account = string.IsNullOrEmpty(domain) ? new System.Security.Principal.NTAccount(user) : new System.Security.Principal.NTAccount(domain, user);
            return account.Translate(typeof(System.Security.Principal.SecurityIdentifier)).Value;
        }

        private static string SessionInfo(int infoClass)
        {
            if (!WTSQuerySessionInformation(IntPtr.Zero, -1 /* aktuelle Sitzung */, infoClass, out IntPtr buf, out int _) || buf == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(buf); }
            finally { WTSFreeMemory(buf); }
        }

        public static string Server(string share)
        {
            var m = Regex.Match(share ?? "", @"^\\\\([^\\/]+)");
            return m.Success ? m.Groups[1].Value : "";
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private class NETRESOURCE
        {
            public int dwScope, dwType = 1, dwDisplayType, dwUsage;   // dwType 1 = RESOURCETYPE_DISK
            public string lpLocalName, lpRemoteName, lpComment, lpProvider;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetAddConnection2(NETRESOURCE res, string password, string user, int flags);

        /// <summary>Verbindung ohne Laufwerksbuchstaben herstellen. user/password null = gespeicherte Anmeldung verwenden.</summary>
        public static int Connect(string share, string user, string password)
        {
            try { return WNetAddConnection2(new NETRESOURCE { lpRemoteName = share }, password, string.IsNullOrWhiteSpace(user) ? null : user.Trim(), 0); }
            catch (Exception) { return -1; }    // z. B. nicht unter Windows
        }

        /// <summary>Ist der Server über SMB (TCP 445) erreichbar? null = nicht feststellbar (Name nicht auflösbar o. ä.).</summary>
        public static bool? SmbReachable(string server, int timeoutMs = 3000)
        {
            if (TestMode || string.IsNullOrWhiteSpace(server)) return null;
            try
            {
                using (var c = new System.Net.Sockets.TcpClient())
                {
                    var ar = c.BeginConnect(server, 445, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) return false;
                    c.EndConnect(ar);
                    return true;
                }
            }
            catch (System.Net.Sockets.SocketException ex)
            {
                return ex.SocketErrorCode == System.Net.Sockets.SocketError.HostNotFound || ex.SocketErrorCode == System.Net.Sockets.SocketError.NoData ? (bool?)null : false;
            }
            catch (Exception dx) { Diag.Ignored(dx); return null; }
        }

        /// <summary>Fehler beim Verbinden prüfen (Port 445, belegter Laufwerksbuchstabe) und so erklären, dass klar ist, woran es liegt.</summary>
        public static string Diagnose(int code, string share, string letter)
        {
            if (code != 53 && code != 67 && code != 85 && code != 1202) return ErrorText(code);
            string server = Regex.Match(share ?? "", @"^\\\\([^\\/]+)").Groups[1].Value;
            string letterTarget = null;
            if (!string.IsNullOrEmpty(letter))
                try { string u = ToUnc(letter + "\\"); if (u.StartsWith("\\\\")) letterTarget = u.TrimEnd('\\'); } catch (Exception dx) { Diag.Ignored(dx); }
            return Explain(code, share, letter, code == 53 || code == 67 ? SmbReachable(server) : null, letterTarget);
        }

        /// <summary>Text zu <see cref="Diagnose"/> – ohne Netzwerkzugriff, damit er sich prüfen lässt.</summary>
        public static string Explain(int code, string share, string letter, bool? smbOpen, string letterTarget)
        {
            var m = Regex.Match(share ?? "", @"^\\\\([^\\/]+)[\\/]*([^\\/]*)");
            string server = m.Groups[1].Value, name = m.Groups[2].Value;
            bool storageBox = server.EndsWith(".your-storagebox.de", StringComparison.OrdinalIgnoreCase);
            var lines = new List<string>();
            if ((code == 53 || code == 67) && smbOpen == false)
            {
                lines.Add($"Der Server {server} ist über SMB (Port 445) nicht erreichbar.");
                lines.Add("");
                lines.Add("Mögliche Ursachen:");
                lines.Add(storageBox
                    ? "• SMB ist bei der Storage Box nicht eingeschaltet – in der Hetzner-Verwaltung der Storage Box „Samba-Unterstützung“ aktivieren."
                    : "• SMB ist auf dem Server oder beim Anbieter nicht eingeschaltet.");
                lines.Add("• Der Internetanschluss, der Router oder eine Firewall sperrt Port 445 – viele Anbieter lassen SMB ins Internet nicht zu.");
                if (code == 67) { lines.Add(""); lines.Add("Windows meldet dabei „Freigabe nicht gefunden“ (Fehler 67), weil es ersatzweise WebDAV versucht hat."); }
            }
            else if (code == 67)
            {
                lines.Add(smbOpen == true
                    ? $"Der Server {server} antwortet über SMB, kennt aber keine Freigabe „{name}“. Bitte den Namen der Freigabe prüfen."
                    : $"Die Freigabe „{name}“ gibt es auf dem Server {server} nicht. Bitte den Namen prüfen.");
                if (storageBox) { lines.Add(""); lines.Add("Hetzner Storage Box: Die Freigabe des Hauptkontos heißt „backup“, die eines Unterkontos wie dessen Benutzername (z. B. u12345-sub1)."); }
            }
            else lines.Add(ErrorText(code));
            if (!string.IsNullOrEmpty(letterTarget) && !string.Equals(letterTarget, (share ?? "").TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                lines.Add("");
                lines.Add(WebDav.IsDavUnc(letterTarget)
                    ? $"Laufwerk {letter} ist bereits über WebDAV verbunden ({letterTarget}). Diese Verbindung zuerst trennen oder im Profil einen anderen Buchstaben wählen."
                    : $"Laufwerk {letter} ist bereits belegt ({letterTarget}). Diese Verbindung zuerst trennen oder im Profil einen anderen Buchstaben wählen.");
            }
            return string.Join("\n", lines);
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetGetResourceInformation(NETRESOURCE res, IntPtr buffer, ref int size, out IntPtr system);

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetOpenEnum(int scope, int type, int usage, IntPtr res, out IntPtr handle);
        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetEnumResource(IntPtr handle, ref int count, IntPtr buffer, ref int size);
        [DllImport("mpr.dll")]
        private static extern int WNetCloseEnum(IntPtr handle);

        /// <summary>Bestehende Verbindungen dieser Sitzung mit ihrem Anbieter (Laufwerk kann leer sein).</summary>
        private static List<(string Local, string Remote, string Provider)> Connections()
        {
            var list = new List<(string, string, string)>();
            if (WNetOpenEnum(1, 1, 0, IntPtr.Zero, out IntPtr h) != 0) return list;      // RESOURCE_CONNECTED, RESOURCETYPE_DISK
            IntPtr buf = Marshal.AllocHGlobal(32768);
            try
            {
                int item = Marshal.SizeOf(typeof(NETRESOURCE));
                for (int round = 0; round < 64; round++)
                {
                    int count = -1, size = 32768;
                    if (WNetEnumResource(h, ref count, buf, ref size) != 0 || count <= 0) break;
                    for (int i = 0; i < count; i++)
                    {
                        var r = (NETRESOURCE)Marshal.PtrToStructure(IntPtr.Add(buf, i * item), typeof(NETRESOURCE));
                        list.Add((r.lpLocalName ?? "", (r.lpRemoteName ?? "").TrimEnd('\\'), r.lpProvider ?? ""));
                    }
                }
            }
            finally { Marshal.FreeHGlobal(buf); WNetCloseEnum(h); }
            return list;
        }

        /// <summary>Anbieter aus der Liste der Verbindungen: die Verbindung, unter der der Pfad liegt (längste Übereinstimmung).</summary>
        public static string ProviderFrom(IEnumerable<(string Local, string Remote, string Provider)> connections, string unc)
        {
            string p = (unc ?? "").TrimEnd('\\'), best = null;
            int len = -1;
            foreach (var c in connections)
            {
                if (c.Remote.Length <= len || c.Remote.Length == 0) continue;
                if (p.Equals(c.Remote, StringComparison.OrdinalIgnoreCase) || p.StartsWith(c.Remote + "\\", StringComparison.OrdinalIgnoreCase))
                { best = c.Provider; len = c.Remote.Length; }
            }
            return best;
        }

        /// <summary>Netzwerkanbieter einer Freigabe, z. B. „Microsoft Windows Network“ (SMB) oder „Web Client Network“ (WebDAV); null = unbekannt.</summary>
        public static string ProviderOf(string unc)
        {
            if (TestMode) return null;
            try
            {
                string known = ProviderFrom(Connections(), unc);
                if (!string.IsNullOrEmpty(known)) return known;
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            IntPtr buf = IntPtr.Zero;
            try
            {
                int size = 4096;
                buf = Marshal.AllocHGlobal(size);
                var res = new NETRESOURCE { dwType = 0, lpRemoteName = (unc ?? "").TrimEnd('\\') };
                int rc = WNetGetResourceInformation(res, buf, ref size, out _);
                if (rc == 234)      // ERROR_MORE_DATA
                {
                    Marshal.FreeHGlobal(buf);
                    buf = Marshal.AllocHGlobal(size);
                    rc = WNetGetResourceInformation(res, buf, ref size, out _);
                }
                if (rc != 0) return null;
                return ((NETRESOURCE)Marshal.PtrToStructure(buf, typeof(NETRESOURCE))).lpProvider;
            }
            catch (Exception dx) { Diag.Ignored(dx); return null; }      // z. B. kein Windows
            finally { if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf); }
        }

        public static string ErrorText(int code)
        {
            switch (code)
            {
                case 0: return "Verbunden.";
                case -1: return "Die Anmeldung ist nur unter Windows möglich.";
                case 5: return "Zugriff verweigert – der Benutzer hat keine Rechte auf diese Freigabe.";
                case 53: return "Der Server wurde nicht gefunden. Name und Netzwerkverbindung prüfen.";
                case 67: return "Die Freigabe gibt es auf diesem Server nicht. Namen prüfen.";
                case 85: return "Der Laufwerksbuchstabe ist schon anders belegt.";
                case 1202: return "Windows hat sich für diesen Laufwerksbuchstaben schon eine andere Freigabe gemerkt.";
                case 2401: return "Auf dieser Verbindung sind noch Dateien oder Ordner geöffnet.";
                case 86: case 1326: return "Benutzername oder Passwort ist falsch.";
                case 1219: return "Zu diesem Server besteht schon eine Verbindung mit anderen Anmeldedaten. " +
                                  "Windows erlaubt nur eine Anmeldung je Server – dieselbe verwenden oder die andere Verbindung trennen (z. B. Laufwerk trennen).";
                case 1244: case 1312: return "Anmeldung erforderlich – bitte Benutzer und Passwort angeben.";
                case 1311: return "Kein Anmeldeserver erreichbar (Domäne).";
                case 1327: case 1330: case 1331: case 1909: return "Das Konto ist gesperrt, abgelaufen oder eingeschränkt.";
                case 2202: return "Ungültiger Benutzername.";
                default: return $"Verbindung fehlgeschlagen (Windows-Fehler {code}).";
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CREDENTIAL
        {
            public int Flags, Type;
            public string TargetName, Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public int CredentialBlobSize;
            public IntPtr CredentialBlob;
            public int Persist, AttributeCount;
            public IntPtr Attributes;
            public string TargetAlias, UserName;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredWrite(ref CREDENTIAL cred, int flags);

        /// <summary>
        /// Anmeldung in der Windows-Anmeldeinformationsverwaltung speichern (wie „cmdkey /add“).
        /// Windows verwendet sie dann automatisch – auch in geplanten Aufgaben. HPC Copy&Sync speichert kein Passwort.
        /// </summary>
        public static string SaveCredential(string server, string user, string password)
        {
            IntPtr blob = IntPtr.Zero;
            try
            {
                blob = Marshal.StringToCoTaskMemUni(password ?? "");
                var c = new CREDENTIAL
                {
                    Type = 2,                    // CRED_TYPE_DOMAIN_PASSWORD
                    TargetName = server,
                    UserName = user.Trim(),
                    CredentialBlob = blob,
                    CredentialBlobSize = (password ?? "").Length * 2,
                    Persist = 2,                 // CRED_PERSIST_LOCAL_MACHINE
                    Comment = "Gespeichert von HPC Copy&Sync"
                };
                return CredWrite(ref c, 0) ? null : $"Windows-Fehler {Marshal.GetLastWin32Error()}";
            }
            catch (Exception ex) { return ex.Message; }
            finally { if (blob != IntPtr.Zero) Marshal.ZeroFreeCoTaskMemUnicode(blob); }
        }
    }

    // =========================================================================
    //  Explorer-Kontextmenü „Mit HPC CopySync kopieren …“ (neu in 1.4, nur für den aktuellen Benutzer)
    // =========================================================================
    public static class ShellMenu
    {
        public const string Text = "Mit HPC Copy&Sync kopieren …";
        private static readonly (string key, string arg)[] Keys =
        {
            (@"Software\Classes\Directory\shell\HPCCopySync", "%1"),
            (@"Software\Classes\Directory\Background\shell\HPCCopySync", "%V"),
            (@"Software\Classes\Drive\shell\HPCCopySync", "%1"),
        };

        public static string Command(string exe, string arg) => $"\"{exe}\" /quelle \"{arg}\"";

        /// <summary>Aktuell eingetragener Befehl (null = nicht eingetragen).</summary>
        public static string Installed()
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(Keys[0].key + @"\command");
                return k?.GetValue("") as string;
            }
            catch (Exception dx) { Diag.Ignored(dx); return null; }
        }

        public static bool IsInstalled => Installed() != null;

        public static bool PointsTo(string exe) =>
            string.Equals(Installed(), Command(exe, Keys[0].arg), StringComparison.OrdinalIgnoreCase);

        public static void Install(string exe)
        {
            foreach (var (key, arg) in Keys)
            {
                using var k = Registry.CurrentUser.CreateSubKey(key);
                k.SetValue("", Text.Replace("&", "&&"));      // im Kontextmenü ist „&“ sonst ein Tastenkürzel
                k.SetValue("Icon", $"\"{exe}\",0");
                using var c = k.CreateSubKey("command");
                c.SetValue("", Command(exe, arg));
            }
        }

        public static void Uninstall()
        {
            foreach (var (key, _) in Keys)
                try { Registry.CurrentUser.DeleteSubKeyTree(key, false); } catch (Exception dx) { Diag.Ignored(dx); }
            RemoveLegacy();
        }

        /// <summary>Einträge einer Version bis 1.9 (anderer Schlüsselname). true, wenn es welche gab.</summary>
        public static bool RemoveLegacy()
        {
            bool any = false;
            foreach (var (key, _) in Keys)
            {
                string old = key.Replace("HPCCopySync", "HPCTrueCopy");
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(old)) { if (k == null) continue; }
                    Registry.CurrentUser.DeleteSubKeyTree(old, false);
                    any = true;
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            }
            return any;
        }
    }
}
