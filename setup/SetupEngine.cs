using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace RobocopyUI
{
    /// <summary>Was installiert werden soll – aus dem Assistenten oder der Befehlszeile.</summary>
    internal sealed class SetupOptions
    {
        public bool AllUsers = true;
        public string Folder = "";
        public bool StartMenu = true, Desktop = true, ShellMenu = true, RetargetTasks = true;
        public bool KeepSettings = true, RemoveTasks = true;          // nur Deinstallation
    }

    /// <summary>Eine vorhandene Installation (aus dem Uninstall-Eintrag in der Registry).</summary>
    internal sealed class Installed
    {
        public bool AllUsers;
        public string Folder = "", Version = "";
        public bool Legacy;                    // Installation bis Version 1.9 (anderer Name)
        public string Exe => Path.Combine(Folder, Legacy ? SetupEngine.OldExeName : SetupEngine.ExeName);
    }

    internal static class SetupEngine
    {
        public const string AppName = "HPC CopySync";              // Ordnername (Programm, Einstellungen in %APPDATA%) und Quelle im Ereignisprotokoll
        public const string FolderName = AppName;
        public const string DisplayName = "HPC Copy&Sync";         // angezeigter Name
        // Namen bis Version 1.9 – nur noch, um eine vorhandene Installation zu übernehmen und aufzuräumen
        private static readonly string[] OldFolderNames = { "HPC TrueCopy", "HPC TrueCopySync" };
        public const string OldExeName = "HPC-TrueCopy.exe";
        private const string OldRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\HPCTrueCopy";
        private static readonly string[] OldShortcutNames = { "HPC TrueCopy.lnk", "HPC TrueCopy&Sync.lnk" };
        private const string OldTaskFolder = @"\HPC TrueCopy\";
        private const string OldEventKey = @"SYSTEM\CurrentControlSet\Services\EventLog\Application\HPC TrueCopy";
        private static readonly string[] OwnFiles = { ExeName, OldExeName, UninstallerName, ExeName + ".neu", OldExeName + ".neu", UninstallerName + ".neu" };
        public const string ExeName = "HPC-CopySync.exe";
        public const string UninstallerName = "Deinstallieren.exe";
        public const string Publisher = "Highlight PC";
        public const string RegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\HPCCopySync";
        public const string ShortcutName = "HPC Copy&Sync.lnk";
        public const string TaskFolder = @"\HPC CopySync\";
        public static readonly string Version = "2.0.1";
        public static readonly string FullVersion = "2.0.1";

        // Explorer-Kontextmenü wie in der App (Integration.cs › ShellMenu)
        private const string MenuText = "Mit HPC Copy&&Sync kopieren …";   // „&&“ = ein „&“ im Kontextmenü
        private static readonly (string key, string arg)[] MenuKeys =
        {
            (@"Software\Classes\Directory\shell\HPCCopySync", "%1"),
            (@"Software\Classes\Directory\Background\shell\HPCCopySync", "%V"),
            (@"Software\Classes\Drive\shell\HPCCopySync", "%1"),
        };

        // -----------------------------------------------------------------
        //  Umgebung
        // -----------------------------------------------------------------
        public static bool IsAdmin()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch { return false; }
        }

        public static string DefaultFolder(bool allUsers)
        {
            string over = TestEnv("HPC_SETUP_TESTROOT");     // nur für Tests außerhalb von Windows
            if (!string.IsNullOrEmpty(over)) return Path.Combine(over, allUsers ? "Programme" : "Benutzer", FolderName);
            return allUsers
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), FolderName)
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", FolderName);
        }

        /// <summary>Ordner für die Aktualisierung einer vorhandenen Installation: Trägt er noch einen früheren Namen (bis 1.9),
        /// zieht das Programm in den Nachbarordner „HPC CopySync“ um; ein selbst gewählter Ordner bleibt.</summary>
        public static string UpdateFolder(string existingFolder)
        {
            try
            {
                string f = existingFolder.TrimEnd('\\', '/');
                if (OldFolderNames.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase))
                    return Path.Combine(Path.GetDirectoryName(f) ?? "", FolderName);
            }
            catch { }
            return existingFolder;
        }

        public static bool SameFolder(string a, string b) =>
            string.Equals((a ?? "").TrimEnd('\\', '/'), (b ?? "").TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

        /// <summary>Umgebungsvariablen für Tests – nur außerhalb von Windows wirksam.</summary>
        private static string TestEnv(string name) =>
            Environment.OSVersion.Platform == PlatformID.Win32NT ? null : Environment.GetEnvironmentVariable(name);

        private static string TestRoot => TestEnv("HPC_SETUP_TESTROOT");
        internal static bool TestMode => !string.IsNullOrEmpty(TestRoot);

        private static string StartMenuDir(bool allUsers) => TestMode ? Path.Combine(TestRoot, "Startmenue") :
            Environment.GetFolderPath(allUsers ? Environment.SpecialFolder.CommonPrograms : Environment.SpecialFolder.Programs);

        private static string DesktopDir(bool allUsers) => TestMode ? Path.Combine(TestRoot, "Desktop") :
            Environment.GetFolderPath(allUsers ? Environment.SpecialFolder.CommonDesktopDirectory : Environment.SpecialFolder.DesktopDirectory);

        private static RegistryKey Hive(bool allUsers) => allUsers ? Registry.LocalMachine : Registry.CurrentUser;

        public static List<Installed> FindInstalled()
        {
            var list = new List<Installed>();
            foreach (bool all in new[] { true, false })
            {
                foreach (string key in new[] { RegKey, OldRegKey })
                    try
                    {
                        using var k = Hive(all).OpenSubKey(key);
                        if (k?.GetValue("InstallLocation") is string loc && loc.Length > 0)
                        {
                            list.Add(new Installed { AllUsers = all, Folder = loc.TrimEnd('\\'), Version = k.GetValue("DisplayVersion") as string ?? "", Legacy = key == OldRegKey });
                            break;      // je Art zählt der neue Eintrag
                        }
                    }
                    catch { }
            }
            return list;
        }

        public static long PayloadSize()
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.exe");
            return s?.Length ?? 0;
        }

        /// <summary>Anzahl der Aufgaben im Ordner „\HPC CopySync\“ der Aufgabenplanung.</summary>
        public static int CountTasks() => TaskNames().Count;

        private static List<string> TaskNames()
        {
            var names = new List<string>();
            try
            {
                var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), "/Query /FO CSV /NH")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using var p = Process.Start(psi);
                string o = p.StandardOutput.ReadToEnd();
                p.WaitForExit(30000);
                foreach (var line in o.Split('\n'))
                {
                    string l = line.Trim();
                    if (!l.StartsWith("\"" + TaskFolder, StringComparison.OrdinalIgnoreCase) && !l.StartsWith("\"" + OldTaskFolder, StringComparison.OrdinalIgnoreCase)) continue;
                    int end = l.IndexOf('"', 1);
                    if (end > 1) { string n = l.Substring(1, end - 1); if (!names.Contains(n)) names.Add(n); }
                }
            }
            catch { }
            return names;
        }

        /// <summary>Laufende Programmfenster von HPC CopySync (aus diesem Ordner oder unbekannt).</summary>
        public static List<Process> Running(string folder)
        {
            var r = new List<Process>();
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ExeName)).Concat(Process.GetProcessesByName(Path.GetFileNameWithoutExtension(OldExeName))))
            {
                try
                {
                    string f = p.MainModule?.FileName ?? "";
                    if (f.Length == 0 || f.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) r.Add(p);
                }
                catch { r.Add(p); }     // anderer Benutzer/erhöht – sicherheitshalber mitzählen
            }
            return r;
        }

        /// <summary>Bittet laufende Fenster, sich zu schließen. Erzwingt nichts – ein laufender Kopiervorgang fragt selbst nach.</summary>
        public static bool AskToClose(string folder, int waitMs = 10000)
        {
            foreach (var p in Running(folder)) { try { p.CloseMainWindow(); } catch { } }
            var until = DateTime.Now.AddMilliseconds(waitMs);
            while (DateTime.Now < until)
            {
                if (Running(folder).Count == 0) return true;
                Thread.Sleep(250);
            }
            return Running(folder).Count == 0;
        }

        // -----------------------------------------------------------------
        //  Installieren
        // -----------------------------------------------------------------
        public static List<string> Install(SetupOptions o, Action<string, double> progress)
        {
            var notes = new List<string>();
            string dir = Path.GetFullPath(o.Folder);
            string exe = Path.Combine(dir, ExeName);
            var before = FindInstalled();       // vor dem Eintragen merken: Installation an anderem Ort (andere Art oder früherer Ordnername)

            progress(L.T("Programmdateien kopieren"), 0.1);
            Directory.CreateDirectory(dir);
            CleanOld(dir);
            string tmp = exe + ".neu";
            using (var src = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.exe"))
            using (var dst = File.Create(tmp))
                src.CopyTo(dst);
            Replace(tmp, exe);
            // Deinstallationsprogramm = dieses Setup (enthält alles Nötige)
            string self = Assembly.GetExecutingAssembly().Location;
            string un = Path.Combine(dir, UninstallerName);
            if (!string.Equals(Path.GetFullPath(self), un, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(self, un + ".neu", true);
                Replace(un + ".neu", un);
            }

            progress(L.T("Verknüpfungen anlegen"), 0.35);
            RemoveShortcuts(exe);           // ältere Verknüpfungen (z. B. andere Installationsart) entfernen
            try { if (o.StartMenu) ShellLink.Create(Path.Combine(StartMenuDir(o.AllUsers), ShortcutName), exe, dir, L.T("Kopieren mit Original-Zeitstempeln")); }
            catch (Exception ex) { notes.Add(L.T("Startmenü-Verknüpfung nicht angelegt: ") + ex.Message); }
            try { if (o.Desktop) ShellLink.Create(Path.Combine(DesktopDir(o.AllUsers), ShortcutName), exe, dir, L.T("Kopieren mit Original-Zeitstempeln")); }
            catch (Exception ex) { notes.Add(L.T("Desktop-Verknüpfung nicht angelegt: ") + ex.Message); }

            progress(L.T("Explorer-Kontextmenü"), 0.5);
            try { if (o.ShellMenu) InstallShellMenu(exe); else RemoveShellMenu(null); }
            catch (Exception ex) { notes.Add(L.T("Kontextmenü: ") + ex.Message); }

            progress(L.T("In „Apps und Features“ eintragen"), 0.65);
            using (var k = Hive(o.AllUsers).CreateSubKey(RegKey))
            {
                k.SetValue("DisplayName", DisplayName);
                k.SetValue("DisplayVersion", FullVersion);
                k.SetValue("Publisher", Publisher);
                k.SetValue("DisplayIcon", exe + ",0");
                k.SetValue("InstallLocation", dir);
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                k.SetValue("UninstallString", $"\"{un}\" /deinstallieren /sprache:{L.Code}");
                k.SetValue("QuietUninstallString", $"\"{un}\" /deinstallieren /still");
                k.SetValue("SetupLanguage", L.Code);          // das Programm startet beim ersten Mal in dieser Sprache
                k.SetValue("Comments", L.T("Kopieren, Verschieben und Synchronisieren mit Original-Zeitstempeln"));
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)Math.Max(1, (new FileInfo(exe).Length + new FileInfo(un).Length) / 1024), RegistryValueKind.DWord);
            }

            // Quelle fürs Windows-Ereignisprotokoll (geplante Aufgaben, Option „Ins Ereignisprotokoll schreiben“) – braucht Administratorrechte
            if (o.AllUsers && IsAdmin())
            {
                try { RegisterEventSource(); }
                catch (Exception ex) { notes.Add(L.T("Ereignisprotokoll-Quelle nicht eingetragen: ") + ex.Message); }
            }

            // Ältere Installation an anderem Ort (z. B. „nur für mich“ → „alle Benutzer“) aufräumen
            progress(L.T("Ältere Installation prüfen"), 0.75);
            foreach (var old in before)
            {
                if (old.AllUsers && !IsAdmin()) continue;
                try
                {
                    if (!SameFolder(old.Folder, dir))
                    {
                        MoveExtras(old.Folder, dir);        // z. B. eigene Sprachpakete im Ordner „Sprachen“ neben der exe
                        RemoveFiles(old.Folder);
                    }
                    else if (old.Legacy) { try { File.Delete(Path.Combine(dir, OldExeName)); } catch { } }      // gleicher (selbst gewählter) Ordner: nur die alte Programmdatei
                    using var h = Hive(old.AllUsers);
                    if (old.Legacy) h.DeleteSubKeyTree(OldRegKey, false);
                    else if (old.AllUsers != o.AllUsers) h.DeleteSubKeyTree(RegKey, false);     // gleiche Art: der Eintrag zeigt schon auf den neuen Ordner
                }
                catch { }
            }
            if (o.AllUsers && IsAdmin() && !TestMode) { try { Registry.LocalMachine.DeleteSubKeyTree(OldEventKey, false); } catch { } }

            if (o.RetargetTasks)
            {
                progress(L.T("Geplante Aufgaben umstellen"), 0.85);
                try
                {
                    var psi = new ProcessStartInfo(exe, "/aufgaben-umstellen") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir };
                    using var p = Process.Start(psi);
                    p.WaitForExit(60000);
                    TasksRetargeted = p.HasExited ? p.ExitCode : 0;
                }
                catch { TasksRetargeted = 0; }
            }
            progress(L.T("Fertig"), 1.0);
            return notes;
        }

        public static int TasksRetargeted;

        private const string EventKey = @"SYSTEM\CurrentControlSet\Services\EventLog\Application\" + AppName;

        /// <summary>Trägt „HPC CopySync“ als Quelle im Ereignisprotokoll „Anwendung“ ein (wie EventLog.CreateEventSource).</summary>
        private static void RegisterEventSource()
        {
            if (TestMode) { File.WriteAllText(Path.Combine(TestRoot, "ereignisquelle.txt"), EventKey); return; }
            using var k = Registry.LocalMachine.CreateSubKey(EventKey);
            k.SetValue("EventMessageFile", Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "EventLogMessages.dll"), RegistryValueKind.String);
            k.SetValue("TypesSupported", 7, RegistryValueKind.DWord);
        }

        private static void RemoveEventSource()
        {
            if (TestMode) { try { File.Delete(Path.Combine(TestRoot, "ereignisquelle.txt")); } catch { } return; }
            try { Registry.LocalMachine.DeleteSubKeyTree(EventKey, false); } catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(OldEventKey, false); } catch { }
        }

        private static void Replace(string tmp, string target)
        {
            try { File.SetAttributes(tmp, FileAttributes.Normal); } catch { }
            for (int i = 0; ; i++)
            {
                try
                {
                    if (File.Exists(target))
                    {
                        try { File.SetAttributes(target, FileAttributes.Normal); } catch { }      // schreibgeschützt
                        try { File.Delete(target); }
                        catch (Exception) when (i >= 6)
                        {
                            // Datei läuft noch oder wird festgehalten (Virenscanner): beiseite schieben – das geht auch bei laufender Datei
                            string old = target + "." + DateTime.Now.Ticks.ToString("x") + ".alt";
                            File.Move(target, old);
                            try { File.Delete(old); } catch { try { MoveFileEx(old, null, 4); } catch { } }      // sonst beim nächsten Neustart
                        }
                    }
                    File.Move(tmp, target);
                    return;
                }
                catch (Exception) when (i < 20) { Thread.Sleep(300); }    // Virenscanner oder sich schließendes Programm
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern bool MoveFileEx(string existing, string target, int flags);

        private static void RemoveLegacyShellMenu()
        {
            foreach (var (key, _) in MenuKeys)
                try { Registry.CurrentUser.DeleteSubKeyTree(key.Replace("HPCCopySync", "HPCTrueCopy"), false); } catch { }
        }

        private static void InstallShellMenu(string exe)
        {
            RemoveLegacyShellMenu();
            foreach (var (key, arg) in MenuKeys)
            {
                using var k = Registry.CurrentUser.CreateSubKey(key);
                k.SetValue("", L.English ? "Copy with HPC Copy&&Sync …" : MenuText);
                k.SetValue("Icon", $"\"{exe}\",0");
                using var c = k.CreateSubKey("command");
                c.SetValue("", $"\"{exe}\" /quelle \"{arg}\"");
            }
        }

        /// <summary>Entfernt das Kontextmenü – mit exe nur, wenn es auf diese exe zeigt.</summary>
        private static void RemoveShellMenu(string exe)
        {
            RemoveLegacyShellMenu();
            foreach (var (key, _) in MenuKeys)
            {
                try
                {
                    if (exe != null)
                    {
                        using var c = Registry.CurrentUser.OpenSubKey(key + @"\command");
                        string cmd = c?.GetValue("") as string ?? "";
                        if (cmd.IndexOf(exe, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    }
                    Registry.CurrentUser.DeleteSubKeyTree(key, false);
                }
                catch { }
            }
        }

        private static void RemoveShortcuts(string exe)
        {
            foreach (bool all in new[] { true, false })
                foreach (var d in new[] { StartMenuDir(all), DesktopDir(all) })
                {
                    foreach (string name in new[] { ShortcutName }.Concat(OldShortcutNames))     // auch Verknüpfungen mit früheren Namen
                        try
                        {
                            string f = Path.Combine(d, name);
                            if (!File.Exists(f)) continue;
                            string target = ShellLink.Target(f);
                            if (target == null || string.Equals(target, exe, StringComparison.OrdinalIgnoreCase) ||
                                Path.GetFileName(target).Equals(ExeName, StringComparison.OrdinalIgnoreCase) ||
                                Path.GetFileName(target).Equals(OldExeName, StringComparison.OrdinalIgnoreCase))
                                File.Delete(f);
                        }
                        catch { }
                }
        }

        /// <summary>Beim Umzug in einen anderen Ordner: Was der Benutzer neben die exe gelegt hat, zieht mit um (nichts wird überschrieben).</summary>
        private static void MoveExtras(string from, string to)
        {
            if (!Directory.Exists(from)) return;
            var own = OwnFiles;
            foreach (var entry in Directory.GetFileSystemEntries(from))
            {
                string name = Path.GetFileName(entry);
                if (own.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                string target = Path.Combine(to, name);
                try
                {
                    if (File.Exists(target) || Directory.Exists(target)) continue;
                    if (Directory.Exists(entry)) Directory.Move(entry, target); else File.Move(entry, target);
                }
                catch { }       // bleibt dann im alten Ordner liegen
            }
        }

        /// <summary>Beiseite geschobene alte Programmdateien (*.alt) wegräumen.</summary>
        private static void CleanOld(string folder)
        {
            try { foreach (var f in Directory.GetFiles(folder, "*.exe.*.alt")) { try { File.Delete(f); } catch { } } } catch { }
        }

        private static void RemoveFiles(string folder)
        {
            if (!Directory.Exists(folder)) return;
            foreach (var f in OwnFiles)
            {
                try { File.Delete(Path.Combine(folder, f)); } catch { }
            }
            CleanOld(folder);
            try { if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder); } catch { }
        }

        // -----------------------------------------------------------------
        //  Entfernen
        // -----------------------------------------------------------------
        public static List<string> Uninstall(Installed inst, SetupOptions o, Action<string, double> progress)
        {
            var notes = new List<string>();
            string exe = inst.Exe;

            progress(L.T("Verknüpfungen entfernen"), 0.15);
            RemoveShortcuts(exe);

            progress(L.T("Explorer-Kontextmenü entfernen"), 0.3);
            RemoveShellMenu(exe);

            if (o.RemoveTasks)
            {
                progress(L.T("Geplante Aufgaben entfernen"), 0.45);
                foreach (var name in TaskNames())
                {
                    try
                    {
                        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), $"/Delete /TN \"{name}\" /F")
                        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                        using var p = Process.Start(psi);
                        p.WaitForExit(20000);
                        if (p.ExitCode != 0) notes.Add(L.T("Aufgabe nicht entfernt: ") + name);
                    }
                    catch { notes.Add(L.T("Aufgabe nicht entfernt: ") + name); }
                }
            }

            progress(L.T("Programmdateien löschen"), 0.6);
            RemoveFiles(inst.Folder);
            if (File.Exists(exe)) notes.Add(L.T("Die Datei konnte nicht gelöscht werden (noch geöffnet?): ") + exe);

            if (inst.AllUsers && IsAdmin()) RemoveEventSource();

            progress(L.T("Eintrag in „Apps und Features“ entfernen"), 0.75);
            try { using var h = Hive(inst.AllUsers); h.DeleteSubKeyTree(RegKey, false); h.DeleteSubKeyTree(OldRegKey, false); } catch (Exception ex) { notes.Add(ex.Message); }

            if (!o.KeepSettings)
            {
                progress(L.T("Einstellungen und Profile löschen"), 0.9);
                foreach (string n in new[] { AppName, OldFolderNames[0] })
                {
                    string cfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), n);
                    try { if (Directory.Exists(cfg)) Directory.Delete(cfg, true); } catch (Exception ex) { notes.Add(L.T("Einstellungen: ") + ex.Message); }
                }
            }
            progress(L.T("Fertig"), 1.0);
            return notes;
        }

        /// <summary>Löscht die temporäre Kopie des Deinstallationsprogramms, sobald es beendet ist.</summary>
        public static void DeleteSelfLater()
        {
            try
            {
                string self = Assembly.GetExecutingAssembly().Location;
                string dir = Path.GetDirectoryName(self);
                bool inProtected = Path.GetFileName(dir).StartsWith(SetupProgram.ProtectedPrefix, StringComparison.OrdinalIgnoreCase) &&
                                   string.Equals(Path.GetDirectoryName(dir), SetupProgram.WinTemp, StringComparison.OrdinalIgnoreCase);
                if (!inProtected && !self.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) return;
                // cmd.exe mit vollem Pfad und System32 als Arbeitsordner – nie aus dem Ordner, in dem diese Kopie liegt
                string sys = Environment.SystemDirectory, cmd = Path.Combine(sys, "cmd.exe");
                if (!File.Exists(cmd)) return;
                string del = $"del /f /q \"{self}\"" + (inProtected ? $" & rd /q \"{dir}\"" : "");
                Process.Start(new ProcessStartInfo(cmd, "/d /c ping 127.0.0.1 -n 3 > nul & " + del)
                { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = sys });
            }
            catch { }
        }

        /// <summary>Programm ohne Administratorrechte starten, auch wenn das Setup erhöht läuft (über den Explorer).</summary>
        /// <param name="mode">0 = normal, 1 = als Administrator, 2 = immer als Administrator (merkt sich das Programm)</param>
        public static void LaunchApp(string exe, int mode = 0)
        {
            try
            {
                if (mode > 0 && Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    var psi = new ProcessStartInfo(exe, mode == 2 ? "/immer-admin" : "") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) };
                    if (!IsAdmin()) psi.Verb = "runas";
                    Process.Start(psi);
                    return;
                }
                if (IsAdmin() && Environment.OSVersion.Platform == PlatformID.Win32NT)
                    Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{exe}\"");
                else
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
            }
            catch { }
        }
    }

    // =========================================================================
    //  Verknüpfung (.lnk) über die Windows-Shell anlegen und lesen
    // =========================================================================
    internal static class ShellLink
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class CShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, int fFlags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            void GetHotkey(out short pwHotkey);
            void SetHotkey(short wHotkey);
            void GetShowCmd(out int piShowCmd);
            void SetShowCmd(int iShowCmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
            void Resolve(IntPtr hwnd, int fFlags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        public static void Create(string lnk, string target, string workDir, string description)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(lnk));
            if (SetupEngine.TestMode) { File.WriteAllText(lnk, target); return; }      // Test außerhalb von Windows: keine Shell
            var link = (IShellLinkW)new CShellLink();
            link.SetPath(target);
            link.SetWorkingDirectory(workDir);
            link.SetDescription(description);
            link.SetIconLocation(target, 0);
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Save(lnk, true);
            Marshal.ReleaseComObject(link);
        }

        public static string Target(string lnk)
        {
            try
            {
                var link = (IShellLinkW)new CShellLink();
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Load(lnk, 0);
                var sb = new StringBuilder(1024);
                link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                Marshal.ReleaseComObject(link);
                return sb.ToString();
            }
            catch { return null; }
        }
    }
}
