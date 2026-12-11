using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    // Warteschlange, Befehlszeile, Aufgabenplanung und Protokolle (neu in 1.3).
    public sealed partial class MainForm
    {
        /// <summary>Exitcode für Windows, wenn das Programm per Befehlszeile mit /beenden lief.</summary>
        public int ExitCode { get; private set; }

        /// <summary>
        /// Als Administrator (und in Aufgaben ohne Anmeldung) zeigt Windows die Netzlaufwerke des Benutzers nicht. Dauerhaft verbundene
        /// Laufwerke werden deshalb für diese Sitzung eingebunden – im Hintergrund, damit ein nicht erreichbarer Server nichts blockiert.
        /// </summary>
        /// <param name="only">nur diese Buchstaben („Z:“) – null = alle</param>
        /// <param name="manual">über das Menü aufgerufen: auch melden, wenn nichts zu tun ist</param>
        private async Task ConnectNetDrives(ICollection<string> only, bool manual)
        {
            if (connectingDrives) return;
            connectingDrives = true;
            try
            {
                List<(string Letter, string Remote)> known, missing;
                try
                {
                    known = await Task.Run(() => NetShare.RememberedDrives());
                    missing = await Task.Run(() => NetShare.MissingDrives());
                }
                catch (Exception dx) { Diag.Ignored(dx); return; }
                if (only != null) missing = missing.Where(m => only.Contains(m.Letter)).ToList();
                if (missing.Count == 0)
                {
                    if (only != null) return;
                    if (known.Count == 0)
                        Log(">>> Läuft als Administrator – Keine gespeicherten Netzlaufwerke gefunden. Windows zeigt hier nur dauerhaft verbundene Laufwerke; sonst den UNC-Pfad verwenden (\\\\Server\\Freigabe\\Ordner).");
                    else if (manual) Log(">>> Netzlaufwerke: alle gespeicherten Laufwerke sind verbunden (" + string.Join(", ", known.Select(k => k.Letter)) + ").");
                    if (manual) SetStatus(known.Count == 0 ? "Keine gespeicherten Netzlaufwerke gefunden." : "Alle Netzlaufwerke sind verbunden.", known.Count == 0 ? Theme.Warning : Theme.Success);
                    return;
                }
                Log(only == null ? ">>> Läuft als Administrator – Netzlaufwerke des Benutzers werden eingebunden: " + string.Join(", ", missing.Select(m => m.Letter))
                                 : ">>> Netzlaufwerke, die es in dieser Sitzung noch nicht gibt, werden eingebunden: " + string.Join(", ", missing.Select(m => m.Letter)));
                int ok = 0;
                foreach (var m in missing)
                {
                    string err = await Task.Run(() => NetShare.ConnectDrive(m.Letter, m.Remote));
                    if (err == null) { ok++; Log($">>> Netzlaufwerk {m.Letter} eingebunden ({m.Remote})"); }
                    else Log($">>> Netzlaufwerk {m.Letter} nicht eingebunden ({m.Remote}) – {err} Stattdessen den UNC-Pfad verwenden.");
                }
                if (!cliMode && !busy)
                    SetStatus(ok == missing.Count ? $"Netzlaufwerke eingebunden: {string.Join(", ", missing.Select(m => m.Letter))}"
                                                  : $"Netzlaufwerke: {ok} von {missing.Count} eingebunden – Einzelheiten in der Ausgabe.",
                              ok == missing.Count ? Theme.Success : Theme.Warning);
            }
            finally { connectingDrives = false; }
        }
        private bool connectingDrives;

        private sealed class Job
        {
            public string Name, File, LoadError;
            public Settings Settings;
        }

        private static Job LoadJob(string file)
        {
            var j = new Job { File = file, Name = Path.GetFileNameWithoutExtension(file) };
            try
            {
                if (!System.IO.File.Exists(file)) j.LoadError = "Profil nicht gefunden: " + file;
                else j.Settings = Settings.Load(file);
            }
            catch (Exception ex) { j.LoadError = "Profil nicht lesbar: " + ex.Message; }
            return j;
        }

        private static string ModeName(string mode) => Robo.ModeName(mode);

        private static string SafeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Trim().Trim('.');
            return name.Length == 0 ? "Auftrag" : name;
        }

        /// <summary>Vorschlag für einen Namen: „Fotos → Backup“.</summary>
        private static string DefaultJobName(Settings s)
        {
            string Leaf(string p)
            {
                p = Robo.NormalizePath(p).TrimEnd('\\', Robo.Sep);
                int i = Math.Max(p.LastIndexOf('\\'), p.LastIndexOf(Robo.Sep));
                string l = i >= 0 ? p.Substring(i + 1) : p;
                return l.Replace(":", "");
            }
            string a = Leaf(s.Source), b = Leaf(s.Destination);
            string n = a.Length > 0 && b.Length > 0 && a != b ? a + " nach " + b : a.Length > 0 ? a : "Auftrag";
            return SafeFileName(n);
        }

        // =====================================================================
        //  Aufträge nacheinander ausführen (Warteschlange und Befehlszeile)
        // =====================================================================
        private sealed class JobsResult
        {
            public int Worst = 16;
            public string Status = "";
            public Color Color = Theme.Success;
            public TimeSpan Duration;
            public Settings Last;
        }

        private async Task<JobsResult> RunJobs(List<Job> jobs, bool dryRun, bool stopOnError, bool unattended)
        {
            var res = new JobsResult();
            var results = new List<(Job job, int exit, string status, TimeSpan dur)>();
            bool multi = jobs.Count > 1, userStop = false, halted = false;
            var t0 = DateTime.Now;
            queueRunning = true;
            try
            {
                if (multi)
                {
                    Log();
                    Log(new string('#', 90));
                    Log($"{DateTime.Now:dd.MM.yyyy HH:mm:ss}   {queueNoun} mit {jobs.Count} Aufträgen{(dryRun ? "   –   TESTLAUF: es wird nichts verändert" : "")}");
                    Log(new string('#', 90));
                }
                for (int i = 0; i < jobs.Count; i++)
                {
                    var j = jobs[i];
                    jobLabel = multi ? $"Auftrag {i + 1} von {jobs.Count}" : null;
                    if (multi) { Log(); Log($">>> Auftrag {i + 1} von {jobs.Count}: {j.Name}"); }
                    string err = j.LoadError;
                    if (err == null) { var chk = await CheckPathsAsync(j.Settings, !unattended); err = chk.error; }
                    int exit; string status; TimeSpan dur = TimeSpan.Zero;
                    if (err != null)
                    {
                        string first = err.Split('\n')[0].TrimEnd(':');
                        Log(">>> Fehler: " + (multi ? "" : j.Name + " – ") + err.Replace("\n", " "));
                        exit = 16; status = "Nicht gestartet – " + first;
                        RecordNotStarted(j.Name, j.Settings, err);
                        if (!multi) ShowNotStarted(j.Name, err);
                    }
                    else
                    {
                        if (j.File != null) ApplySettings(j.Settings);     // zeigt den laufenden Auftrag im Formular
                        currentJobName = j.File != null ? j.Name : "";
                        var o = await ExecuteRun(j.Settings, dryRun);
                        currentJobName = "";
                        exit = o.ExitCode; status = o.Status; dur = o.Duration;
                        userStop = o.Stopped;
                        res.Last = j.Settings;
                        if (!multi) { res.Color = o.Color; res.Status = o.Status; }
                    }
                    results.Add((j, exit, status, dur));
                    if (userStop) break;
                    if (stopOnError && exit >= 8 && i < jobs.Count - 1)
                    {
                        halted = true;
                        Log($">>> {queueNoun} angehalten – ein Auftrag endete mit Fehlern (Option „Bei Fehler anhalten“).");
                        break;
                    }
                }
            }
            finally { queueRunning = false; jobLabel = null; }

            res.Worst = results.Count == 0 ? 16 : results.Max(r => r.exit);
            if (userStop && res.Worst < 8) res.Worst = 8;
            res.Duration = DateTime.Now - t0;
            if (!dryRun) await AutoReport();
            if (multi) ShowQueueResult(jobs, results, userStop, halted, res);
            else if (results.Count == 1 && results[0].exit == 16 && res.Last == null) { res.Status = results[0].status; res.Color = Theme.Error; }
            return res;
        }

        private void ShowNotStarted(string name, string err)
        {
            runPanel.SetResult("Nicht gestartet", Theme.Error,
                new[] { new Stat("Auftrag", name, "", Theme.Heading), new Stat("Fehler", "1", "siehe Ausgabe", Theme.Error) },
                err.Replace("\n", " "));
            SetStatus("Nicht gestartet – " + err.Split('\n')[0], Theme.Error);
        }

        private void ShowQueueResult(List<Job> jobs, List<(Job job, int exit, string status, TimeSpan dur)> results,
                                     bool userStop, bool halted, JobsResult res)
        {
            int ok = results.Count(r => r.exit < 8), bad = results.Count - ok, skipped = jobs.Count - results.Count;
            Log();
            Log($">>> {queueNoun} {(userStop ? "abgebrochen" : halted ? "angehalten" : "fertig")}: {ok} von {jobs.Count} Aufträgen erfolgreich  ·  Dauer {Fmt.Duration(res.Duration)}");
            int w = Math.Min(28, Math.Max(8, jobs.Max(j => j.Name.Length)));
            foreach (var r in results)
                Log($"    {(r.exit < 8 ? "OK    " : "FEHLER")}  {r.job.Name.PadRight(w)}  Code {r.exit,-3}  {(r.dur > TimeSpan.Zero ? Fmt.Duration(r.dur) : "–"),-11}  {r.status}");
            foreach (var j in jobs.Skip(results.Count))
                Log($"    AUSGELASSEN  {j.Name}");

            string title; Color color;
            if (userStop) { title = $"{queueNoun} abgebrochen"; color = Theme.Warning; }
            else if (halted) { title = $"{queueNoun} angehalten – Auftrag mit Fehlern"; color = Theme.Error; }
            else if (bad > 0) { title = $"{queueNoun} fertig – {Pl(bad, "Auftrag", "Aufträge")} mit Fehlern"; color = Theme.Error; }
            else { title = jobs.Count == 1 ? "Fertig – erfolgreich" : $"{queueNoun} fertig – alle {jobs.Count} Aufträge erfolgreich"; color = Theme.Success; }

            var stats = new List<Stat>
            {
                new Stat("Aufträge", jobs.Count.ToString("N0"), $"{results.Count:N0} ausgeführt", Theme.Heading),
                new Stat("Erfolgreich", ok.ToString("N0"), ok == jobs.Count ? "alle Aufträge" : "", ok == jobs.Count ? Theme.Success : Theme.Heading),
                new Stat("Mit Fehlern", bad.ToString("N0"), bad > 0 ? "siehe Ausgabe" : "keine", bad > 0 ? Theme.Error : Theme.Heading),
                new Stat("Ausgelassen", skipped.ToString("N0"), skipped > 0 ? (userStop ? "abgebrochen" : "angehalten") : "keine", skipped > 0 ? Theme.Warning : Theme.Heading),
                new Stat("Dauer", Fmt.Duration(res.Duration), "insgesamt", Theme.Heading)
            };
            string detail = string.Join("  ·  ", results.Select(r => r.job.Name + (r.exit < 8 ? " ✓" : " – Fehler")));
            runPanel.SetResult(title, color, stats, detail);
            res.Status = title + ".";
            res.Color = color;
            SetStatus(res.Status, color);
        }

        // =====================================================================
        //  Warteschlange (Dialog)
        // =====================================================================
        private async void ShowQueue()
        {
            if (busy || queueRunning || preparing) return;
            var q = QueueFile.Load(QueuePath);
            QueueDialog.Choice action;
            using (var dlg = new QueueDialog(q, ProfileDir, AddCurrentAsProfile))
            {
                var r = dlg.ShowDialog(this);
                q.Profiles = dlg.Profiles.ToList();
                q.StopOnError = dlg.StopOnError;
                try { q.Save(QueuePath); } catch (Exception dx) { Diag.Ignored(dx); }
                if (r != DialogResult.OK) return;
                action = dlg.Action;
            }
            if (action == QueueDialog.Choice.Schedule) { PlanAndShow(q.Profiles, q.StopOnError); return; }

            bool dry = action == QueueDialog.Choice.DryRun;
            var jobs = q.Profiles.Select(LoadJob).ToList();
            if (!dry)
            {
                var risky = jobs.Where(j => j.Settings != null && (j.Settings.Mode != "Copy" || Robo.PurgesDestination(j.Settings) || Robo.DeletesSource(j.Settings)))
                                .Select(j => $"• {j.Name}: {ModeName(j.Settings.Mode)} – {(Robo.PurgesDestination(j.Settings) ? (j.Settings.Versioning ? "löscht im Ziel (vorher in Versionen gesichert)" : "löscht im Ziel") : "löscht in der Quelle")}").ToList();
                string text = $"Die Warteschlange mit {jobs.Count} Aufträgen jetzt ausführen?" +
                              (risky.Count > 0 ? "\n\nAchtung:\n" + string.Join("\n", risky) + "\n\nTipp: Vorher „Testlauf“ in der Warteschlange." : "");
                if (Msg(text, risky.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question, MessageBoxButtons.YesNo,
                        risky.Count > 0 ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;
            }
            var before = ReadUi();
            BeginRunSet();
            var res = await RunJobs(jobs, dry, q.StopOnError, false);
            ApplySettings(before);
            AfterRun(res.Last ?? before, dry, res.Status, res.Color, res.Duration, false);
        }

        private string AddCurrentAsProfile()
        {
            var s = ReadUi();
            if (s.Source.Length == 0 || s.Destination.Length == 0) { Msg("Bitte zuerst im Hauptfenster Quelle und Ziel angeben.", MessageBoxIcon.Warning); return null; }
            Directory.CreateDirectory(ProfileDir);
            using var dlg = new SaveFileDialog
            {
                Title = "Aktuelle Einstellungen als Profil speichern", Filter = "Copy&Sync-Profil (*.json)|*.json",
                FileName = DefaultJobName(s) + ".json", InitialDirectory = ProfileDir
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return null;
            try { s.Save(dlg.FileName); return dlg.FileName; }
            catch (Exception ex) { Msg("Profil konnte nicht gespeichert werden:\n" + ex.Message, MessageBoxIcon.Error); return null; }
        }

        // =====================================================================
        //  Befehlszeile:  HPC-CopySync.exe Profil.json /start /beenden
        // =====================================================================
        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!cli.Start && !rebuilt && prefs.AutoNetDrives && (Robo.IsAdmin() || NetShare.TestMode)) _ = ConnectNetDrives(null, false);
            if (!cli.Start && !rebuilt) _ = ConnectAutoProfiles();
            if (!cli.Any && prefs.OutputFloating) DetachOutput(null);
            if (rebuilt) return;
            if (!cli.Any) { CheckTasksOnStart(); _ = CheckForUpdate(false); return; }

            FlushOutput();
            int from = outDropped + outLines.Count;
            foreach (var er in cli.Errors) Log(">>> Fehler in der Befehlszeile: " + er);
            var jobs = cli.Profiles.Select(LoadJob).ToList();

            if (!cli.Start)
            {
                // Nur öffnen: erstes Profil laden, bei mehreren die Warteschlange zeigen
                if (cli.Errors.Count > 0) Msg(string.Join("\n", cli.Errors) + "\n\n" + CliOptions.Usage, MessageBoxIcon.Warning, heading: "Befehlszeile");
                if (jobs.Count == 1)
                {
                    if (jobs[0].LoadError != null) Msg(jobs[0].LoadError, MessageBoxIcon.Warning);
                    else if (cli.Restart)
                    {
                        ApplySettings(jobs[0].Settings);
                        try { File.Delete(jobs[0].File); } catch (Exception dx) { Diag.Ignored(dx); }
                        SetStatus("Als Administrator neu gestartet – Einstellungen übernommen. Starten (F5) oder Testlauf (F6).", Theme.Success);
                        Log(">>> Als Administrator neu gestartet. Bereits kopierte Dateien überspringt robocopy beim nächsten Lauf.");
                    }
                    else { ApplySettings(jobs[0].Settings); SetStatus("Profil geladen: " + jobs[0].File, Theme.Success); }
                }
                else if (jobs.Count > 1)
                {
                    var q = QueueFile.Load(QueuePath);
                    q.Profiles = cli.Profiles.ToList();
                    q.StopOnError = cli.StopOnError;
                    try { q.Save(QueuePath); } catch (Exception dx) { Diag.Ignored(dx); }
                    ShowQueue();
                }
                if (jobs.Count == 0) ApplyCliPaths();
                if (cli.Watch && cli.Errors.Count == 0 && jobs.Count <= 1 && (jobs.Count == 0 || jobs[0].LoadError == null))
                {
                    cliMode = true;                 // ohne Bediener: keine Rückfragen, die Löschbremse bricht ab
                    StartWatch(ReadUi(), true);
                }
                return;
            }

            cliMode = true;
            BeginRunSet();
            if (jobs.Count == 0) ApplyCliPaths();
            var started = DateTime.Now;
            // Geplante Aufgabe (ab 1.6): Optionen aus „<Name>.aufgabe.json“ – Warten, Wiederholen, Befehle, Meldungen …
            if (cli.TaskName != null && !string.IsNullOrEmpty(cli.Seal) && cli.Errors.Count == 0)
            {
                // Aufgabe mit höchsten Rechten: Profil und Optionen müssen noch so sein wie beim Planen
                string now = null;
                try { now = TaskOptions.SealOnDisk(TaskProfileDir, cli.TaskName, cli.Profiles); } catch (Exception dx) { Diag.Ignored(dx); }
                if (!string.Equals(now, cli.Seal, StringComparison.OrdinalIgnoreCase))
                {
                    string why = "Sicherheitsprüfung: Das Profil oder die Optionen dieser Aufgabe wurden nach dem Planen verändert. Die Aufgabe läuft mit höchsten Rechten und startet deshalb nicht. Bitte unter Ausführen › Geplante Aufgaben › Bearbeiten prüfen und neu speichern.";
                    cli.Errors.Add(why);
                    Log(">>> " + why);
                }
            }
            task = cli.TaskName != null && cli.Errors.Count == 0 ? TaskOptions.Load(TaskProfileDir, cli.TaskName) : null;
            // Auslöser „Laufwerk angesteckt“: Windows meldet jedes eingehängte Laufwerk. Ist das gesuchte nicht dabei, still beenden.
            if (task != null && task.Spec.Kind == "Drive")
            {
                var need = jobs.Where(j => j.Settings != null).ToList();
                bool there = await Task.Run(() => need.All(j => DriveReady(j.Settings.Source, true) && DriveReady(j.Settings.Destination, false)));
                if (!there)
                {
                    Log(">>> Auslöser „Laufwerk angesteckt“: Das Laufwerk aus Quelle oder Ziel ist nicht angeschlossen – nichts zu tun.");
                    ExitCode = 0;
                    FlushOutput();
                    if (cli.Exit || closeWhenDone) BeginInvoke(new Action(Close));
                    return;
                }
            }
            JobsResult res;
            if (cli.Errors.Count > 0)
            {
                res = new JobsResult { Worst = 16, Status = "Nicht gestartet – Fehler in der Befehlszeile.", Color = Theme.Error };
                ShowNotStarted("Befehlszeile", string.Join("\n", cli.Errors));
            }
            else
            {
                if (jobs.Count == 0) jobs.Add(new Job { Name = "Letzte Einstellungen", Settings = ReadUi() });
                // Braucht ein Auftrag ein Netzlaufwerk (Z:), das es in dieser Sitzung nicht gibt (Aufgabe ohne Anmeldung, höchste Rechte)? Dann einbinden.
                var letters = jobs.Where(j => j.Settings != null).SelectMany(j => new[] { j.Settings.Source, j.Settings.Destination })
                                  .Select(NetShare.DriveLetter).Where(l => l != null).Distinct().ToList();
                if (letters.Count > 0) await ConnectNetDrives(letters, false);
                res = task != null ? await RunTask(task, jobs) : await RunJobs(jobs, cli.DryRun, cli.StopOnError, true);
            }
            ExitCode = res.Worst;
            Log($">>> Exitcode für Windows: {ExitCode}");
            FlushOutput();
            string logName = jobs.Count == 1 ? jobs[0].Name : jobs.Count == 0 && cli.Errors.Count > 0 ? "Befehlszeile" : "Warteschlange";
            bool stay = false;
            if (task != null) stay = await FinishTask(task, res, logName, from, started);
            else
            {
                WriteRunLog(logName, from, started);
                if (res.Last != null) AfterRun(res.Last, cli.DryRun, res.Status, res.Color, res.Duration, true);
            }
            if (cli.Watch && !closeWhenDone && res.Last != null && StartWatch(res.Last, false)) return;      // geöffnet bleiben und überwachen
            if ((cli.Exit && !stay) || closeWhenDone) BeginInvoke(new Action(Close));
        }

        /// <summary>Ist der Ordner (Quelle) bzw. wenigstens sein Laufwerk (Ziel) erreichbar?</summary>
        private static bool DriveReady(string path, bool mustExist)
        {
            try
            {
                string p = Robo.NormalizePath(path);
                if (p.Length == 0) return false;
                if (mustExist) return Directory.Exists(p);
                if (Directory.Exists(p)) return true;
                string root = Path.GetPathRoot(p);
                return !string.IsNullOrEmpty(root) && Directory.Exists(root);
            }
            catch (Exception dx) { Diag.Ignored(dx); return false; }
        }

        /// <summary>
        /// Protokoll eines Befehlszeilen-Laufs schreiben (Standard: %APPDATA%\HPC CopySync\Protokolle). Geplante Aufgaben (ab 1.6)
        /// bekommen einen eigenen Unterordner – dort gilt die Aufbewahrung der Aufgabe statt der festen 90 Tage.
        /// </summary>
        private string WriteRunLog(string name, int fromLine, DateTime started, string taskName = null)
        {
            try
            {
                string path = cli.LogFile;
                if (string.IsNullOrWhiteSpace(path))
                {
                    string dir = taskName != null ? TaskLogDir(taskName) : LogDir;
                    Directory.CreateDirectory(dir);
                    path = Path.Combine(dir, $"{started:yyyy-MM-dd_HH-mm-ss}_{SafeFileName(name)}.log");
                    if (taskName == null)
                        foreach (var old in new DirectoryInfo(LogDir).GetFiles("*.log").Where(f => f.LastWriteTime < DateTime.Now.AddDays(-90)))
                            try { old.Delete(); } catch (Exception dx) { Diag.Ignored(dx); }
                }
                else Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                var sb = new StringBuilder();
                sb.AppendLine($"{AppName} {AppVer} – Protokoll vom {started:dd.MM.yyyy HH:mm:ss}");
                sb.AppendLine("Aufruf: " + string.Join(" ", Environment.GetCommandLineArgs().Skip(1).Select(Robo.Quote)));
                sb.AppendLine("Benutzer: " + Environment.UserName + "   ·   Computer: " + Environment.MachineName);
                FlushOutput();
                foreach (var l in outLines.Skip(Math.Max(0, fromLine - outDropped))) sb.AppendLine(l.text);
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                Log("Protokoll gespeichert: " + path);
                FlushOutput();
                return path;
            }
            catch (Exception ex) { Log(">>> Protokoll konnte nicht gespeichert werden: " + ex.Message); return null; }
        }

        private void OpenLogFolder()
        {
            try { Directory.CreateDirectory(LogDir); Process.Start(Robo.WinExe("explorer.exe"), Robo.Quote(LogDir)); }
            catch (Exception ex) { Msg("Der Ordner konnte nicht geöffnet werden:\n" + ex.Message, MessageBoxIcon.Warning); }
        }

        // =====================================================================
        //  Hinweis auf neue Versionen (Einstellungen › Start, Hilfe › Nach neuer Version suchen)
        // =====================================================================
        private bool updateRunning;

        /// <summary>
        /// manual = über das Menü: Ergebnis immer zeigen, auch „aktuell“ und Fehler.
        /// Automatisch (beim Start, höchstens einmal pro Woche): nur melden, wenn es eine neue Version gibt –
        /// und für jede Version nur einmal fragen; Fehler landen still im Diagnoseprotokoll.
        /// </summary>
        private async Task CheckForUpdate(bool manual)
        {
            if (updateRunning) return;
            if (!manual && (!prefs.UpdateCheck || !UpdateCheck.Due(prefs.UpdateLastCheck, DateTime.UtcNow))) return;
            updateRunning = true;
            try
            {
                if (manual) SetStatus("Suche nach einer neuen Version …");
                ReleaseInfo r = null;
                string error = null;
                try { r = await UpdateCheck.FetchAsync(AppVer); }
                catch (Exception ex) { error = ex.Message; Diag.Ignored(ex, "Update-Prüfung"); }
                if (error == null)
                {
                    prefs.UpdateLastCheck = DateTime.UtcNow.Ticks;
                    try { prefs.Save(); } catch (Exception dx) { Diag.Ignored(dx); }
                }
                if (IsDisposed) return;
                if (error != null || r == null)
                {
                    if (manual)
                    {
                        SetStatus("Suche nach einer neuen Version nicht möglich.", Theme.Warning);
                        Msg("Die Suche nach einer neuen Version war nicht möglich." + (error != null ? "\n\n" + error : "") +
                            "\n\nDie aktuelle Version gibt es auch auf www.highlight-pc.de/copy-sync.", MessageBoxIcon.Warning);
                    }
                    return;
                }
                if (!UpdateCheck.IsNewer(r.Version, AppVer))
                {
                    if (manual)
                    {
                        SetStatus($"Sie verwenden die aktuelle Version ({AppVer}).", Theme.Success);
                        Msg($"Sie verwenden die aktuelle Version ({AppVer}).", MessageBoxIcon.Information);
                    }
                    return;
                }
                Log($">>> Neue Version {r.Version} verfügbar (installiert: {AppVer}) – Hilfe › Nach neuer Version suchen.");
                SetStatus($"Neue Version {r.Version} verfügbar – Hilfe › Nach neuer Version suchen.", Theme.Success);
                if (!manual && string.Equals(prefs.UpdateNotified, r.Version, StringComparison.Ordinal)) return;
                prefs.UpdateNotified = r.Version;
                try { prefs.Save(); } catch (Exception dx) { Diag.Ignored(dx); }
                if (busy && !manual) return;      // während eines Laufs nicht stören – Ausgabe und Statuszeile zeigen es
                if (Msg($"Version {r.Version} von HPC Copy&Sync ist erschienen (installiert: {AppVer}).\n\nDownload-Seite jetzt öffnen?",
                        MessageBoxIcon.Information, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button1, "Neue Version") == DialogResult.Yes)
                {
                    try { Process.Start(r.Url); }
                    catch (Exception ex) { Msg("Die Seite konnte nicht geöffnet werden:\n" + ex.Message + "\n\n" + r.Url, MessageBoxIcon.Warning); }
                }
            }
            finally { updateRunning = false; }
        }

        /// <summary>Diagnoseprotokoll im Explorer zeigen – für den Support (Hilfe › Diagnoseprotokoll öffnen).</summary>
        private void OpenDiagnostics()
        {
            string f = Diag.File;
            try
            {
                if (!File.Exists(f))
                {
                    Msg("Das Diagnoseprotokoll ist leer – bisher ist kein Fehler aufgetreten.\n\nEs liegt dann hier:\n" + f, MessageBoxIcon.Information);
                    return;
                }
                Process.Start(Robo.WinExe("explorer.exe"), "/select," + Robo.Quote(f));
            }
            catch (Exception ex) { Msg("Der Ordner konnte nicht geöffnet werden:\n" + ex.Message, MessageBoxIcon.Warning); }
        }

        private void ShowCliHelp() => Msg(
$@"HPC Copy&Sync lässt sich auch ohne Klicks starten – z. B. aus einer Verknüpfung, einem Skript oder der Windows-Aufgabenplanung.

AUFRUF

HPC-CopySync.exe  Profil.json  /start  /beenden

• Profil.json – ein gespeichertes Profil (Datei › Profil speichern unter …). Mehrere Profile laufen nacheinander.
• /start – sofort starten, ohne Rückfragen
• /testlauf – nur anzeigen, was passieren würde
• /beenden – nach dem Lauf schließen, der Exitcode geht an Windows
• /minimiert – Fenster minimiert starten
• /stopp-bei-fehler – Warteschlange beim ersten Fehler anhalten
• /protokoll:Datei – Ausgabe in diese Datei schreiben
• /quelle:Ordner, /ziel:Ordner – Quelle bzw. Ziel vorgeben (so startet auch das Explorer-Kontextmenü)

Ohne /start wird das Profil nur geladen. Ist im Profil ein automatischer Bericht eingestellt (Optionen › Protokoll › Bericht), entsteht er auch bei /start – ideal für geplante Sicherungen.

EXPLORER

Extras › Im Explorer-Kontextmenü anzeigen trägt „Mit HPC Copy&Sync kopieren …“ ein. Ein Rechtsklick auf einen Ordner öffnet HPC Copy&Sync mit diesem Ordner als Quelle. Unter Windows 11 steht der Eintrag unter „Weitere Optionen anzeigen“.

INSTALLATION

HPC-CopySync-Setup.exe /still – ohne Fenster installieren (für alle Benutzer). Weitere Angaben: /ich, /ordner:""…"", /desktop-, /kontext-. Entfernen: Deinstallieren.exe /deinstallieren /still

EXITCODE

• 0–7 – erfolgreich (wie bei robocopy)
• 8 – Fehler, Abbruch oder Prüfung mit Abweichungen
• 16 – nicht gestartet (Profil fehlt, Quelle nicht erreichbar)

AUFGABENPLANUNG

Ausführen › Aufgabe planen (Strg+P) legt die Aufgabe für Sie an. Ausführen › Geplante Aufgaben (Strg+G) zeigt Zeitplan, nächsten Lauf, Ergebnis und Dauer – dort lassen sich Aufgaben bearbeiten, pausieren, duplizieren, sofort starten oder beenden; „Verlauf“ listet jeden Lauf mit Protokoll und Bericht.

• Zeitplan – täglich oder alle N Tage, an Wochentagen (auch alle N Wochen), monatlich am Tag X oder am letzten Tag, monatlich z. B. am ersten Montag, einmalig, bei der Anmeldung oder beim Systemstart. Mehrere Uhrzeiten mit Komma, Wiederholung alle N Minuten/Stunden, gültig von/bis.
• Bedingungen – verpasste Läufe nachholen, Akkubetrieb, aufwecken, nur mit Netzwerk, auf Quelle und Ziel warten, Mindest-Speicherplatz im Ziel.
• Ausführung – auch ohne Anmeldung (das Kennwort verwahrt Windows), höchste Rechte, Zeitlimit, bei Fehler wiederholen.
• Vor und nach dem Lauf – eigene Befehle (z. B. einen Dienst anhalten und wieder starten), danach herunterfahren, Energie sparen, sperren oder abmelden, alte Protokolle aufräumen.
• Meldungen – Windows-Benachrichtigung, Eintrag im Ereignisprotokoll, Warnung beim Programmstart, wenn eine Aufgabe fehlschlug oder länger nicht lief.

Die Optionen einer Aufgabe liegen neben ihrem Profil (Name.aufgabe.json), der Verlauf in Name.verlauf.json. Protokolle geplanter Läufe:
{LogDir}\<Name der Aufgabe>

Tipp: In geplanten Aufgaben sind Netzlaufwerke (Z:) oft nicht verbunden – im Profil besser den UNC-Pfad verwenden. Verlangt das NAS ein Passwort, die Anmeldung einmal mit „Anmeldung in Windows speichern“ verbinden.",
            heading: "Befehlszeile und Aufgabenplanung");
    }
}
