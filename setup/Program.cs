using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace RobocopyUI
{
    /// <summary>
    /// HPC-CopySync-Setup.exe – Installieren, Aktualisieren und (als „Deinstallieren.exe“) Entfernen.
    ///
    ///   (ohne)                   Assistent
    ///   /still                   ohne Fenster installieren (Standard: für alle Benutzer)
    ///   /ich | /alle             nur für mich · für alle Benutzer
    ///   /ordner:"C:\…"           Zielordner (bzw. beim Entfernen: der installierte Ordner)
    ///   /startmenue- /desktop- /kontext- /aufgaben-     einzelne Teile weglassen
    ///   /deinstallieren          entfernen (mit /still ohne Rückfrage)
    ///   /einstellungen-loeschen  beim Entfernen auch %APPDATA%\HPC CopySync löschen
    ///   /aufgaben-behalten       beim Entfernen geplante Aufgaben nicht löschen
    ///
    /// Rückgabewerte: 0 ok · 1 Fehler/abgebrochen · 2 falscher Aufruf · 3 Programm läuft noch · 5 keine Administratorrechte
    /// </summary>
    internal static class SetupProgram
    {
        private sealed class Args
        {
            public bool Uninstall, Silent, Continue, WipeSettings, KeepTasks, Help;
            public bool? AllUsers, StartMenu, Desktop, Shell, Tasks;
            public string Folder;
            public int WaitPid;
            public string Error;
        }

        private static string Self => Assembly.GetExecutingAssembly().Location;

        [STAThread]
        private static int Main(string[] argv)
        {
            var a = Parse(argv);
            if (!a.Silent)
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
            }
            if (a.Error != null) return Fail(a, a.Error + "\n\n" + Usage(), 2);
            if (a.Help) { if (!a.Silent) HpcDialog.Show(null, L.T("HPC Copy&Sync Setup"), Usage(), MessageBoxIcon.Information, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1); return 0; }

            try
            {
                if (a.WaitPid > 0) { try { Process.GetProcessById(a.WaitPid).WaitForExit(15000); } catch { } }
                return a.Uninstall ? RunUninstall(a, argv) : RunInstall(a);
            }
            catch (Exception ex)
            {
                return Fail(a, L.T("Unerwarteter Fehler: ") + ex.Message, 1);
            }
        }

        // -----------------------------------------------------------------
        //  Installieren
        // -----------------------------------------------------------------
        private static int RunInstall(Args a)
        {
            var existing = SetupEngine.FindInstalled().FirstOrDefault();
            var o = new SetupOptions
            {
                AllUsers = a.AllUsers ?? existing?.AllUsers ?? true,
                StartMenu = a.StartMenu ?? true,
                Desktop = a.Desktop ?? true,
                ShellMenu = a.Shell ?? true,
                RetargetTasks = a.Tasks ?? true,
            };
            o.Folder = a.Folder ?? (existing != null && existing.AllUsers == o.AllUsers ? SetupEngine.UpdateFolder(existing.Folder) : SetupEngine.DefaultFolder(o.AllUsers));
            if (existing != null && existing.AllUsers != o.AllUsers) existing = null;   // andere Art = Neuinstallation (alte wird danach aufgeräumt)

            if (a.Silent)
            {
                if (o.AllUsers && !SetupEngine.IsAdmin()) return ElevateAndWait(InstallArgs(o) + " /still");
                if (SetupEngine.Running(o.Folder).Count > 0 && !SetupEngine.AskToClose(o.Folder)) return 3;
                if (existing != null && !SetupEngine.SameFolder(existing.Folder, o.Folder) && SetupEngine.Running(existing.Folder).Count > 0 && !SetupEngine.AskToClose(existing.Folder)) return 3;
                var notes = SetupEngine.Install(o, (t, v) => { });
                foreach (var n in notes) Trace(n);
                return 0;
            }

            while (true)
            {
                using var f = new SetupForm(false, o, existing, a.Continue);
                Application.Run(f);
                if (!f.SwitchLanguage) return f.Result;      // Sprache gewechselt: Fenster in der anderen Sprache neu aufbauen
            }
        }

        // -----------------------------------------------------------------
        //  Entfernen
        // -----------------------------------------------------------------
        private static int RunUninstall(Args a, string[] argv)
        {
            var all = SetupEngine.FindInstalled();
            Installed inst = null;
            if (a.Folder != null)
                inst = all.FirstOrDefault(i => string.Equals(Full(i.Folder), Full(a.Folder), StringComparison.OrdinalIgnoreCase));
            if (inst == null)
            {
                // Aufruf aus dem Programmordner: der eigene Ordner bestimmt die Installation
                string own = Path.GetDirectoryName(Self);
                inst = all.FirstOrDefault(i => string.Equals(Full(i.Folder), Full(own), StringComparison.OrdinalIgnoreCase)) ?? (a.Folder == null ? all.FirstOrDefault() : null);
            }
            if (inst == null)
                return Fail(a, L.T("HPC Copy&Sync ist auf diesem Computer nicht (mehr) installiert."), a.Silent ? 0 : 1);

            // Aus dem Programmordner heraus kann sich die Datei nicht selbst löschen → Kopie in %TEMP% übernimmt.
            if (!InTemp())
            {
                // Mit Administratorrechten (Installation für alle Benutzer) kommt die Kopie in einen Ordner, den nur Administratoren
                // ändern können – in %TEMP% könnte sie ein Programm ohne Administratorrechte austauschen.
                string copyDir = null;
                if (inst.AllUsers && SetupEngine.IsAdmin() && Environment.OSVersion.Platform == PlatformID.Win32NT)
                    try { copyDir = CreateProtectedDir(); } catch { copyDir = null; }
                copyDir = copyDir ?? Path.GetTempPath();
                string copy = Path.Combine(copyDir, "HPC-CopySync-Deinstallation-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
                File.Copy(Self, copy, true);
                var rest = argv.Where(x => !x.StartsWith("/ordner", StringComparison.OrdinalIgnoreCase) && !x.StartsWith("/warte", StringComparison.OrdinalIgnoreCase));
                string args = string.Join(" ", rest.Select(Quote)) + $" /ordner:{Quote(inst.Folder)} /warte:{Process.GetCurrentProcess().Id}";
                var p = Process.Start(new ProcessStartInfo(copy, args.Trim()) { UseShellExecute = false, WorkingDirectory = copyDir });
                if (!a.Silent) return 0;
                p.WaitForExit();
                return p.ExitCode;
            }

            try
            {
                var o = new SetupOptions { KeepSettings = !a.WipeSettings, RemoveTasks = !a.KeepTasks };
                if (a.Silent)
                {
                    if (inst.AllUsers && !SetupEngine.IsAdmin()) return ElevateAndWait(UninstallArgs(inst, o) + " /still", TrustedUninstaller(inst));
                    if (SetupEngine.Running(inst.Folder).Count > 0 && !SetupEngine.AskToClose(inst.Folder)) return 3;
                    foreach (var n in SetupEngine.Uninstall(inst, o, (t, v) => { })) Trace(n);
                    return 0;
                }
                using var f = new SetupForm(true, o, inst, false);
                if (a.Continue) f.AutoUninstall();
                Application.Run(f);
                return f.Result;
            }
            finally { SetupEngine.DeleteSelfLater(); }
        }

        // -----------------------------------------------------------------
        //  Administratorrechte
        // -----------------------------------------------------------------
        /// <summary>Startet das Setup erneut mit Administratorrechten. false, wenn die Anfrage abgelehnt wurde.</summary>
        public static bool Elevate(string args, string exe = null) => StartElevated(args, exe) != null;

        /// <summary>
        /// Zum Entfernen mit Administratorrechten: das Deinstallationsprogramm im Programmordner (nur von Administratoren änderbar),
        /// nicht die Kopie in %TEMP%. null, wenn es fehlt – dann startet sich das laufende Programm selbst neu.
        /// </summary>
        public static string TrustedUninstaller(Installed inst)
        {
            try
            {
                // nur, wenn es dieselbe Datei ist wie das laufende Programm (gleiche Version, gleiche Schalter)
                string p = Path.Combine(inst.Folder, SetupEngine.UninstallerName);
                if (inst.AllUsers && File.Exists(p) && File.ReadAllBytes(p).SequenceEqual(File.ReadAllBytes(Self))) return p;
            }
            catch { }
            return null;
        }

        internal const string ProtectedPrefix = "HPC-CopySync-Deinst-";
        internal static string WinTemp => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");

        /// <summary>Neuer Ordner unter Windows\Temp, auf den nur Administratoren und SYSTEM zugreifen dürfen (keine geerbten Rechte).</summary>
        private static string CreateProtectedDir()
        {
            string dir = Path.Combine(WinTemp, ProtectedPrefix + Guid.NewGuid().ToString("N").Substring(0, 12));
            var sec = new System.Security.AccessControl.DirectorySecurity();
            sec.SetAccessRuleProtection(true, false);
            var inherit = System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit;
            foreach (var sid in new[] { System.Security.Principal.WellKnownSidType.BuiltinAdministratorsSid, System.Security.Principal.WellKnownSidType.LocalSystemSid })
                sec.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(new System.Security.Principal.SecurityIdentifier(sid, null),
                    System.Security.AccessControl.FileSystemRights.FullControl, inherit, System.Security.AccessControl.PropagationFlags.None,
                    System.Security.AccessControl.AccessControlType.Allow));
            Directory.CreateDirectory(dir, sec);
            return dir;
        }

        private static Process StartElevated(string args, string exe = null)
        {
            try
            {
                exe = exe ?? Self;
                return Process.Start(new ProcessStartInfo(exe, args) { Verb = "runas", UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
            }
            catch (Win32Exception) { return null; }       // 1223 = abgelehnt
        }

        private static int ElevateAndWait(string args, string exe = null)
        {
            var p = StartElevated(args, exe);
            if (p == null) return 5;
            p.WaitForExit();
            return p.ExitCode;
        }

        public static string InstallArgs(SetupOptions o)
        {
            var sb = new StringBuilder(o.AllUsers ? "/alle" : "/ich");
            sb.Append(" /ordner:").Append(Quote(o.Folder));
            if (!o.StartMenu) sb.Append(" /startmenue-");
            if (!o.Desktop) sb.Append(" /desktop-");
            if (!o.ShellMenu) sb.Append(" /kontext-");
            if (!o.RetargetTasks) sb.Append(" /aufgaben-");
            sb.Append(" /sprache:").Append(L.Code);
            return sb.ToString();
        }

        public static string UninstallArgs(Installed inst, SetupOptions o)
        {
            var sb = new StringBuilder("/deinstallieren /ordner:").Append(Quote(inst.Folder));
            if (!o.KeepSettings) sb.Append(" /einstellungen-loeschen");
            if (!o.RemoveTasks) sb.Append(" /aufgaben-behalten");
            sb.Append(" /sprache:").Append(L.Code);
            return sb.ToString();
        }

        // -----------------------------------------------------------------
        //  Hilfsfunktionen
        // -----------------------------------------------------------------
        private static Args Parse(string[] argv)
        {
            var a = new Args();
            foreach (string raw in argv)
            {
                string s = raw.Trim();
                if (s.Length == 0) continue;
                if (s[0] == '-' && s.Length > 1 && s[1] != '-') s = "/" + s.Substring(1);
                string key = s, val = null;
                int c = s.IndexOf(':');
                if (c > 0) { key = s.Substring(0, c); val = s.Substring(c + 1).Trim().Trim('"'); }
                switch (key.ToLowerInvariant())
                {
                    case "/deinstallieren": case "/uninstall": case "/entfernen": a.Uninstall = true; break;
                    case "/still": case "/silent": case "/s": case "/quiet": a.Silent = true; break;
                    case "/alle": a.AllUsers = true; break;
                    case "/ich": a.AllUsers = false; break;
                    case "/ordner": case "/dir":
                        if (string.IsNullOrWhiteSpace(val)) a.Error = L.T("Bei /ordner fehlt der Ordner."); else a.Folder = val;
                        break;
                    case "/startmenue": a.StartMenu = true; break;
                    case "/startmenue-": a.StartMenu = false; break;
                    case "/desktop": a.Desktop = true; break;
                    case "/desktop-": a.Desktop = false; break;
                    case "/kontext": a.Shell = true; break;
                    case "/kontext-": a.Shell = false; break;
                    case "/aufgaben": a.Tasks = true; break;
                    case "/aufgaben-": a.Tasks = false; break;
                    case "/einstellungen-loeschen": a.WipeSettings = true; break;
                    case "/aufgaben-behalten": a.KeepTasks = true; break;
                    case "/weiter": a.Continue = true; break;
                    case "/sprache": case "/lang": case "/language": L.English = !string.Equals(val, "de", StringComparison.OrdinalIgnoreCase); break;
                    case "/warte": int.TryParse(val, out a.WaitPid); break;
                    case "/?": case "/h": case "/hilfe": case "/help": a.Help = true; break;
                    default: a.Error = L.F("Unbekannte Angabe: {0}", raw); break;
                }
            }
            return a;
        }

        private static string Usage() =>
            L.T("HPC-CopySync-Setup.exe [/still] [/alle | /ich] [/ordner:\"…\"]\n") +
            L.T("    [/startmenue-] [/desktop-] [/kontext-] [/aufgaben-] [/sprache:de|en]\n\n") +
            L.T("Entfernen: Deinstallieren.exe /deinstallieren [/still]\n") +
            L.T("    [/einstellungen-loeschen] [/aufgaben-behalten]\n\n") +
            L.T("Mit /still gelten die Lizenzbestimmungen als angenommen (siehe LICENSE und NOTICE).\n\n") +
            L.T("Rückgabe: 0 ok · 1 Fehler · 2 falscher Aufruf · 3 Programm läuft · 5 keine Adminrechte");

        private static int Fail(Args a, string text, int code)
        {
            if (a.Silent) Trace(text);
            else HpcDialog.Show(null, a.Uninstall ? L.T("HPC Copy&Sync entfernen") : L.T("HPC Copy&Sync Setup"), text,
                                code == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1);
            return code;
        }

        /// <summary>Hinweise im stillen Modus: %TEMP%\HPC-CopySync-Setup.log</summary>
        private static void Trace(string text)
        {
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "HPC-CopySync-Setup.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {text}\r\n"); } catch { }
        }

        private static bool InTemp()
        {
            string t = Full(Path.GetTempPath()), me = Full(Path.GetDirectoryName(Self));
            if (string.Equals(t, me, StringComparison.OrdinalIgnoreCase)) return true;
            // geschützte Kopie (siehe CreateProtectedDir)
            try { return Path.GetFileName(me).StartsWith(ProtectedPrefix, StringComparison.OrdinalIgnoreCase) && string.Equals(Full(Path.GetDirectoryName(me)), Full(WinTemp), StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        private static string Full(string p)
        {
            try { return Path.GetFullPath(p).TrimEnd('\\', '/'); } catch { return p ?? ""; }
        }

        private static string Quote(string s) => s.IndexOfAny(new[] { ' ', '\t' }) >= 0 || s.Length == 0 ? "\"" + s.Trim('"') + "\"" : s;
    }
}
