using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    // Geplante Aufgaben (ab 1.6): anlegen, bearbeiten und der Ablauf eines geplanten Laufs.
    public sealed partial class MainForm
    {
        private TaskOptions task;            // Optionen des laufenden geplanten Laufs (/aufgabe:Name)
        private string editingTask;          // das Profil dieser Aufgabe wurde ins Hauptfenster geladen
        private string lastAutoReport;       // zuletzt automatisch gespeicherter Bericht
        private bool limitHit;               // Zeitlimit der Aufgabe erreicht
        private int taskAttempts = 1;

        /// <summary>Länge einer „Minute“ für Wartezeiten – für Tests verkürzbar (HPC_COPYSYNC_TEST_MINUTE in Millisekunden).</summary>
        private static readonly TimeSpan TaskMinute =
            int.TryParse(AppPaths.TestEnv("HPC_COPYSYNC_TEST_MINUTE"), out int ms) && ms > 0
                ? TimeSpan.FromMilliseconds(ms) : TimeSpan.FromMinutes(1);

        /// <summary>Kann der Lauf etwas anzeigen? Ohne Anmeldung (Sitzung 0) gibt es weder Meldungen noch Rückfragen.</summary>
        private static bool Interactive => !ProcessControl.IsWindows || Environment.UserInteractive;

        private static string TaskLogDir(string taskName) => Path.Combine(LogDir, TaskOptions.SafeName(taskName));

        private static string CurrentUser()
        {
            try { return System.Security.Principal.WindowsIdentity.GetCurrent().Name; } catch (Exception dx) { Diag.Ignored(dx); return Environment.UserName; }
        }

        // =====================================================================
        //  Aufgabe planen (Strg+P) – neu oder mit den Einstellungen aus dem Hauptfenster aktualisieren
        // =====================================================================
        private void PlanAndShow(List<string> queueProfiles, bool stopOnError)
        {
            string name = PlanTask(queueProfiles, stopOnError);
            if (name != null) ShowTasks(name);           // Übersicht mit der neuen Aufgabe: nächster Lauf, „Jetzt starten“ zum Ausprobieren
        }

        private bool portableTaskHint;

        private string PlanTask(List<string> queueProfiles, bool stopOnError)
        {
            if (busy || queueRunning || preparing) return null;
            if (AppPaths.Portable && !portableTaskHint)
            {
                portableTaskHint = true;
                if (Msg($"Portable-Version: Geplante Aufgaben werden in der Windows-Aufgabenplanung dieses PCs gespeichert und starten das Programm von „{AppPaths.ExeDir}“. " +
                        "Ändert sich der Laufwerksbuchstabe (z. B. beim USB-Stick), laufen sie nicht mehr.\n\nTrotzdem planen?",
                        MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button1) != DialogResult.Yes) return null;
            }
            Settings current = null;
            TaskOptions opts = null;
            bool isNew = true;
            string oldName = null;

            if (queueProfiles == null)
            {
                current = ReadUi();
                if (current.Source.Length == 0 || current.Destination.Length == 0) { Msg("Bitte zuerst Quelle und Ziel angeben.", MessageBoxIcon.Warning); return null; }
                // Das Profil einer Aufgabe ist geladen: diese Aufgabe aktualisieren?
                if (editingTask != null)
                {
                    var existing = TaskOptions.Load(TaskProfileDir, editingTask);
                    if (existing != null && existing.Profiles != null && existing.Profiles.Count == 1 &&
                        Msg($"Die Aufgabe „{editingTask}“ mit den Einstellungen aus dem Hauptfenster aktualisieren?\n\nJa – Zeitplan und Optionen der Aufgabe bleiben, das Profil wird ersetzt.\nNein – eine neue Aufgabe planen.",
                            MessageBoxIcon.Question, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button1, "Aufgabe aktualisieren") == DialogResult.Yes)
                    { opts = existing; isNew = false; oldName = existing.Spec.Name; }
                }
                if (opts == null)
                {
                    opts = new TaskOptions();
                    opts.Spec.Name = DefaultJobName(current);
                    if (current.AfterRun == "Shutdown") opts.AfterAction = "Shutdown";
                    if (current.AfterRun == "Notify") opts.Notify = "Always";
                    if (current.BackupMode) opts.Spec.Highest = true;
                }
            }
            else
            {
                if (queueProfiles.Count == 0) return null;
                opts = new TaskOptions { Profiles = queueProfiles.ToList(), StopOnError = stopOnError };
                opts.Spec.Name = "Warteschlange";
            }
            return EditAndSaveTask(opts, isNew, oldName, current, false);
        }

        /// <summary>„Auftrag“-Zeile und Hinweise für den Dialog.</summary>
        /// <summary>Liegt die Datei unter „Programme“ oder im Windows-Ordner (nur mit Administratorrechten änderbar)? Außerhalb von Windows: ja.</summary>
        private static bool InProtectedFolder(string file)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return true;
            try
            {
                string f = Path.GetFullPath(file);
                foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                                             Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetFolderPath(Environment.SpecialFolder.Windows) })
                    if (!string.IsNullOrEmpty(root) && f.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            return false;
        }

        private (string what, List<string> hints) DescribeTask(TaskOptions opts, Settings current)
        {
            var hints = new List<string>();
            var settings = new List<Settings>();
            string what;
            if (current != null)
            {
                settings.Add(current);
                what = $"{Robo.NormalizePath(current.Source)}  →  {Robo.NormalizePath(current.Destination)}   ·   {ModeName(current.Mode)}";
            }
            else
            {
                var files = opts.Profiles ?? new List<string>();
                foreach (var f in files) { var j = LoadJob(f); if (j.Settings != null) settings.Add(j.Settings); else hints.Add(j.LoadError); }
                if (files.Count == 1 && settings.Count == 1)
                    what = $"{Robo.NormalizePath(settings[0].Source)}  →  {Robo.NormalizePath(settings[0].Destination)}   ·   {ModeName(settings[0].Mode)}";
                else
                    what = "Warteschlange: " + string.Join(", ", files.Select(Path.GetFileNameWithoutExtension)) + (opts.StopOnError ? "  ·  hält bei Fehler an" : "");
            }
            foreach (var s in settings)
            {
                foreach (var p in new[] { Robo.NormalizePath(s.Source), Robo.NormalizePath(s.Destination) })
                    if (SchTasks.IsMappedNetworkDrive(p))
                        hints.Add($"{p.Substring(0, 2)} ist ein verbundenes Netzlaufwerk. In geplanten Aufgaben ist es oft nicht verbunden – besser den UNC-Pfad verwenden (\\\\Server\\Freigabe\\Ordner).");
                if (Robo.PurgesDestination(s)) hints.Add("Synchronisieren löscht im Ziel, was in der Quelle fehlt – die Aufgabe läuft ohne Rückfrage. Vorher einen Testlauf machen.");
                if (Robo.DeletesSource(s)) hints.Add("Verschieben löscht die Dateien in der Quelle – die Aufgabe läuft ohne Rückfrage.");
                if (s.BackupMode && !opts.Spec.Highest) hints.Add("Das Profil nutzt den Sicherungsmodus (/B) – dafür unter „Ausführung“ die höchsten Rechte einschalten.");
            }
            string exe = Application.ExecutablePath, lowerExe = exe.ToLowerInvariant();
            if (opts.Spec.Highest && !InProtectedFolder(exe))
                hints.Insert(0, $"Die Aufgabe läuft mit höchsten Rechten, das Programm liegt aber in „{Path.GetDirectoryName(exe)}“ – dort kann es auch ohne Administratorrechte ausgetauscht werden. Sicherer: mit dem Setup „für alle Benutzer“ installieren und dann planen.");
            if (lowerExe.Contains(@"\downloads\") || lowerExe.Contains(@"\temp\") || lowerExe.Contains(@"\desktop\"))
                hints.Add($"Das Programm liegt in „{Path.GetDirectoryName(exe)}“. Die Aufgabe startet es von dort – besser an einen festen Ort legen (z. B. mit dem Installer) und dann planen.");
            return (what, hints.Distinct().Take(3).ToList());
        }

        /// <summary>
        /// Dialog zeigen und die Aufgabe anlegen bzw. ersetzen. current = Einstellungen aus dem Hauptfenster, die als Profil der Aufgabe
        /// gespeichert werden (sonst bleiben die Profile der Aufgabe, wie sie sind). Liefert den Namen der Aufgabe oder null.
        /// </summary>
        private string EditAndSaveTask(TaskOptions opts, bool isNew, string oldName, Settings current, bool duplicate)
        {
            var (what, hints) = DescribeTask(opts, current);
            string user = CurrentUser();
            string password;
            // Ein einzelnes Profil: Quelle, Ziel und Modus lassen sich im Dialog ändern (Warteschlangen nicht)
            Settings job = current;
            if (job == null && opts.Profiles != null && opts.Profiles.Count == 1) job = LoadJob(opts.Profiles[0]).Settings;
            bool jobChanged = false;
            using (var dlg = new TaskEditDialog(what, opts, hints, isNew, user, Robo.IsAdmin(), job))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return null;
                opts = dlg.Options; password = dlg.Password;
                // Geändert: als eigenes Profil der Aufgabe speichern – ein Profil an anderer Stelle bleibt unverändert
                if (dlg.ChangedJob != null) { current = dlg.ChangedJob; jobChanged = true; }
            }
            var spec = opts.Spec;
            bool renamed = oldName != null && !string.Equals(oldName, spec.Name, StringComparison.OrdinalIgnoreCase);

            // Gibt es den Namen schon? (neu, dupliziert oder umbenannt)
            if ((isNew || renamed) && File.Exists(TaskOptions.FileFor(TaskProfileDir, spec.Name)) &&
                Msg($"Es gibt bereits eine Aufgabe mit dem Namen „{spec.Name}“.\n\nDiese Aufgabe ersetzen?", MessageBoxIcon.Warning,
                    MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return null;

            // Profile der Aufgabe
            var files = new List<string>();
            var copied = new List<(string from, string to)>();
            string oldOwn = oldName != null ? Path.Combine(TaskProfileDir, SafeFileName(oldName) + ".json") : null;
            try
            {
                Directory.CreateDirectory(TaskProfileDir);
                string own = Path.Combine(TaskProfileDir, SafeFileName(spec.Name) + ".json");
                if (current != null) { current.Save(own); files.Add(own); }
                else
                {
                    foreach (var f in opts.Profiles ?? new List<string>())
                    {
                        // Das eigene Profil der Aufgabe („Aufgaben\<Name>.json“) wandert beim Umbenennen und Duplizieren mit
                        bool ownProfile = oldName != null && string.Equals(Path.GetFullPath(f), Path.GetFullPath(Path.Combine(TaskProfileDir, SafeFileName(oldName) + ".json")), StringComparison.OrdinalIgnoreCase);
                        if (ownProfile && (renamed || duplicate) && File.Exists(f))
                        {
                            File.Copy(f, own, true);
                            files.Add(own);
                            if (renamed && !duplicate) copied.Add((f, own));
                        }
                        else files.Add(f);
                    }
                }
            }
            catch (Exception ex) { Msg("Das Profil für die Aufgabe konnte nicht gespeichert werden:\n" + ex.Message, MessageBoxIcon.Error); return null; }
            if (files.Count == 0) { Msg("Für diese Aufgabe wurde kein Profil gefunden.", MessageBoxIcon.Warning); return null; }
            opts.Profiles = files;
            opts.User = user;

            string exe = Application.ExecutablePath;
            string args = string.Join(" ", files.Select(Robo.Quote)) + " /start /beenden" +
                          (spec.Minimized ? " /minimiert" : "") + (files.Count > 1 && opts.StopOnError ? " /stopp-bei-fehler" : "") +
                          " " + Robo.Quote("/aufgabe:" + spec.Name);
            // Höchste Rechte: Profil und Optionen versiegeln – nachträglich geänderte Dateien startet die Aufgabe nicht
            byte[] optBytes;
            try
            {
                optBytes = opts.ToBytes();
                if (spec.Highest) args += " /siegel:" + TaskOptions.Seal(files, optBytes);
            }
            catch (Exception ex) { Msg("Das Profil für die Aufgabe konnte nicht gelesen werden:\n" + ex.Message, MessageBoxIcon.Error); return null; }
            string xml = spec.BuildXml(exe, args, Path.GetDirectoryName(exe), user, DateTime.Now);

            string err;
            Cursor = Cursors.WaitCursor;
            try { err = SchTasks.Create(spec.Name, xml, spec.WithoutLogon ? user : null, password); }
            catch (Exception ex) { err = ex.Message; }
            finally { Cursor = Cursors.Default; }
            password = null;
            if (err != null)
            {
                foreach (var (_, to) in copied) try { File.Delete(to); } catch (Exception dx) { Diag.Ignored(dx); }
                Msg("Die Aufgabe konnte nicht " + (isNew ? "angelegt" : "gespeichert") + " werden:\n\n" + err +
                    (spec.WithoutLogon ? "\n\nHinweis: Stimmt das Kennwort? Das Konto braucht außerdem das Recht „Anmelden als Stapelverarbeitungsauftrag“ – Administratoren haben es." : ""),
                    MessageBoxIcon.Error);
                return null;
            }
            try { opts.Save(TaskProfileDir, optBytes); }
            catch (Exception ex) { Log(">>> Die Optionen der Aufgabe konnten nicht gespeichert werden: " + ex.Message); }
            // Aufgabe aus einer Version bis 1.9: liegt jetzt im neuen Ordner der Aufgabenplanung – die alte entfernen
            if (!duplicate) try { SchTasks.Delete(SchTasks.LegacyFolder + (renamed ? oldName : spec.Name)); } catch (Exception dx) { Diag.Ignored(dx); }

            // Umbenannt: alte Aufgabe, altes Profil und alte Optionen entfernen – der Verlauf zieht mit um
            if (renamed && !duplicate)
            {
                try { SchTasks.Delete(SchTasks.Folder + oldName); } catch (Exception dx) { Diag.Ignored(dx); }
                try { File.Delete(TaskOptions.FileFor(TaskProfileDir, oldName)); } catch (Exception dx) { Diag.Ignored(dx); }
                foreach (var (from, _) in copied) try { File.Delete(from); } catch (Exception dx) { Diag.Ignored(dx); }
                // Auftrag im Dialog geändert: das neue Profil liegt unter dem neuen Namen, das alte eigene Profil wird nicht mehr gebraucht
                if (jobChanged && oldOwn != null && File.Exists(oldOwn) &&
                    !string.Equals(Path.GetFullPath(oldOwn), Path.GetFullPath(Path.Combine(TaskProfileDir, SafeFileName(spec.Name) + ".json")), StringComparison.OrdinalIgnoreCase))
                    try { File.Delete(oldOwn); } catch (Exception dx) { Diag.Ignored(dx); }
                try
                {
                    string h1 = TaskOptions.HistoryFor(TaskProfileDir, oldName), h2 = TaskOptions.HistoryFor(TaskProfileDir, spec.Name);
                    if (File.Exists(h1)) { if (File.Exists(h2)) File.Delete(h2); File.Move(h1, h2); }
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            }
            if (editingTask != null && (renamed || string.Equals(editingTask, oldName ?? spec.Name, StringComparison.OrdinalIgnoreCase))) editingTask = spec.Name;

            Log();
            Log($">>> Aufgabe {(isNew ? "geplant" : "gespeichert")}: „{spec.Name}“ – {spec.DescribeLocal()}");
            if (jobChanged) Log($"    Auftrag: {Robo.NormalizePath(current.Source)}  →  {Robo.NormalizePath(current.Destination)}  ·  {ModeName(current.Mode)}");
            Log($"    {Robo.Quote(exe)} {args}");
            var next = spec.NextRuns(DateTime.Now, 1);
            if (next.Count > 0) Log("    Nächster Lauf: " + next[0].ToString("dddd, dd.MM.yyyy HH:mm", L.Culture));
            SetStatus($"Aufgabe „{spec.Name}“ {(isNew ? "geplant" : "gespeichert")} – {spec.DescribeLocal()}.", Theme.Success);
            return spec.Name;
        }

        // =====================================================================
        //  Geplante Aufgaben (Strg+G)
        // =====================================================================
        private void ShowTasks() => ShowTasks(null);

        private void ShowTasks(string select)
        {
            while (true)
            {
                if (busy || queueRunning || preparing) return;
                TasksDialog.Choice action; PlannedTask t;
                using (var dlg = new TasksDialog(TaskProfileDir, select))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    action = dlg.Action; t = dlg.Selected;
                }
                if (action == TasksDialog.Choice.New)
                {
                    editingTask = null;
                    select = PlanTask(null, false) ?? select;
                    continue;
                }
                if (t == null) return;
                if (action == TasksDialog.Choice.OpenProfile) { OpenTaskProfile(t); return; }

                // Bearbeiten oder duplizieren. Aufgaben aus 1.3–1.5 haben noch keine Optionen-Datei – ihr Zeitplan wird aus der Beschreibung gelesen.
                var opts = TaskOptions.Load(TaskProfileDir, t.Name);
                if (opts == null)
                {
                    opts = new TaskOptions
                    {
                        Spec = ScheduleSpec.FromDescription(t.Name, t.Schedule), Profiles = t.Profiles(),
                        StopOnError = (t.Command ?? "").IndexOf("/stopp-bei-fehler", StringComparison.OrdinalIgnoreCase) >= 0
                    };
                    opts.Spec.Minimized = (t.Command ?? "").IndexOf("/minimiert", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                bool dup = action == TasksDialog.Choice.Duplicate;
                if (dup)
                {
                    opts = opts.Clone();
                    string n = t.Name + " (Kopie)";
                    for (int i = 2; File.Exists(TaskOptions.FileFor(TaskProfileDir, n)); i++) n = $"{t.Name} (Kopie {i})";
                    opts.Spec.Name = n;
                }
                select = EditAndSaveTask(opts, dup, t.Name, null, dup) ?? t.Name;
            }
        }

        private void OpenTaskProfile(PlannedTask t)
        {
            var profiles = TaskOptions.Load(TaskProfileDir, t.Name)?.Profiles ?? t.Profiles();
            if (profiles.Count == 1)
            {
                var j = LoadJob(profiles[0]);
                if (j.LoadError != null) { Msg(j.LoadError, MessageBoxIcon.Warning); return; }
                ApplySettings(j.Settings);
                editingTask = t.Name;
                SetStatus($"Profil der Aufgabe „{t.Name}“ geladen – nach Änderungen mit Strg+P in die Aufgabe übernehmen.", Theme.Success);
            }
            else if (profiles.Count > 1)
            {
                var q = QueueFile.Load(QueuePath);
                q.Profiles = profiles;
                q.StopOnError = (t.Command ?? "").IndexOf("/stopp-bei-fehler", StringComparison.OrdinalIgnoreCase) >= 0;
                try { q.Save(QueuePath); } catch (Exception dx) { Diag.Ignored(dx); }
                ShowQueue();
            }
            else Msg("In dieser Aufgabe wurde kein Profil gefunden:\n\n" + t.Command, MessageBoxIcon.Warning);
        }

        // =====================================================================
        //  Ablauf eines geplanten Laufs
        // =====================================================================
        private bool TaskStop => stopRequested || limitHit || closeWhenDone;

        private async Task<JobsResult> RunTask(TaskOptions t, List<Job> jobs)
        {
            var res = new JobsResult();
            var valid = jobs.Where(j => j.Settings != null).ToList();
            string name = t.Spec.Name;
            Log($">>> Geplante Aufgabe „{name}“ – {t.Spec.DescribeLocal()}");
            limitHit = false; stopRequested = false; taskAttempts = 1;

            Timer limit = null;
            if (t.Spec.TimeLimitHours > 0)
            {
                var deadline = DateTime.Now + TimeSpan.FromTicks(TaskMinute.Ticks * 60 * t.Spec.TimeLimitHours);
                limit = new Timer { Interval = 1000 };
                limit.Tick += (s, e) =>
                {
                    if (DateTime.Now < deadline || limitHit) return;
                    limitHit = true;
                    Log($">>> Zeitlimit von {Pl(t.Spec.TimeLimitHours, "Stunde", "Stunden")} erreicht – der Lauf wird angehalten. Der nächste Lauf setzt fort.");
                    if (busy) StopRun(); else stopRequested = true;
                };
                limit.Start();
            }
            try
            {
                // 1. Auf Quelle und Ziel warten
                if (t.WaitMinutes > 0) await WaitForPaths(t, valid);

                // 2. Speicherplatz im Ziel   3. Befehl vor dem Lauf
                string blocked = null;
                if (!TaskStop && t.MinFreeGB > 0) blocked = await Task.Run(() => CheckFreeSpace(t, valid));
                if (!TaskStop && blocked == null && !string.IsNullOrWhiteSpace(t.PreCommand))
                {
                    int code = await RunTaskCommand("Vorher", t.PreCommand, t, valid, null);
                    if (code != 0 && t.PreMustSucceed && !TaskStop)
                        blocked = $"Der Befehl vor dem Lauf endete mit Code {code} – es wurde nicht kopiert.";
                }

                if (TaskStop)
                {
                    res.Worst = 8; res.Color = Theme.Warning;
                    res.Status = limitHit ? "Zeitlimit erreicht – nicht gestartet." : "Abgebrochen.";
                }
                else if (blocked != null)
                {
                    Log(">>> Nicht gestartet: " + blocked);
                    RecordNotStarted(name, valid.FirstOrDefault()?.Settings, blocked);
                    ShowNotStarted(name, blocked);
                    res.Worst = 16; res.Color = Theme.Error; res.Status = "Nicht gestartet – " + blocked;
                }
                else
                {
                    // 4. Kopieren – bei Fehlern wiederholen
                    int max = 1 + Math.Max(0, t.RetryCount);
                    for (int attempt = 1; ; attempt++)
                    {
                        taskAttempts = attempt;
                        if (attempt > 1) { BeginRunSet(); Log(); Log($">>> Versuch {attempt} von {max}"); }
                        lastAutoReport = null;
                        res = await RunJobs(jobs, cli.DryRun, cli.StopOnError || t.StopOnError, true);
                        if (res.Worst < 8 || TaskStop || attempt >= max) break;
                        Log($">>> Der Lauf endete mit Fehlern (Code {res.Worst}) – Versuch {attempt + 1} von {max} folgt in {Pl(t.RetryMinutes, "Minute", "Minuten")}.");
                        if (!await TaskPause(TimeSpan.FromTicks(TaskMinute.Ticks * t.RetryMinutes), "Lauf mit Fehlern – nächster Versuch in {0}",
                                             $"Versuch {attempt + 1} von {max}  ·  „Stoppen“ beendet die Aufgabe")) break;
                    }
                    if (limitHit)
                    {
                        res.Status = "Zeitlimit erreicht – angehalten. Der nächste Lauf setzt fort.";
                        res.Color = Theme.Warning;
                        res.Worst = 8;                                  // angehalten, nicht fehlgeschlagen – unabhängig vom Code des beendeten robocopy
                        SetStatus(res.Status, res.Color);
                    }
                }

                // 5. Befehl nach dem Lauf – läuft immer und kennt das Ergebnis
                if (!string.IsNullOrWhiteSpace(t.PostCommand) && !closeWhenDone)
                {
                    bool keep = stopRequested;
                    await RunTaskCommand("Danach", t.PostCommand, t, valid, res);
                    stopRequested = keep;
                    SetStatus(res.Status, res.Color);
                }
            }
            finally { limit?.Dispose(); }
            return res;
        }

        /// <summary>Quelle bzw. Ziel-Laufwerk/-Freigabe, die gerade nicht erreichbar sind.</summary>
        private static List<string> MissingPaths(List<Job> jobs)
        {
            var miss = new List<string>();
            foreach (var j in jobs)
            {
                string src = Robo.NormalizePath(j.Settings.Source), dst = Robo.NormalizePath(j.Settings.Destination);
                try { if (src.Length > 0 && !Directory.Exists(src)) miss.Add(src); } catch { miss.Add(src); }
                try
                {
                    string root = Path.GetPathRoot(dst);
                    if (!string.IsNullOrEmpty(root) && !Directory.Exists(root)) miss.Add(root);
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            }
            return miss.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private async Task WaitForPaths(TaskOptions t, List<Job> jobs)
        {
            var miss = await Task.Run(() => MissingPaths(jobs));
            if (miss.Count == 0) return;
            Log($">>> Noch nicht erreichbar: {string.Join(", ", miss)} – warte bis zu {Pl(t.WaitMinutes, "Minute", "Minuten")}.");
            var t0 = DateTime.Now;
            var total = TimeSpan.FromTicks(TaskMinute.Ticks * t.WaitMinutes);
            var until = t0 + total;
            var step = TimeSpan.FromMilliseconds(Math.Max(250, Math.Min(15000, TaskMinute.TotalMilliseconds / 4)));
            var nextCheck = t0 + step;
            SetBusy(true);
            try
            {
                while (DateTime.Now < until && !TaskStop)
                {
                    var left = until - DateTime.Now;
                    string title = "Warte auf " + (miss.Count == 1 ? miss[0] : $"{miss.Count} Orte") + " …";
                    Prog(title, 100.0 * (1 - left.TotalMilliseconds / total.TotalMilliseconds), $"noch bis zu {Fmt.Duration(left)}  ·  „Stoppen“ beendet die Aufgabe", Theme.Warning, "Warten");
                    SetStatus(title, Theme.Warning);
                    await Task.Delay(250);
                    if (DateTime.Now < nextCheck) continue;
                    nextCheck = DateTime.Now + step;
                    miss = await Task.Run(() => MissingPaths(jobs));
                    if (miss.Count == 0)
                    {
                        Log($">>> Quelle und Ziel sind erreichbar – nach {Fmt.Duration(DateTime.Now - t0)}.");
                        return;
                    }
                }
                if (!TaskStop) Log($">>> Nach {Pl(t.WaitMinutes, "Minute", "Minuten")} weiterhin nicht erreichbar: {string.Join(", ", miss)}");
            }
            finally { SetBusy(false); }
        }

        /// <summary>Wartet (mit Anzeige), bis die Zeit um ist. false = abgebrochen.</summary>
        private async Task<bool> TaskPause(TimeSpan span, string title, string detail)
        {
            var t0 = DateTime.Now;
            var until = t0 + span;
            SetBusy(true);
            try
            {
                while (DateTime.Now < until)
                {
                    if (TaskStop) return false;
                    var left = until - DateTime.Now;
                    string text = string.Format(title, Fmt.Duration(left));
                    Prog(text, 100.0 * (1 - left.TotalMilliseconds / Math.Max(1, span.TotalMilliseconds)), detail, Theme.Warning, "Wiederholen");
                    SetStatus(text, Theme.Warning);
                    await Task.Delay(250);
                }
                return !TaskStop;
            }
            finally { SetBusy(false); }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetDiskFreeSpaceEx(string dir, out ulong freeForUser, out ulong total, out ulong free);

        /// <summary>Freier Platz am Zielort in Bytes (auch für UNC-Pfade); -1 = nicht feststellbar.</summary>
        internal static long FreeBytes(string path)
        {
            try
            {
                string p = path;
                while (!string.IsNullOrEmpty(p) && !Directory.Exists(p)) p = Path.GetDirectoryName(p.TrimEnd('\\', '/'));
                if (string.IsNullOrEmpty(p)) p = Path.GetPathRoot(path);
                if (string.IsNullOrEmpty(p) || !Directory.Exists(p)) return -1;
                if (ProcessControl.IsWindows)
                    return GetDiskFreeSpaceEx(p.EndsWith("\\") ? p : p + "\\", out ulong free, out _, out _) ? (long)Math.Min(free, long.MaxValue) : -1;
                return new DriveInfo(Path.GetPathRoot(p)).AvailableFreeSpace;
            }
            catch (Exception dx) { Diag.Ignored(dx); return -1; }
        }

        private string CheckFreeSpace(TaskOptions t, List<Job> jobs)
        {
            long need = t.MinFreeGB * 1024L * 1024L * 1024L;
            foreach (var j in jobs)
            {
                string dst = Robo.NormalizePath(j.Settings.Destination);
                long free = FreeBytes(dst);
                if (free < 0) { Log($">>> Freier Speicherplatz in {dst} nicht feststellbar – die Prüfung wird übersprungen."); continue; }
                Log($">>> Freier Speicherplatz in {dst}: {Fmt.Bytes(free)} (verlangt: mindestens {t.MinFreeGB:N0} GB)");
                if (free < need) return $"Im Ziel {dst} sind nur {Fmt.Bytes(free)} frei – verlangt sind mindestens {t.MinFreeGB:N0} GB.";
            }
            return null;
        }

        /// <summary>Befehl vor bzw. nach dem Lauf unsichtbar ausführen; die Ausgabe landet im Protokoll. Liefert den Exitcode (-1 = nicht gestartet).</summary>
        private async Task<int> RunTaskCommand(string label, string command, TaskOptions t, List<Job> jobs, JobsResult res)
        {
            Log();
            Log($">>> Befehl „{label}“: {command}");
            var psi = ProcessControl.IsWindows
                ? new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /s /c \"" + command + "\"")
                : new ProcessStartInfo("/bin/sh", "-c " + Robo.Quote(command));
            psi.UseShellExecute = false; psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = psi.RedirectStandardError = true;
            psi.RedirectStandardInput = true;
            try { var enc = Robo.OemEncoding(); psi.StandardOutputEncoding = enc; psi.StandardErrorEncoding = enc; } catch (Exception dx) { Diag.Ignored(dx); }
            try { psi.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath); } catch (Exception dx) { Diag.Ignored(dx); }
            var first = jobs.FirstOrDefault()?.Settings;
            psi.EnvironmentVariables["HPC_AUFGABE"] = t.Spec.Name;
            psi.EnvironmentVariables["HPC_QUELLE"] = first != null ? Robo.NormalizePath(first.Source) : "";
            psi.EnvironmentVariables["HPC_ZIEL"] = first != null ? Robo.NormalizePath(first.Destination) : "";
            psi.EnvironmentVariables["HPC_TESTLAUF"] = cli.DryRun ? "1" : "0";
            if (res != null)
            {
                psi.EnvironmentVariables["HPC_EXITCODE"] = res.Worst.ToString();
                psi.EnvironmentVariables["HPC_STATUS"] = res.Worst < 8 ? "OK" : res.Worst == 16 ? "NICHT GESTARTET" : limitHit ? "ZEITLIMIT" : "FEHLER";
            }
            var t0 = DateTime.Now;
            var maxTime = TimeSpan.FromTicks(TaskMinute.Ticks * 60);
            SetBusy(true);
            try
            {
                using var p = new Process { StartInfo = psi };
                p.OutputDataReceived += (o, e) => { if (e.Data != null) Log("    " + e.Data); };
                p.ErrorDataReceived += (o, e) => { if (e.Data != null) Log("    " + e.Data); };
                p.Start();
                try { p.StandardInput.Close(); } catch (Exception dx) { Diag.Ignored(dx); }
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                bool post = res != null, killed = false;
                while (!p.HasExited)
                {
                    string text = $"Befehl „{label}“ läuft …";
                    Prog(text, -1, command.Length > 90 ? command.Substring(0, 90) + " …" : command, null, label);
                    SetStatus(text);
                    await Task.Delay(200);
                    // „Danach“ läuft auch nach einem Abbruch – ein erneutes „Abbrechen“ beendet aber auch ihn
                    bool stop = post ? closeWhenDone : TaskStop;
                    if (stop || DateTime.Now - t0 > maxTime)
                    {
                        if (!stop) Log($">>> Der Befehl „{label}“ läuft länger als 60 Minuten und wird beendet.");
                        try { p.Kill(); } catch (Exception dx) { Diag.Ignored(dx); }
                        killed = true;
                        break;
                    }
                }
                await Task.Run(() => p.WaitForExit(5000));
                int code = killed || !p.HasExited ? -1 : p.ExitCode;
                FlushOutput();
                Log($">>> Befehl „{label}“ beendet mit Code {code}  ·  {Fmt.Duration(DateTime.Now - t0)}" + (killed ? "  (abgebrochen)" : ""));
                return code;
            }
            catch (Exception ex)
            {
                Log($">>> Der Befehl „{label}“ konnte nicht gestartet werden: {ex.Message}");
                return -1;
            }
            finally { SetBusy(false); }
        }

        // =====================================================================
        //  Nach dem geplanten Lauf: Aufräumen, Ereignisprotokoll, Protokoll, Verlauf, Meldung, Aktion
        // =====================================================================
        /// <returns>true = das Fenster soll offen bleiben (Fehler und „Bei Fehler geöffnet bleiben“).</returns>
        private async Task<bool> FinishTask(TaskOptions t, JobsResult res, string logName, int fromLine, DateTime started)
        {
            string name = t.Spec.Name;
            bool ok = res.Worst < 8, userStop = stopRequested && !limitHit;
            var recs = runRecords.ToList();
            long copied = recs.Sum(r => r.Copied), bytes = recs.Sum(r => r.CopiedBytes), failed = recs.Sum(r => r.Failed);
            string summary = (res.Status ?? "").Trim();
            if (summary.Length == 0) summary = ok ? "Fertig." : "Fehler.";

            // Aufräumen: Protokolle dieser Aufgabe und Berichte aus dem Verlauf
            if (t.KeepDays > 0) CleanTaskFiles(t);

            // Ereignisprotokoll
            if (t.EventLog)
            {
                string msg = $"Geplante Aufgabe „{name}“: {summary}\r\n\r\n" +
                             $"Exitcode: {res.Worst}\r\nKopiert: {copied:N0} Dateien ({Fmt.Bytes(bytes)})\r\nFehler: {failed:N0}\r\nDauer: {Fmt.Duration(DateTime.Now - started)}" +
                             (taskAttempts > 1 ? $"\r\nVersuche: {taskAttempts}" : "") + (cli.DryRun ? "\r\nTestlauf – es wurde nichts verändert." : "");
                bool warn = ok && (failed > 0 || res.Color == Theme.Warning);
                string er = WriteEventSafe(msg, ok ? (warn ? 1 : 0) : 2);
                Log(er == null ? ">>> Eintrag ins Windows-Ereignisprotokoll geschrieben." : ">>> Ereignisprotokoll: " + er);
            }

            string logFile = WriteRunLog(logName, fromLine, started, name);

            // Bericht(e) der Aufgabe – zusätzlich zu einem Bericht, den das Profil selbst speichert
            var reports = await WriteTaskReports(t, recs, started);

            // Verlauf
            try
            {
                Directory.CreateDirectory(TaskProfileDir);
                TaskHistory.Append(TaskOptions.HistoryFor(TaskProfileDir, name), new TaskRun
                {
                    Start = started.ToString("yyyy-MM-dd HH:mm:ss"), Seconds = (int)Math.Round((DateTime.Now - started).TotalSeconds),
                    ExitCode = res.Worst, Attempt = taskAttempts, Status = summary, Log = logFile ?? "",
                    Report = reports.FirstOrDefault(IsPdf) ?? reports.FirstOrDefault() ?? "",
                    Report2 = reports.Count > 1 ? reports.FirstOrDefault(f => !IsPdf(f)) ?? "" : "",
                    Copied = copied, Bytes = bytes, Failed = failed, DryRun = cli.DryRun
                });
            }
            catch (Exception ex) { Log(">>> Der Verlauf konnte nicht gespeichert werden: " + ex.Message); }

            // Bericht per E-Mail (auch nach einem Abbruch – gerade dann soll jemand davon erfahren)
            if (Mailer.ShouldSend(t.MailWhen, ok && !userStop)) await SendTaskMail(t, res, recs, summary, started, reports);
            FlushOutput();
            if (closeWhenDone) return false;

            bool stay = !ok && t.StayOpenOnError && Interactive && !userStop;
            bool closing = cli.Exit && !stay;

            // Aktion nach dem Lauf
            bool act = t.AfterAction != "None" && !cli.DryRun && !userStop && (ok || !t.AfterOnlyOk);
            if (t.AfterAction != "None" && !act && !cli.DryRun)
                Log($">>> „{AfterText(t.AfterAction)}“ entfällt – " + (userStop ? "der Lauf wurde abgebrochen." : "der Lauf war nicht erfolgreich."));

            // Windows-Benachrichtigung
            bool notified = false;
            if (Interactive && (t.Notify == "Always" || (t.Notify == "Error" && !ok)))
            {
                try
                {
                    if (notify == null) notify = new NotifyIcon { Icon = AppIcon, Text = AppName, Visible = true };
                    notify.BalloonTipClicked -= OnBalloonClick;
                    notify.BalloonTipClicked += OnBalloonClick;
                    notify.ShowBalloonTip(15000, $"{AppName} – {name}", summary, ok ? (res.Color == Theme.Warning ? ToolTipIcon.Warning : ToolTipIcon.Info) : ToolTipIcon.Error);
                    notified = true;
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            }

            if (act) await DoAfterAction(t.AfterAction, summary);
            // Die Meldung braucht einen Moment – sonst verschwindet sie mit dem Programm
            else if (notified && closing && ProcessControl.IsWindows) { Hide(); await Task.Delay(8000); }
            return stay;
        }

        private static bool IsPdf(string f) => string.Equals(Path.GetExtension(f ?? ""), ".pdf", StringComparison.OrdinalIgnoreCase);
        private static bool SameKind(string f, string format) => IsPdf(f) == (format == "Pdf");

        /// <summary>
        /// Speichert die Berichte, die in der Aufgabe gewählt sind (HTML, PDF oder beides). Ein Format, das das Profil schon
        /// gespeichert hat, wird nicht doppelt erstellt. Rückgabe: alle Berichte dieses Laufs, auch der aus dem Profil.
        /// </summary>
        private async Task<List<string>> WriteTaskReports(TaskOptions t, List<RunRecord> recs, DateTime started)
        {
            var saved = new List<string>();
            if (!string.IsNullOrEmpty(lastAutoReport) && File.Exists(lastAutoReport)) saved.Add(lastAutoReport);
            var runs = recs.Where(r => !r.DryRun).ToList();
            var formats = TaskOptions.Formats(t.ReportWhat);
            if (runs.Count == 0 || formats.Count == 0) return saved;

            string folder = (t.ReportDir ?? "").Trim().Length > 0
                ? Robo.NormalizePath(Environment.ExpandEnvironmentVariables(t.ReportDir.Trim()))
                : runs.Select(r => r.ReportFolder).FirstOrDefault(f => !string.IsNullOrEmpty(f)) ?? AppPaths.Reports;
            string baseName = Path.Combine(folder, $"{started:yyyy-MM-dd_HH-mm-ss} {SafeName(t.Spec.Name)}");
            var info = new ReportInfo { Author = Environment.UserName, AppName = AppName, AppVersion = AppVer, Logo = LogoBytes(), Title = "Sicherungsnachweis" };
            foreach (var fmt in formats)
            {
                if (saved.Any(f => SameKind(f, fmt))) continue;
                SetStatus(fmt == "Pdf" ? "PDF-Bericht wird erstellt …" : "Bericht wird gespeichert …");
                try
                {
                    var (file, note) = await WriteReport(baseName + (fmt == "Pdf" ? ".pdf" : ".html"), fmt, info, runs);
                    if (!saved.Contains(file, StringComparer.OrdinalIgnoreCase)) saved.Add(file);
                    Log(">>> Bericht gespeichert: " + file);
                    if (note != null) Log(">>> " + note);
                }
                catch (Exception ex) { Log(">>> Bericht konnte nicht gespeichert werden: " + ex.Message); }
            }
            FlushOutput();
            return saved;
        }

        /// <summary>E-Mail mit Ergebnis und Bericht (HTML, PDF oder beides – wie in der Aufgabe gewählt) an die Empfänger der Aufgabe.</summary>
        private async Task SendTaskMail(TaskOptions t, JobsResult res, List<RunRecord> recs, string summary, DateTime started, List<string> reports)
        {
            var to = Mailer.SplitRecipients(t.MailTo, out _);
            var ms = MailSettings.Load();
            if (to.Count == 0 || !ms.Configured)
            {
                Log(">>> E-Mail: nicht gesendet – " + (to.Count == 0 ? "kein Empfänger angegeben." : "der Postausgang ist nicht eingerichtet (Extras › Einstellungen › Bericht und E-Mail)."));
                return;
            }
            SetStatus("Bericht für die E-Mail wird vorbereitet …");
            FlushOutput();
            string tmpDir = null, note = null;
            var attach = new List<string>();
            long limit = Mailer.AttachmentLimit(ms), total = 0;
            bool tooBig = false;
            foreach (var fmt in TaskOptions.Formats(t.MailAttach))
            {
                if (attach.Any(f => SameKind(f, fmt))) continue;
                try
                {
                    // Schon gespeicherten Bericht anhängen, sonst einen nur für die E-Mail erstellen
                    string file = reports.FirstOrDefault(f => SameKind(f, fmt) && File.Exists(f));
                    if (file == null && recs.Count > 0)
                    {
                        if (tmpDir == null) { tmpDir = Path.Combine(Path.GetTempPath(), "HPC-CopySync-Mail-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(tmpDir); }
                        var info = new ReportInfo { Author = Environment.UserName, AppName = AppName, AppVersion = AppVer, Logo = LogoBytes(), Title = "Sicherungsnachweis" };
                        if (fmt == "Pdf") SetStatus("PDF-Bericht für die E-Mail wird erstellt …");
                        var (made, pdfErr) = await WriteReport(Path.Combine(tmpDir, $"{started:yyyy-MM-dd_HH-mm} {SafeName(t.Spec.Name)}" + (fmt == "Pdf" ? ".pdf" : ".html")), fmt, info, recs);
                        if (pdfErr != null) { Log(">>> E-Mail: " + pdfErr); note ??= "Der PDF-Bericht konnte nicht erstellt werden – angehängt ist der Bericht als HTML."; }
                        file = made;
                    }
                    if (file == null || attach.Contains(file, StringComparer.OrdinalIgnoreCase)) continue;
                    if (!SameKind(file, fmt) && attach.Any(f => SameKind(f, "Html"))) continue;     // PDF misslungen, HTML hängt schon an
                    long len = new FileInfo(file).Length;
                    if (total + len > limit) { tooBig = true; continue; }
                    attach.Add(file); total += len;
                }
                catch (Exception ex) { note = "Der Bericht konnte nicht angehängt werden: " + ex.Message; Diag.Ignored(ex, "Bericht für die E-Mail"); }
            }
            if (tooBig) note = attach.Count > 0
                ? "Nicht alle Berichte passen in den Anhang – alle Berichte stehen im Verlauf der Aufgabe."
                : "Der Bericht ist zu groß für den Anhang – er steht im Verlauf der Aufgabe.";
            SetStatus("Bericht wird per E-Mail gesendet …");

            string level = recs.Count > 0 ? ReportBuilder.Overall(recs) : res.Worst >= 8 ? "error" : "ok";
            if (res.Worst >= 8) level = "error";
            string subject = Mailer.Subject(t.Spec.Name, level, cli.DryRun, Environment.MachineName);
            string body = Mailer.Body(t.Spec.Name, summary, res.Worst, started, DateTime.Now - started, recs, Environment.MachineName, AppVer,
                                      note ?? (attach.Count > 0 ? "Der vollständige Bericht ist angehängt." : null));
            string html = Mailer.BodyHtml(t.Spec.Name, summary, res.Worst, started, DateTime.Now - started, recs, Environment.MachineName, AppVer,
                                          note ?? (attach.Count > 0 ? "Der vollständige Bericht ist angehängt." : null), level, cli.DryRun);
            bool smtpLogin = !ms.IsOAuth && ms.User.Trim().Length > 0;
            string pass = smtpLogin ? NetLogin.ReadPassword(MailSettings.CredentialName) : null;
            string err;
            if (smtpLogin && pass == null)
                err = "Kein Kennwort für den E-Mail-Versand abgelegt (Extras › Einstellungen › Bericht und E-Mail). Läuft die Aufgabe ohne Anmeldung, " +
                      "muss das Kennwort unter demselben Windows-Konto gespeichert sein.";
            else
                err = await Task.Run(() =>
                {
                    try { using (var m = Mailer.Build(ms, to, subject, body, attach, html)) return Mailer.Send(ms, pass, m); }
                    catch (Exception ex) { return ex.Message; }
                });
            if (tmpDir != null) try { Directory.Delete(tmpDir, true); } catch (Exception dx) { Diag.Ignored(dx); }
            if (err == null) Log($">>> E-Mail an {string.Join(", ", to)} gesendet" + (attach.Count > 0 ? (attach.Count > 1 ? " (mit Berichten als HTML und PDF)." : IsPdf(attach[0]) ? " (mit PDF-Bericht)." : " (mit Bericht).") : "."));
            else
            {
                Log(">>> E-Mail konnte nicht gesendet werden: " + err);
                Diag.Info("E-Mail nach Aufgabe: " + err);
                if (t.EventLog) WriteEventSafe($"Geplante Aufgabe „{t.Spec.Name}“: E-Mail konnte nicht gesendet werden – {err}", 1);
            }
        }

        private static string AfterText(string key) => TaskOptions.AfterItems.FirstOrDefault(a => a.Key == key).Text ?? key;

        private void CleanTaskFiles(TaskOptions t)
        {
            var limit = DateTime.Now.AddDays(-t.KeepDays);
            int n = 0;
            try
            {
                var dir = new DirectoryInfo(TaskLogDir(t.Spec.Name));
                if (dir.Exists)
                    foreach (var f in dir.GetFiles("*.log").Where(f => f.LastWriteTime < limit))
                        try { f.Delete(); n++; } catch (Exception dx) { Diag.Ignored(dx); }
                foreach (var r in TaskHistory.Load(TaskOptions.HistoryFor(TaskProfileDir, t.Spec.Name)).Runs.Where(r => r.StartTime < limit))
                {
                    foreach (var f in new[] { r.Report, r.Report2 })
                    {
                        if (!TaskHistory.IsOutputFile(f) || !File.Exists(f)) continue;       // nur Berichte löschen, nichts anderes aus dem Verlauf
                        try { File.Delete(f); n++; } catch (Exception dx) { Diag.Ignored(dx); }
                    }
                }
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            if (n > 0) Log($">>> Aufgeräumt: {Pl(n, "Protokoll/Bericht", "Protokolle/Berichte")} älter als {t.KeepDays} Tage gelöscht.");
        }

        private string WriteEventSafe(string message, int level)
        {
            try { return WriteEvent(message, level); }
            catch (Exception ex) { return "Eintrag nicht möglich – " + ex.Message; }
        }

        /// <summary>level: 0 = Information (ID 1000), 1 = Warnung (1001), 2 = Fehler (1002). Ohne eigene Quelle: „.NET Runtime“, ID 1000.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string WriteEvent(string message, int level)
        {
            if (!ProcessControl.IsWindows) return "nur unter Windows verfügbar.";
            var type = level == 0 ? EventLogEntryType.Information : level == 1 ? EventLogEntryType.Warning : EventLogEntryType.Error;
            string source = "HPC CopySync";
            bool own;
            try
            {
                own = EventLog.SourceExists(source);
                if (!own && Robo.IsAdmin()) { EventLog.CreateEventSource(source, "Application"); own = true; }
            }
            catch { own = false; }                      // ohne Administratorrechte lässt sich nach einer fehlenden Quelle nicht suchen
            if (message.Length > 30000) message = message.Substring(0, 30000);
            if (own) { EventLog.WriteEntry(source, message, type, 1000 + level); return null; }
            EventLog.WriteEntry(".NET Runtime", "HPC Copy&Sync – " + message, type, 1000);
            return null;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool LockWorkStation();

        private async Task DoAfterAction(string action, string summary)
        {
            string what = action == "Shutdown" ? "Der Computer wird in {0} Sekunden heruntergefahren."
                        : action == "Sleep" ? "Der Computer geht in {0} Sekunden in den Energiesparmodus."
                        : action == "Hibernate" ? "Der Computer geht in {0} Sekunden in den Ruhezustand."
                        : action == "Lock" ? "Der Computer wird in {0} Sekunden gesperrt."
                        : "Sie werden in {0} Sekunden abgemeldet.";
            if (Interactive)
            {
                try { System.Media.SystemSounds.Exclamation.Play(); } catch (Exception dx) { Diag.Ignored(dx); }
                using var dlg = new CountdownDialog(AfterText(action), summary + "\n\n" + what, 60);
                var r = WindowState == FormWindowState.Minimized || !Visible ? dlg.ShowDialog() : dlg.ShowDialog(this);
                if (r != DialogResult.OK)
                {
                    Log($">>> „{AfterText(action)}“ abgebrochen.");
                    SetStatus($"„{AfterText(action)}“ abgebrochen.", Theme.Warning);
                    FlushOutput();
                    return;
                }
            }
            else if (action == "Lock" || action == "Logoff")
            {
                Log($">>> „{AfterText(action)}“ entfällt – die Aufgabe läuft ohne Anmeldung.");
                return;
            }
            Log($">>> Aktion nach dem Lauf: {AfterText(action)}");
            FlushOutput();
            if (!ProcessControl.IsWindows) return;
            try
            {
                switch (action)
                {
                    case "Shutdown":
                        // Ohne Anmeldung gab es keine Vorwarnung – dann bleibt eine Minute, um mit „shutdown /a“ abzubrechen
                        Process.Start(new ProcessStartInfo(Robo.SysExe("shutdown.exe"), $"/s /t {(Interactive ? 5 : 60)} /c \"{AppName}: Aufgabe abgeschlossen – der Computer wird heruntergefahren.\"")
                        { UseShellExecute = false, CreateNoWindow = true });
                        break;
                    case "Logoff":
                        Process.Start(new ProcessStartInfo(Robo.SysExe("shutdown.exe"), "/l") { UseShellExecute = false, CreateNoWindow = true });
                        break;
                    case "Lock":
                        LockWorkStation();
                        break;
                    case "Sleep":
                    case "Hibernate":
                        var state = action == "Sleep" ? PowerState.Suspend : PowerState.Hibernate;
                        await Task.Run(() => Application.SetSuspendState(state, false, false));
                        break;
                }
            }
            catch (Exception ex) { Log($">>> „{AfterText(action)}“ nicht möglich: {ex.Message}"); FlushOutput(); }
        }

        // =====================================================================
        //  Beim Programmstart: braucht eine geplante Aufgabe Aufmerksamkeit?
        // =====================================================================
        private async void CheckTasksOnStart()
        {
            try
            {
                if (!Directory.Exists(TaskProfileDir)) return;            // noch nie etwas geplant
                var tasks = await Task.Run(() => { try { return SchTasks.Query(); } catch (Exception dx) { Diag.Ignored(dx); return new List<PlannedTask>(); } });
                var notes = TaskWarnings(tasks, TaskProfileDir, DateTime.Now);
                if (notes.Count == 0 || busy || IsDisposed) return;
                Log();
                foreach (var n in notes) Log(">>> Achtung – " + n);
                Log("    Details und Protokolle: Ausführen › Geplante Aufgaben (Strg+G) › Verlauf");
                SetStatus(notes.Count == 1 ? "Achtung – " + notes[0] : $"Achtung – {notes.Count} geplante Aufgaben brauchen Aufmerksamkeit (Strg+G).", Theme.Warning);
            }
            catch (Exception dx) { Diag.Ignored(dx); }
        }

        /// <summary>Aufgaben, deren letzter Lauf fehlschlug oder die länger nicht gelaufen sind (doppelter Rhythmus + 1 Tag).</summary>
        internal static List<string> TaskWarnings(List<PlannedTask> tasks, string dir, DateTime now)
        {
            var notes = new List<string>();
            foreach (var t in tasks)
            {
                if (t.Disabled || t.Running) continue;
                var o = TaskOptions.Load(dir, t.Name);
                if (o != null && !o.WarnOnStart) continue;
                var h = TaskHistory.Load(TaskOptions.HistoryFor(dir, t.Name));
                var last = h.Runs.LastOrDefault(r => !r.DryRun);
                if (last != null ? !last.Ok : t.ResultFailed)
                {
                    notes.Add(last != null
                        ? $"Aufgabe „{t.Name}“: letzter Lauf am {last.StartTime:dd.MM.yyyy} um {last.StartTime:HH:mm} – {(last.ExitCode == 16 ? "nicht gestartet" : "mit Fehlern")} (Code {last.ExitCode})."
                        : $"Aufgabe „{t.Name}“: der letzte Lauf endete mit Fehlern.");
                    continue;
                }
                int interval = o?.Spec.IntervalDays() ?? 0;
                DateTime? when = last != null ? last.StartTime : t.LastRunTime();
                if (interval > 0 && when.HasValue && when.Value.Year > 2000 && (now - when.Value).TotalDays > 2 * interval + 1)
                    notes.Add($"Aufgabe „{t.Name}“ ist seit {(int)(now - when.Value).TotalDays} Tagen nicht gelaufen (zuletzt am {when.Value:dd.MM.yyyy}).");
            }
            return notes;
        }
    }
}
