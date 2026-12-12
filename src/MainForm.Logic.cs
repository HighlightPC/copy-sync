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
    // Ablauf-Logik (Robocopy starten, Zeitstempel, Dialoge). Die Oberfläche steht in MainForm.cs.
    public sealed partial class MainForm
    {
        // =====================================================================
        //  Einstellungen <-> Oberfläche
        // =====================================================================
        private static int IndexOf((string Key, string Text)[] items, string key)
        {
            for (int i = 0; i < items.Length; i++) if (items[i].Key == key) return i;
            return 0;
        }

        private static decimal Clamp(int v, int min, int max) => Math.Min(max, Math.Max(min, v));

        private Settings ReadUi() => new Settings
        {
            Source = tbSource.Text.Trim().Trim('"'),
            Destination = tbDest.Text.Trim().Trim('"'),
            Mode = rbMove.Checked ? "Move" : rbMirror.Checked ? "Mirror" : rbTwoWay.Checked ? "TwoWay" : "Copy",
            CopyFlags = CopyFlagItems[Math.Max(0, cbCopyFlags.SelectedIndex)].Key,
            DirTimes = chkDirTimes.Checked,
            FixDirTimes = chkFixDirTimes.Checked,
            FFT = chkFFT.Checked,
            DST = chkDST.Checked,
            Subdirs = SubdirItems[Math.Max(0, cbSubdirs.SelectedIndex)].Key,
            Threads = (int)numThreads.Value,
            Retries = (int)numRetries.Value,
            Wait = (int)numWait.Value,
            Restartable = chkZ.Checked,
            SkipOlder = chkXO.Checked,
            SkipJunctions = chkXJ.Checked,
            FileFilter = tbFilter.Text.Trim(),
            ExcludeFiles = tbExclFiles.Text.Trim(),
            ExcludeDirs = tbExclDirs.Text.Trim(),
            LogFile = tbLog.Text.Trim().Trim('"'),
            LogAppend = chkLogAppend.Checked,
            NoProgress = chkNP.Checked,
            SummaryOnly = chkSummary.Checked,
            ExtraArgs = tbExtra.Text.Trim(),
            Compress = chkCompress.Checked,
            Ipg = (int)numIpg.Value,
            RateMB = (int)numRate.Value,
            Unbuffered = chkUnbuffered.Checked,
            Priority = PriorityItems[Math.Max(0, cbPriority.SelectedIndex)].Key,
            RunHours = chkRunHours.Checked ? (ToRunHours(tbRhFrom.Text, tbRhTo.Text) ?? "") : "",
            MaxAgeDays = (int)numMaxAge.Value,
            MinAgeDays = (int)numMinAge.Value,
            MaxSizeMB = (int)numMaxSize.Value,
            MinSizeMB = (int)numMinSize.Value,
            Verify = VerifyItems[Math.Max(0, cbVerify.SelectedIndex)].Key,
            PreScan = chkPreScan.Checked,
            AfterRun = AfterRunItems[Math.Max(0, cbAfterRun.SelectedIndex)].Key,
            Versioning = chkVersions.Checked,
            VersionDir = tbVersionDir.Text.Trim().Trim('"').Length > 0 ? tbVersionDir.Text.Trim().Trim('"') : "_Versionen",
            VersionDays = (int)numVersionDays.Value,
            ReportMode = ReportItems[Math.Max(0, cbReport.SelectedIndex)].Key,
            ReportDir = reportDir,
            BackupMode = chkBackup.Checked,
            DeleteGuard = chkGuard.Checked,
            DeleteGuardPercent = (int)numGuard.Value,
            TwoWayDeletes = chkTwoWayDel.Checked,
            ShadowCopy = chkShadow.Checked,
        };

        /// <summary>"22:00" + "6:30" → "2200-0630"; ungültig → null.</summary>
        private static string ToRunHours(string from, string to)
        {
            string T(string t)
            {
                var m = System.Text.RegularExpressions.Regex.Match((t ?? "").Trim(), @"^(\d{1,2})(?::?(\d{2}))?$");
                if (!m.Success) return null;
                int h = int.Parse(m.Groups[1].Value), mi = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0;
                return h <= 23 && mi <= 59 ? $"{h:00}{mi:00}" : null;
            }
            string a = T(from), b = T(to);
            return a == null || b == null || a == b ? null : a + "-" + b;
        }

        private void ApplySettings(Settings s)
        {
            loading = true;
            try
            {
                tbSource.Text = s.Source;
                tbDest.Text = s.Destination;
                if (s.Mode == "Move") rbMove.Checked = true;
                else if (s.Mode == "Mirror") rbMirror.Checked = true;
                else if (s.Mode == "TwoWay") rbTwoWay.Checked = true;
                else rbCopy.Checked = true;
                cbCopyFlags.SelectedIndex = IndexOf(CopyFlagItems, s.CopyFlags);
                chkDirTimes.Checked = s.DirTimes;
                chkFixDirTimes.Checked = s.FixDirTimes;
                chkFFT.Checked = s.FFT;
                chkDST.Checked = s.DST;
                cbSubdirs.SelectedIndex = IndexOf(SubdirItems, s.Subdirs);
                numThreads.Value = Clamp(s.Threads, 0, 128);
                numRetries.Value = Clamp(s.Retries, 0, 9999);
                numWait.Value = Clamp(s.Wait, 0, 3600);
                chkZ.Checked = s.Restartable;
                chkXO.Checked = s.SkipOlder;
                chkXJ.Checked = s.SkipJunctions;
                tbFilter.Text = s.FileFilter;
                tbExclFiles.Text = s.ExcludeFiles;
                tbExclDirs.Text = s.ExcludeDirs;
                tbLog.Text = s.LogFile;
                chkLogAppend.Checked = s.LogAppend;
                chkNP.Checked = s.NoProgress;
                chkSummary.Checked = s.SummaryOnly;
                tbExtra.Text = s.ExtraArgs;
                chkCompress.Checked = s.Compress;
                numIpg.Value = Clamp(s.Ipg, 0, 60000);
                numRate.Value = Clamp(s.RateMB, 0, 100000);
                chkUnbuffered.Checked = s.Unbuffered;
                cbPriority.SelectedIndex = IndexOf(PriorityItems, s.Priority);
                bool rh = System.Text.RegularExpressions.Regex.IsMatch(s.RunHours ?? "", @"^\d{4}-\d{4}$");
                chkRunHours.Checked = rh;
                tbRhFrom.Text = rh ? s.RunHours.Substring(0, 2) + ":" + s.RunHours.Substring(2, 2) : "22:00";
                tbRhTo.Text = rh ? s.RunHours.Substring(5, 2) + ":" + s.RunHours.Substring(7, 2) : "06:00";
                numMaxAge.Value = Clamp(s.MaxAgeDays, 0, 36500);
                numMinAge.Value = Clamp(s.MinAgeDays, 0, 36500);
                numMaxSize.Value = Clamp(s.MaxSizeMB, 0, 10_000_000);
                numMinSize.Value = Clamp(s.MinSizeMB, 0, 10_000_000);
                cbVerify.SelectedIndex = IndexOf(VerifyItems, s.Verify);
                chkPreScan.Checked = s.PreScan;
                cbAfterRun.SelectedIndex = IndexOf(AfterRunItems, s.AfterRun);
                chkVersions.Checked = s.Versioning;
                tbVersionDir.Text = string.IsNullOrWhiteSpace(s.VersionDir) ? "_Versionen" : s.VersionDir;
                numVersionDays.Value = Clamp(s.VersionDays, 0, 36500);
                cbReport.SelectedIndex = IndexOf(ReportItems, s.ReportMode ?? "");
                reportDir = s.ReportDir ?? "";
                chkBackup.Checked = s.BackupMode;
                chkGuard.Checked = s.DeleteGuard;
                numGuard.Value = Clamp(s.DeleteGuardPercent, 1, 100);
                chkTwoWayDel.Checked = s.TwoWayDeletes;
                chkShadow.Checked = s.ShadowCopy;
                UpdateReportDirTip();
            }
            finally { loading = false; }
            UpdatePreview();
        }


        private void SaveLast(Settings s)
        {
            try { s.Save(CfgFile); } catch (Exception dx) { Diag.Ignored(dx); }
        }

        // =====================================================================
        //  Ausgabe / Status
        // =====================================================================
        /// <summary>Thread-sicher: Zeile in die Ausgabe schreiben (wird vom Timer übernommen).</summary>
        private void Log(string line = "") => outQueue.Enqueue(line);
        /// <summary>Löscht der laufende Auftrag im Ziel (Synchronisieren, /MIR, /PURGE)? Nur dann heißt „*EXTRA“ gelöscht.</summary>
        private bool runPurges;



        private DialogResult Msg(string text, MessageBoxIcon icon = MessageBoxIcon.Information,
                                 MessageBoxButtons buttons = MessageBoxButtons.OK,
                                 MessageBoxDefaultButton def = MessageBoxDefaultButton.Button1, string heading = null)
            => HpcDialog.Show(this, heading, text, icon, buttons, def);


        // =====================================================================
        //  Prüfung der Eingaben
        // =====================================================================
        private static string DriveHint(string p) =>
            System.Text.RegularExpressions.Regex.IsMatch(p, "^[A-Za-z]:") && Robo.IsAdmin()
                ? "\n\nHinweis: Das Programm läuft als Administrator – Windows zeigt dort die Netzlaufwerke (z. B. Z:) des Benutzers nicht. " +
                  "Extras › Netzlaufwerke einbinden versuchen, sonst den UNC-Pfad verwenden (\\\\Server\\Freigabe\\Ordner) oder ohne Administratorrechte starten."
                : "";

        private static string Validate(Settings s)
        {
            if (s.Source.Length == 0) return "Bitte einen Quellordner angeben.";
            if (s.Destination.Length == 0) return "Bitte einen Zielordner angeben.";
            if (s.MaxAgeDays > 0 && s.MinAgeDays > 0 && s.MinAgeDays >= s.MaxAgeDays)
                return "Dateialter: „nur älter als“ muss kleiner sein als „nur jünger als“ – sonst passt keine Datei.";
            if (s.MaxSizeMB > 0 && s.MinSizeMB > 0 && s.MinSizeMB >= s.MaxSizeMB)
                return "Dateigröße: „nur ab“ muss kleiner sein als „nur bis“ – sonst passt keine Datei.";
            if (!File.Exists(Robo.Exe)) return "robocopy.exe wurde nicht gefunden:\n" + Robo.Exe;
            if (s.BackupMode && !Robo.IsAdmin())
                return "Der Sicherungsmodus (/B) funktioniert nur, wenn HPC Copy&Sync als Administrator läuft.\n\n" +
                       "Datei › Als Administrator neu starten – oder den Sicherungsmodus unter Optionen › Kopieren ausschalten.";

            string src = Robo.NormalizePath(s.Source), dst = Robo.NormalizePath(s.Destination);
            if (!Directory.Exists(src)) return "Der Quellordner wurde nicht gefunden:\n" + src + DriveHint(src);

            var mDrive = System.Text.RegularExpressions.Regex.Match(dst, "^[A-Za-z]:");
            if (mDrive.Success && !Directory.Exists(mDrive.Value + "\\"))
                return $"Das Ziellaufwerk {mDrive.Value} wurde nicht gefunden." + DriveHint(dst);
            var mShare = System.Text.RegularExpressions.Regex.Match(dst, @"^\\\\[^\\]+\\[^\\]+");
            if (mShare.Success && !Directory.Exists(mShare.Value))
                return "Die Netzwerkfreigabe ist nicht erreichbar:\n" + mShare.Value;

            string badEntry = Robo.SwitchInLists(s);
            if (badEntry != null)
                return $"Im Dateifilter oder in den Ausschlüssen steht ein Schalter („{badEntry}“). Dort sind nur Namen und Muster erlaubt – Schalter gehören unter Optionen › Protokoll › „Weitere Parameter“.";

            // Vergleich über den „echten“ Pfad: Z:\Ordner und \\Server\Freigabe\Ordner können derselbe Ort sein
            string a = ComparePath(src), b = ComparePath(dst);
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return "Quelle und Ziel sind identisch.";
            if (s.Recurse && b.StartsWith(a, StringComparison.OrdinalIgnoreCase))
                return "Das Ziel liegt innerhalb der Quelle. Das würde zu einer Endlosschleife führen.";
            if (Robo.PurgesDestination(s) && a.StartsWith(b, StringComparison.OrdinalIgnoreCase))
                return "Die Quelle liegt innerhalb des Ziels. Spiegeln würde dabei andere Daten im Ziel löschen – abgebrochen.";
            if (s.LogFile.Length > 0)
            {
                string ld = Path.GetDirectoryName(s.LogFile);
                if (!string.IsNullOrEmpty(ld) && !Directory.Exists(ld)) return "Der Ordner für die Protokolldatei existiert nicht:\n" + ld;
            }
            return null;
        }

        // ---------------------------------------------------------------------
        //  Laufzustand (wird vom Timer in UpdateRunPanel angezeigt)
        // ---------------------------------------------------------------------
        private enum Phase { None, Collect, Versions, Scan, Copy, ApplyDirs, WatchDirs, Verify }
        private Phase phase;
        private RunTracker tracker;
        private ScanProgress scanProgress;   // Zwischenstand der laufenden Analyse (Ordner und Dateien)
        private bool runDry, paused;
        private bool preparing;        // Quelle/Ziel werden gerade im Hintergrund geprüft – so lange keinen zweiten Start annehmen
        private string runModeName = "";
        private DateTime pauseStart, copyStart;
        private TimeSpan pausedTotal, copyPausedBase;
        private int collectCount, verifyDone, verifyTotal, versionedNow, versionPlanned, versionOverwrites, failuresNow;
        private long verifyBytes;
        private NotifyIcon notify;

        private TimeSpan ActiveTime(DateTime since, TimeSpan pausedBase)
        {
            var t = DateTime.Now - since - (pausedTotal - pausedBase);
            if (paused) t -= DateTime.Now - pauseStart;
            return t < TimeSpan.Zero ? TimeSpan.Zero : t;
        }

        /// <summary>Zwischenstand einer Analyse („1.234 Ordner, 56.789 Dateien durchsucht  ·  “) – leer, solange nichts gezählt ist.</summary>
        private string ScanCounts()
        {
            var sp = scanProgress;
            if (sp == null) return "";
            var (dirs, files) = sp.Counts;
            if (dirs <= 0) return "";
            return (files == 1 ? $"{dirs:N0} Ordner, 1 Datei durchsucht" : $"{dirs:N0} Ordner, {files:N0} Dateien durchsucht") + "  ·  ";
        }

        private void Prog(string title, double pct, string detail, Color? color = null, string badge = "")
        {
            badge ??= "";
            if (jobLabel != null) badge = badge.Length == 0 ? jobLabel : jobLabel + "  ·  " + badge;
            runPanel.SetProgress(title, pct, detail, color, badge);
        }

        private void UpdateRunPanel()
        {
            if (!busy) return;
            try { UpdateRunPanelCore(); } finally { UpdateTaskbarBar(); }
        }

        private void UpdateRunPanelCore()
        {
            string run = "Laufzeit " + Fmt.Duration(ActiveTime(opStart, TimeSpan.Zero));
            if (phase != Phase.Copy && phase != Phase.Verify) { symPct = -1; symRate = 0; }
            Color? pc = paused ? Theme.Warning : (Color?)null;
            switch (phase)
            {
                case Phase.Collect:
                    Prog("Ordner-Zeitstempel der Quelle werden erfasst …", -1, $"{collectCount:N0} Ordner erfasst  ·  {run}");
                    break;
                case Phase.Versions:
                    Prog("Versionierung: Was würde gelöscht oder überschrieben?", -1, ScanCounts() + $"Betroffene Dateien kommen vorher in den Versionsordner  ·  {run}", null, "Versionen");
                    break;
                case Phase.Scan:
                    Prog("Analyse: Was ist zu tun?", -1, ScanCounts() + $"robocopy zählt Dateien und Größen – es wird nichts verändert  ·  {run}", null, "Vorab-Analyse");
                    break;
                case Phase.Copy:
                {
                    var t = tracker;
                    if (t == null) break;
                    var (files, bytes, extras, errors) = t.Snapshot();
                    bytes = t.Progress(runDry ? -1 : ProcessControl.WrittenBytes(proc), ioLogFactor);
                    var active = ActiveTime(copyStart, copyPausedBase);
                    double rate = active.TotalSeconds >= 2 ? bytes / active.TotalSeconds : 0;
                    var parts = new List<string>();
                    double pct = -1;
                    bool noFileList = runNoFileList;      // /NFL: robocopy nennt keine Dateien – nur die Bytes zählen
                    if (t.HasTotals)
                    {
                        pct = t.TotalBytes > 0 ? 100.0 * bytes / t.TotalBytes : 100.0 * files / Math.Max(1, t.TotalFiles);
                        pct = Math.Max(0, Math.Min(99, pct));
                        parts.Add(noFileList ? $"{t.TotalFiles:N0} Dateien" : $"{Math.Min(files, t.TotalFiles):N0} von {t.TotalFiles:N0} Dateien");
                        parts.Add($"{Fmt.Bytes(Math.Min(bytes, t.TotalBytes))} {L.T("von")} {Fmt.Bytes(t.TotalBytes)}");
                    }
                    else
                    {
                        parts.Add($"{files:N0} Dateien");
                        parts.Add(Fmt.Bytes(bytes));
                    }
                    if (rate > 0 && !runDry) parts.Add(Fmt.Bytes((long)rate) + "/s");
                    if (t.HasTotals && rate > 0 && !runDry && t.TotalBytes > bytes && active.TotalSeconds > 4)
                        parts.Add("Restzeit ca. " + Fmt.Duration(TimeSpan.FromSeconds((t.TotalBytes - bytes) / rate)));
                    if (extras > 0) parts.Add(RunTracker.ExtrasText(extras, runPurges, runDry));
                    if (errors > 0) parts.Add($"{errors:N0} Fehler");
                    parts.Add(run);
                    string title = paused ? "Angehalten – Fortsetzen mit F8" : runDry ? "Testlauf läuft …" : runModeName + " läuft …";
                    double now = rateMeter.Add(DateTime.Now, bytes, paused);
                    if (active.TotalSeconds >= 3) peakRate = Math.Max(peakRate, now);
                    symRate = now; symPct = pct;
                    if (t.HasTotals && !runDry)
                    {
                        // Tempokurve: Prozent, Tempo und Restzeit wie bisher, dazu das Tempo der letzten Sekunden
                        var extra = new List<string>();
                        if (extras > 0) extra.Add(RunTracker.ExtrasText(extras, runPurges, false));
                        if (errors > 0) extra.Add($"{errors:N0} Fehler");
                        if (rate > 0) extra.Add("Ø " + Fmt.Bytes((long)rate) + "/s " + L.T("seit Start"));
                        string lb = jobLabel ?? "";
                        runPanel.SetLive(new LiveInfo
                        {
                            Title = title, Badge = lb, Detail = string.Join("  ·  ", extra),
                            Percent = pct, Rate = now, AvgRate = rate, Peak = Math.Max(peakRate, now),
                            Bytes = bytes, TotalBytes = t.TotalBytes, Files = noFileList ? -1 : files, TotalFiles = t.TotalFiles,
                            Remaining = rate > 0 && t.TotalBytes > bytes && active.TotalSeconds > 4 ? TimeSpan.FromSeconds((t.TotalBytes - bytes) / rate) : (TimeSpan?)null,
                            Elapsed = ActiveTime(opStart, TimeSpan.Zero), Paused = paused, Color = ModeColors.For(runColorMode)
                        });
                    }
                    else Prog(title, pct, string.Join("  ·  ", parts), pc, runDry ? "nur anzeigen" : "");
                    break;
                }
                case Phase.ApplyDirs:
                    Prog("Ordner-Zeitstempel werden im Ziel gesetzt …", -1, run);
                    break;
                case Phase.WatchDirs:
                    Prog("Ordner-Zeitstempel werden nachkontrolliert …", -1, run + "  ·  wartet auf die Synchronisierung (höchstens 3 Minuten)");
                    break;
                case Phase.Verify:
                {
                    double pct = verifyTotal > 0 ? 100.0 * verifyDone / verifyTotal : -1;
                    symPct = Math.Min(99, pct); symRate = 0;
                    Prog("Kopierte Dateien werden geprüft …", Math.Min(99, pct),
                        $"{verifyDone:N0} von {verifyTotal:N0} Dateien  ·  {Fmt.Bytes(verifyBytes)} verglichen  ·  {run}", null, "Prüfung");
                    break;
                }
            }
        }

        // Ausgabe von robocopy steckt mit in seinen Schreib-Bytes: Fenster 1 Byte je Zeichen, Protokoll 1 bzw. Unicode 2 Bytes
        private int ioLogFactor = 1;
        private bool runNoFileList;            // Lauf mit /NFL: Dateizahl während des Kopierens unbekannt

        private void UpdatePauseUi()
        {
            bool can = busy && proc != null && phase == Phase.Copy;
            btnPause.Enabled = can;
            if (miPause != null) miPause.Enabled = can;
            btnPause.Text = L.T(paused ? "▶  Fortsetzen" : "‖  Pause");
        }

        private void TogglePause()
        {
            var p = proc;
            if (!busy || p == null || phase != Phase.Copy) return;
            try
            {
                if (!paused)
                {
                    ProcessControl.Suspend(p);
                    paused = true; pauseStart = DateTime.Now;
                    Log(">>> Angehalten – Fortsetzen mit F8 oder „Fortsetzen“.");
                    SetStatus("Angehalten.", Theme.Warning);
                }
                else
                {
                    ProcessControl.Resume(p);
                    paused = false; pausedTotal += DateTime.Now - pauseStart;
                    Log(">>> Fortgesetzt.");
                    SetStatus((runDry ? "Testlauf" : runModeName) + " läuft …");
                }
            }
            catch (Exception ex) { Msg("Anhalten/Fortsetzen ist nicht möglich:\n" + ex.Message, MessageBoxIcon.Warning); }
            UpdatePauseUi();
            UpdateRunPanel();
        }

        /// <summary>robocopy starten und auf das Ende warten. Jede Ausgabezeile geht an onLine (Hintergrund-Thread).</summary>
        private string runPriority = "Normal";

        /// <summary>
        /// Ohne /MT kopieren, wenn laut Vorab-Analyse nur wenige, große Dateien anstehen (höchstens 4, im Schnitt ab 256 MB).
        /// Nicht mit Protokolldatei (die Prozentzeilen landeten darin) und nicht, wenn /MT oder /NP unter „Weitere Schalter“ steht.
        /// </summary>
        private static bool UseFileProgress(List<string> args, long totalFiles, long totalBytes, Settings s)
        {
            if (totalFiles < 1 || totalFiles > 4 || totalBytes / totalFiles < 256L * 1024 * 1024) return false;
            if ((s.LogFile ?? "").Trim().Length > 0) return false;
            if (Robo.SplitExtra(s.ExtraArgs).Any(a => a.StartsWith("/MT", StringComparison.OrdinalIgnoreCase) || a.Equals("/NP", StringComparison.OrdinalIgnoreCase))) return false;
            return args.Any(a => a.StartsWith("/MT", StringComparison.OrdinalIgnoreCase) || a.Equals("/NP", StringComparison.OrdinalIgnoreCase));
        }

        private async Task<int> RunRobocopy(List<string> args, Action<string> onLine)
        {
            var enc = Robo.OemEncoding();
            var psi = new ProcessStartInfo(Robo.Exe, Robo.FormatArgs(args))
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = enc, StandardErrorEncoding = enc,
                WorkingDirectory = Environment.SystemDirectory
            };
            int code;
            using (var p = new Process { StartInfo = psi })
            {
                p.OutputDataReceived += (o, e) => { if (e.Data != null) onLine(e.Data); };
                p.ErrorDataReceived += (o, e) => { if (e.Data != null) onLine(e.Data); };
                p.Start();
                proc = p;
                // Priorität aus Optionen › Tempo – robocopy kennt dafür keinen Schalter
                try
                {
                    if (runPriority == "Low") p.PriorityClass = ProcessPriorityClass.BelowNormal;
                    else if (runPriority == "Idle") p.PriorityClass = ProcessPriorityClass.Idle;
                }
                catch (Exception dx) { Diag.Ignored(dx); }
                UpdatePauseUi();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                try { await Task.Run(() => p.WaitForExit()); }
                finally
                {
                    proc = null;
                    scanProgress = null;      // Zwischenstand gilt nur für diesen Aufruf
                    if (paused) { paused = false; pausedTotal += DateTime.Now - pauseStart; }
                    UpdatePauseUi();
                }
                code = p.ExitCode;
            }
            return code;
        }

        // =====================================================================
        //  Robocopy ausführen
        // =====================================================================
        /// <summary>Pfad zum Vergleichen: Netzlaufwerk als UNC, vollständig aufgelöst („..“, „/“), mit Trennzeichen am Ende.</summary>
        private static string ComparePath(string p)
        {
            try { p = NetShare.ToUnc(p) ?? p; } catch (Exception dx) { Diag.Ignored(dx); }
            if (Path.DirectorySeparatorChar == '\\') try { p = Path.GetFullPath(p.Replace('/', '\\')); } catch (Exception dx) { Diag.Ignored(dx); }
            return p.TrimEnd('\\', Robo.Sep) + Robo.Sep;
        }

        private async void StartRun(bool dryRun)
        {
            if (busy || queueRunning || preparing) return;
            if (chkRunHours.Checked && ToRunHours(tbRhFrom.Text, tbRhTo.Text) == null)
            {
                Msg("Das Zeitfenster ist ungültig. Bitte Uhrzeiten im Format hh:mm angeben, z. B. von 22:00 bis 06:00.", MessageBoxIcon.Warning);
                return;
            }
            var s = ReadUi();
            var (go, err) = await CheckPathsAsync(s, true);
            if (!go) return;
            if (err != null) { Msg(err, MessageBoxIcon.Warning); return; }

            string src = Robo.NormalizePath(s.Source), dst = Robo.NormalizePath(s.Destination);
            if (!dryRun)
            {
                string q = null;
                string rootWarn = Robo.IsRootPath(dst) ? "\n\nACHTUNG: Das Ziel ist ein komplettes Laufwerk bzw. eine komplette Freigabe!" : "";
                if (s.Mode == "Mirror" && s.Versioning)
                    q = $"SYNCHRONISIEREN: Dateien und Ordner im Ziel, die in der Quelle fehlen, werden aus dem Ziel entfernt – vorher aber nach „{s.VersionDir}“ verschoben (Versionen).\n\nQuelle:  {src}\nZiel:      {dst}{rootWarn}\n\nJetzt starten?";
                else if (s.Mode == "Mirror")
                    q = $"SPIEGELN: Alle Dateien und Ordner im Ziel, die in der Quelle nicht vorhanden sind, werden GELÖSCHT.\n\nQuelle:  {src}\nZiel:      {dst}{rootWarn}\n\nTipp: Vorher einen Testlauf (F6) machen oder unter Optionen › Sicherheit „Versionen aufheben“ einschalten.\n\nJetzt starten?";
                else if (s.Mode == "TwoWay")
                    q = "ABGLEICHEN: Beide Ordner werden auf denselben Stand gebracht. Bei Dateien, die es auf beiden Seiten gibt, gewinnt die neuere und überschreibt die ältere.\n" +
                        (s.TwoWayDeletes ? "Was seit dem letzten Abgleich auf einer Seite gelöscht wurde, wird auch auf der anderen " + (s.Versioning ? $"entfernt (vorher nach „{s.VersionDir}“ verschoben)." : "GELÖSCHT.")
                                         : "Es wird nichts gelöscht.") +
                        $"\n\nQuelle:  {src}\nZiel:      {dst}\n\nTipp: Die Vorschau (Umschalt+F6) zeigt vorher, was passiert.\n\nJetzt starten?";
                else if (s.Mode == "Move")
                    q = $"VERSCHIEBEN: Die Dateien werden nach dem Kopieren in der QUELLE gelöscht.\n\nQuelle:  {src}\nZiel:      {dst}\n\nJetzt starten?";
                // Löschende Schalter unter „Weitere Parameter“ (z. B. aus einem fremden Profil): immer nachfragen, nicht abschaltbar
                bool hiddenPurge = s.Mode != "Mirror" && Robo.PurgesDestination(s), hiddenMove = s.Mode != "Move" && Robo.DeletesSource(s);
                if (hiddenPurge || hiddenMove)
                {
                    string w = "ACHTUNG: Unter „Weitere Parameter“ steht ein Schalter, der Dateien löscht:\n\n" +
                               (hiddenPurge ? "• /MIR bzw. /PURGE – im ZIEL wird gelöscht, was in der Quelle fehlt.\n" : "") +
                               (hiddenMove ? "• /MOV bzw. /MOVE – die Dateien werden nach dem Kopieren in der QUELLE gelöscht.\n" : "") +
                               $"\nQuelle:  {src}\nZiel:      {dst}\n\nTrotzdem starten?";
                    if (Msg(w, MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                }
                // Rückfrage abschaltbar (Extras › Einstellungen) – außer wenn auf ein ganzes Laufwerk synchronisiert wird
                bool ask = prefs.ConfirmStart || (s.Mode == "Mirror" && rootWarn.Length > 0);
                if (q != null && prefs.ConfirmStart) q += "\n\n(Diese Rückfrage lässt sich unter Extras › Einstellungen abschalten.)";
                if (q != null && ask && Msg(q, MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            }
            SaveLast(s);
            BeginRunSet();
            RunOutcome o;
            interactiveRun = true;
            try { o = await ExecuteRun(s, dryRun); }
            finally { interactiveRun = false; }
            if (!dryRun) await AutoReport();
            AfterRun(s, dryRun, o.Status, o.Color, o.Duration, false);
        }

        /// <summary>Ergebnis eines Laufs – für Warteschlange, Befehlszeile und Benachrichtigung.</summary>
        private sealed class RunOutcome
        {
            public int Code = -1, VerifyProblems;
            public string Status = "";
            public Color Color = Theme.Success;
            public TimeSpan Duration;
            public bool Stopped;
            public RoboSummary Sum;
            public int ExitCode => CliOptions.ExitCodeFor(Code, Stopped, VerifyProblems);
        }

        /// <summary>Führt einen Auftrag aus – ohne Rückfragen (Prüfung und Bestätigung macht der Aufrufer).</summary>
        private async Task<RunOutcome> ExecuteRun(Settings s, bool dryRun)
        {
            var o = new RunOutcome();
            if (s.TwoWay) await ExecuteTwoWay(s, dryRun, o);
            else await ExecuteRunCore(s, dryRun, o);
            return o;
        }

        // ---------------------------------------------------------------------
        //  Ordner-Zeitstempel: Auszug protokollieren, gegenlesen und – bei synchronisierten Zielen (OneDrive) – nachhalten.
        //  OneDrive und ähnliche Dienste fassen neue Ordner nach dem Kopieren an; der Ordner bekommt dabei das aktuelle Datum.
        //  Deshalb werden die Ordner noch eine Weile kontrolliert und das Datum der Quelle bei Bedarf erneut gesetzt.
        // ---------------------------------------------------------------------
        private System.Threading.CancellationTokenSource dirWatch;

        private async Task FollowUpDirTimes(List<DirTime> dirTimes, string dst)
        {
            var de = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
            var sample = dirTimes.Where(d => d.Depth == 1).Take(4).ToList();
            if (sample.Count == 0) sample = dirTimes.Take(1).ToList();
            Log("    z. B. " + string.Join("  ·  ", sample.Select(d =>
                $"„{(d.Rel.Length == 0 ? Path.GetFileName(dst.TrimEnd('\\', '/')) : d.Rel)}“ {d.W.ToLocalTime().ToString("dd.MM.yyyy HH:mm", de)}")));

            var changed = await Task.Run(() => Robo.ChangedDirTimes(dirTimes, dst));
            string cloud = CloudSync.Provider(dst);
            if (cloud == null)
            {
                if (changed.Count > 0)
                    Log($">>> Hinweis: {changed.Count:N0} Ordner zeigen im Ziel ein anderes Änderungsdatum als in der Quelle – das Ziel speichert das Ordnerdatum nicht genau, oder ein anderes Programm hat die Ordner gleich wieder verändert.");
                return;
            }
            int minutes = prefs.CloudWatchMinutes <= 0 ? 0 : cliMode ? 3 : prefs.CloudWatchMinutes;
            if (minutes <= 0)
            {
                Log($">>> Ziel in {cloud}: Die Synchronisierung kann das Ordnerdatum nachträglich ändern. Die Nachkontrolle ist ausgeschaltet (Extras › Einstellungen).");
                return;
            }
            Log($">>> Ziel in {cloud}: Die Synchronisierung ändert das Ordnerdatum oft nachträglich. Es wird bis zu {minutes} Minuten kontrolliert und bei Bedarf neu gesetzt" + (cliMode ? "." : " – Programm so lange geöffnet lassen."));
            dirWatch?.Cancel();
            dirWatch = new System.Threading.CancellationTokenSource();
            var watch = WatchDirTimes(dirTimes, dst, cloud, dirWatch.Token);
            if (cliMode) { phase = Phase.WatchDirs; SetStatus("Ordner-Zeitstempel werden nachkontrolliert …"); }
            if (cliMode) await watch;        // mit /beenden würde das Programm sonst schließen, bevor die Synchronisierung zugreift
        }

        /// <summary>Protokolliert, wie oft der Status „synchronisiert“ nach einer Datumsänderung wiederhergestellt wurde.</summary>
        private void LogKeeper(string cloud, CloudState.Keeper keep)
        {
            if (keep == null) return;
            if (keep.Restored > 0) Log($">>> {cloud}-Status: {keep.Restored:N0} Ordner nach dem Setzen des Datums wieder als synchronisiert gekennzeichnet.");
            if (keep.Failed > 0) Log($">>> {cloud}-Status: bei {keep.Failed:N0} Ordnern ließ sich „synchronisiert“ nicht wieder setzen (Windows-Fehler 0x{keep.LastError:X8}).");
        }

        private async Task WatchDirTimes(List<DirTime> list, string dst, string cloud, System.Threading.CancellationToken ct)
        {
            // Befehlszeile/Aufgabe: höchstens 3 Minuten bzw. bis 45 s Ruhe. Im Fenster: bis zu 30 Minuten bzw. bis 10 Minuten Ruhe.
            int maxSeconds = cliMode ? 180 : Math.Max(1, prefs.CloudWatchMinutes) * 60, quietSeconds = cliMode ? 45 : Math.Min(600, maxSeconds / 2);
            int[] steps = { 4, 8, 15, 30 };
            var tries = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int restored = 0, round = 0, stubborn = 0;
            var keep = CloudState.Available ? new CloudState.Keeper() : null;
            DateTime start = DateTime.UtcNow, lastChange = start;
            try
            {
                while (true)
                {
                    await Task.Delay(TimeSpan.FromSeconds(steps[Math.Min(round++, steps.Length - 1)]), ct);
                    var changed = await Task.Run(() => Robo.ChangedDirTimes(list, dst));
                    ct.ThrowIfCancellationRequested();
                    var todo = changed.Where(e => !tries.TryGetValue(e.Rel, out int n) || n < 5).ToList();
                    stubborn = changed.Count - todo.Count;
                    if (todo.Count > 0)
                    {
                        foreach (var e in todo) tries[e.Rel] = tries.TryGetValue(e.Rel, out int n) ? n + 1 : 1;
                        var r = await Task.Run(() => Robo.ApplyDirTimes(todo, dst, l => Log(l), null, keep));
                        restored += r.ok;
                        lastChange = DateTime.UtcNow;
                        Log($">>> {cloud} hat das Datum von {todo.Count:N0} Ordner{(todo.Count == 1 ? "" : "n")} geändert – erneut aus der Quelle gesetzt.");
                        if (!busy) SetStatus($"Ordner-Zeitstempel nach dem {cloud}-Abgleich erneut gesetzt ({todo.Count:N0}).", Theme.Success);
                    }
                    if ((DateTime.UtcNow - start).TotalSeconds >= maxSeconds || (DateTime.UtcNow - lastChange).TotalSeconds >= quietSeconds) break;
                    if (cliMode && stopRequested) break;
                }
            }
            catch (OperationCanceledException) { return; }
            if (keep != null)
            {
                // Ordner, deren Inhalt fertig synchronisiert ist, die aber wegen der Datumsänderung noch „ausstehend“ zeigen
                var dirs = list.OrderByDescending(e => e.Depth).Select(e => Robo.JoinRel(dst, e.Rel)).ToList();
                var sr = await Task.Run(() => CloudState.Settle(dirs, () => ct.IsCancellationRequested));
                if (ct.IsCancellationRequested) return;
                LogKeeper(cloud, keep);
                Log(CloudState.Describe(cloud, sr));
                if (sr.Pending > 0) Log("    Später nachholen: Extras › Cloud-Status der Zielordner bereinigen.");
            }
            Log(restored == 0 ? $">>> Nachkontrolle der Ordner-Zeitstempel beendet: {cloud} hat nichts verändert."
                              : $">>> Nachkontrolle der Ordner-Zeitstempel beendet: {restored:N0}-mal das Datum der Quelle wiederhergestellt.");
            if (stubborn > 0)
                Log($">>> Hinweis: {stubborn:N0} Ordner ändert {cloud} immer wieder – dort bleibt das Datum der Synchronisierung.");
        }

        /// <summary>Kein Mensch am Bildschirm, der Rückfragen beantworten könnte (Befehlszeile, Aufgabe, Warteschlange, Überwachung).</summary>
        private bool Unattended => cliMode || queueRunning || watchRunning;
        private bool chainMore;          // Abgleich: nach diesem Durchgang folgt noch einer – Fenster nicht schließen
        private string passLabel;        // Abgleich: Bezeichnung des Durchgangs statt der Betriebsart

        private async Task ExecuteRunCore(Settings s0, bool dryRun, RunOutcome outcome)
        {
            // Schattenkopie: die Quelle wird über einen Schnappschuss gelesen – auch geöffnete Dateien sind dann lesbar
            var s = s0;
            ShadowCopy shadow = null;
            string shadowNote = null;
            if (s0.ShadowCopy && !dryRun)
            {
                if (s0.Mode == "Move") shadowNote = "Schattenkopie: beim Verschieben nicht möglich – die Quelle wird direkt gelesen.";
                else
                {
                    SetBusy(true);
                    phase = Phase.Collect;
                    SetStatus("Schattenkopie der Quelle wird angelegt …");
                    var made = await Task.Run(() => ShadowCopy.Create(s0.Source));
                    if (made.shadow != null)
                    {
                        shadow = made.shadow;
                        s = s0.Clone();
                        s.Source = shadow.SourcePath;
                        shadowNote = $"Schattenkopie von {shadow.Volume} angelegt – die Quelle wird daraus gelesen, auch geöffnete Dateien.";
                    }
                    else shadowNote = ">>> Schattenkopie nicht möglich: " + made.error + " Es wird ohne Schattenkopie kopiert – geöffnete Dateien können fehlen.";
                }
            }
            string src = Robo.NormalizePath(s.Source), dst = Robo.NormalizePath(s.Destination);
            var args = Robo.BuildArgs(s, dryRun);
            string modeName = passLabel ?? Robo.ModeName(s.Mode);
            runDry = dryRun; runModeName = modeName; paused = false;
            runColorMode = passLabel != null ? "TwoWay" : s.Mode;
            collectCount = verifyDone = verifyTotal = versionedNow = versionPlanned = versionOverwrites = failuresNow = 0; verifyBytes = 0;
            tracker = null;

            dirWatch?.Cancel();          // Nachkontrolle eines früheren Laufs beenden
            var collectCancel = new System.Threading.CancellationTokenSource();
            SetBusy(true);
            stopRequested = false;
            Log();
            Log(new string('=', 90));
            Log($"{opStart:dd.MM.yyyy HH:mm:ss}   {modeName}{(dryRun ? "   –   TESTLAUF: es wird nichts verändert" : "")}");
            Log("robocopy " + Robo.FormatArgs(args));
            Log(new string('=', 90));
            if (shadowNote != null) Log(shadowNote);
            runPriority = string.IsNullOrEmpty(s.Priority) ? "Normal" : s.Priority;
            if (runPriority != "Normal") Log($"Tempo: robocopy läuft mit {(runPriority == "Idle" ? "Leerlauf-Priorität" : "niedriger Priorität")} – andere Programme haben Vorrang.");
            if (s.RateMB > 0)
                Log(Robo.IoRateSupported ? $"Tempo: begrenzt auf {s.RateMB:N0} MB/s (/IoRate) – robocopy kopiert mit einem Thread."
                                         : $"Tempo: begrenzt auf etwa {s.RateMB:N0} MB/s – dieses robocopy kennt /IoRate noch nicht, die Bremse läuft über /IPG:{Robo.IpgForRate(s.RateMB)}.");

            string statusText = "";
            Color color = Theme.Success;
            int code = -1;
            RoboSummary sum = null;
            VerifyResult ver = null;
            (int ok, int fail, int missing)? dirResult = null;
            string verifySkip = "";
            try
            {
                // 1) Ordner-Zeitstempel der Quelle merken
                //    Läuft im Hintergrund weiter, während robocopy für Versionierung/Analyse die Quelle nur liest –
                //    so wird der Ordnerbaum nicht mehr nacheinander, sondern gleichzeitig durchsucht.
                List<DirTime> dirTimes = null;
                Task<List<DirTime>> collectTask = null;
                if (!dryRun && s.DirTimes && s.FixDirTimes)
                {
                    phase = Phase.Collect;
                    SetStatus("Ordner-Zeitstempel der Quelle werden erfasst …");
                    var prog = new Progress<int>(n => collectCount = n);
                    var xd = new PatternSet(Robo.SplitList(s.ExcludeDirs));
                    bool recurse = s.Recurse;
                    var cc = collectCancel;
                    collectTask = Task.Run(() => Robo.CollectDirTimes(src, recurse, xd, () => stopRequested || cc.IsCancellationRequested, prog));
                }
                // false = abgebrochen. Muss fertig sein, bevor irgendetwas verändert wird (Versionen verschieben, Kopieren).
                async Task<bool> FinishCollect()
                {
                    if (collectTask == null || dirTimes != null) return true;
                    if (!collectTask.IsCompleted) { phase = Phase.Collect; SetStatus("Ordner-Zeitstempel der Quelle werden erfasst …"); }
                    var got = await collectTask;
                    if (stopRequested || got == null)
                    {
                        Log(">>> Abgebrochen.");
                        statusText = "Abgebrochen."; color = Theme.Warning;
                        return false;
                    }
                    if (Robo.IsRootPath(dst)) got.RemoveAt(0); // Stamm eines Laufwerks/einer Freigabe nicht anfassen
                    dirTimes = got;
                    Log($"Ordner-Zeitstempel der Quelle erfasst: {dirTimes.Count:N0} Ordner");
                    return true;
                }
                RoboSummary listSum = null;      // Summen aus dem Versionierungs-Durchlauf – ersetzen die Vorab-Analyse

                // Löschbremse: bevor im Ziel etwas gelöscht wird, prüfen, ob auffällig viel wegfiele
                bool purges = Robo.PurgesDestination(s), guardDone = false;
                runPurges = purges;
                bool GuardOk(RoboSummary x)
                {
                    if (guardDone || !purges || !s.DeleteGuard || x == null || !x.Valid) return true;
                    guardDone = true;
                    var g = DeleteGuard.Check(x, s.DeleteGuardPercent);
                    if (!g.Hit) return true;
                    string what = DeleteGuard.Describe(g, false);
                    Log(">>> LÖSCHBREMSE: " + what);
                    if (dryRun) { Log(">>> Im echten Lauf wird an dieser Stelle nachgefragt; ein Lauf ohne Bediener (Aufgabe, Warteschlange) bricht ab."); return true; }
                    if (ConfirmGuard(what, src, dst)) { Log(">>> Löschbremse: vom Benutzer bestätigt – es wird fortgefahren."); return true; }
                    Log(">>> Nicht gestartet – es wurde nichts gelöscht und nichts kopiert.");
                    statusText = "Nicht gestartet – Löschbremse: zu viele Löschungen."; color = Theme.Error;
                    return false;
                }
                async Task<bool> EnsureGuard(RoboSummary known)
                {
                    if (guardDone || !purges || !s.DeleteGuard) return true;
                    var x = known;
                    if (x == null || !x.Valid)
                    {
                        phase = Phase.Scan;
                        SetStatus("Löschbremse: Analyse läuft …");
                        var gl = new List<string>();
                        var gsp = scanProgress = new ScanProgress();
                        int gc = await RunRobocopy(Robo.BuildScanArgs(s), l => { if (!gsp.Feed(l)) lock (gl) gl.Add(l); });
                        if (stopRequested)
                        {
                            Log(">>> Abgebrochen.");
                            statusText = "Abgebrochen."; color = Theme.Warning;
                            return false;
                        }
                        x = RoboSummary.Parse(gl);
                        if (!x.Valid || gc >= 16)
                        {
                            guardDone = true;
                            Log(">>> Löschbremse: Die Analyse war nicht auswertbar – es wird ohne diese Prüfung fortgefahren.");
                            return true;
                        }
                    }
                    return GuardOk(x);
                }

                // 1b) Versionierung: was gelöscht oder überschrieben würde, vorher in den Versionsordner
                if (s.Versioning)
                {
                    phase = Phase.Versions;
                    SetStatus("Versionierung: betroffene Dateien werden ermittelt …");
                    var vLines = new List<string>();
                    var vsp = scanProgress = new ScanProgress();
                    int vCode = await RunRobocopy(Versioner.BuildListArgs(s), l => { vsp.Feed(l); lock (vLines) vLines.Add(l); });
                    if (stopRequested)
                    {
                        Log(">>> Abgebrochen.");
                        statusText = "Abgebrochen."; color = Theme.Warning;
                        return;
                    }
                    if (vCode >= 16)
                    {
                        Log(">>> Versionierung nicht möglich: robocopy konnte Quelle/Ziel nicht auflisten (Exitcode " + vCode + ").");
                        Log(">>> Lauf abgebrochen, damit nichts ohne Sicherung gelöscht oder überschrieben wird.");
                        statusText = "Abgebrochen – Versionierung nicht möglich."; color = Theme.Error;
                        return;
                    }
                    List<string> vCopy;
                    lock (vLines) vCopy = vLines.ToList();
                    // Die Zusammenfassung am Ende liefert zugleich die Summen für Prozent und Restzeit
                    int cut = vCopy.FindLastIndex(l => l != null && l.TrimStart().StartsWith("---"));
                    if (cut >= 0 && cut >= vCopy.Count - 40)
                    {
                        var parsed = RoboSummary.Parse(vCopy.Skip(cut));
                        if (parsed.Valid) listSum = parsed;
                        vCopy.RemoveRange(cut, vCopy.Count - cut);
                    }
                    if (!dryRun && !await EnsureGuard(listSum)) return;
                    if (dryRun) GuardOk(listSum);
                    var vplan = await Task.Run(() => Versioner.Parse(vCopy, src, dst));
                    string vroot = s.VersionRoot();
                    versionPlanned = vplan.Items.Count; versionOverwrites = vplan.Overwritten;
                    string what = DescribeVersions(vplan);
                    if (vplan.Items.Count == 0) Log("Versionierung: Im Ziel wird nichts gelöscht oder überschrieben.");
                    else if (dryRun) Log($">>> Versionierung: {what} kämen vorher nach {Robo.JoinRel(vroot, "<Datum_Uhrzeit>")}");
                    else
                    {
                        if (!await FinishCollect()) return;
                        phase = Phase.Versions;
                        string stampDir = Robo.JoinRel(vroot, opStart.ToString(Versioner.StampFormat));
                        SetStatus("Versionen werden gesichert …");
                        var mv = await Task.Run(() => Versioner.Move(vplan, dst, stampDir, () => stopRequested));
                        foreach (var m in mv.messages) Log(m);
                        if (mv.moved > 200) Log($"    … und {mv.moved - 200:N0} weitere");
                        versionedNow = mv.moved;
                        Log($">>> Versionierung: {what} nach {stampDir} verschoben" + (mv.failed > 0 ? $" – {Pl(mv.failed, "Fehler", "Fehler")}" : ""));
                        if (mv.failed > 0 || stopRequested)
                        {
                            Log(">>> Lauf abgebrochen, damit nichts ohne Sicherung gelöscht oder überschrieben wird. Bereits versionierte Dateien liegen im Versionsordner.");
                            statusText = stopRequested ? "Abgebrochen." : "Abgebrochen – Versionierung unvollständig, nichts gelöscht.";
                            color = stopRequested ? Theme.Warning : Theme.Error;
                            return;
                        }
                    }
                }

                // 2) Vorab-Analyse für Prozent und Restzeit – auch mit „Nur Zusammenfassung“ (/NFL /NDL): Die Analyse listet ohnehin
                //    keine Dateien auf, und ohne Summen gäbe es weder die Tempokurve noch das Kopieren ohne /MT bei wenigen großen Dateien.
                long totalFiles = 0, totalBytes = 0;
                if (!dryRun && s.PreScan && listSum != null)
                {
                    totalFiles = listSum.FilesCopied; totalBytes = listSum.BytesCopied;
                    Log($"Analyse: {totalFiles:N0} Dateien ({Fmt.Bytes(totalBytes)}) zu kopieren, {listSum.FilesSkipped:N0} bereits aktuell");
                }
                else if (!dryRun && s.PreScan)
                {
                    phase = Phase.Scan;
                    SetStatus("Analyse läuft …");
                    var scanLines = new List<string>();
                    var ssp = scanProgress = new ScanProgress();
                    int scanCode = await RunRobocopy(Robo.BuildScanArgs(s), l => { if (!ssp.Feed(l)) lock (scanLines) scanLines.Add(l); });
                    if (stopRequested)
                    {
                        Log(">>> Abgebrochen.");
                        statusText = "Abgebrochen."; color = Theme.Warning;
                        return;
                    }
                    var scan = RoboSummary.Parse(scanLines);
                    if (scan.Valid && scanCode < 16 && !GuardOk(scan)) return;
                    if (scan.Valid && scanCode < 16)
                    {
                        totalFiles = scan.FilesCopied; totalBytes = scan.BytesCopied;
                        Log($"Analyse: {totalFiles:N0} Dateien ({Fmt.Bytes(totalBytes)}) zu kopieren, {scan.FilesSkipped:N0} bereits aktuell" +
                            (s.Mode == "Mirror" && scan.FilesExtra > 0 ? $", {scan.FilesExtra:N0} im Ziel zu löschen" : ""));
                    }
                    else Log("Analyse nicht auswertbar – Fortschritt wird ohne Prozentangabe angezeigt.");
                }

                // 2b) WebDAV-Laufwerk: Windows begrenzt dort die Dateigröße – vorab sagen, statt 13-mal Fehler 223 abzuwarten
                bool davSrc = false, davDst = false;
                if (!dryRun) (davSrc, davDst) = await Task.Run(() => (WebDav.IsDav(src), WebDav.IsDav(dst)));
                if (davSrc || davDst)
                {
                    long davLimit = WebDav.Limit();
                    phase = Phase.Scan;
                    SetStatus("WebDAV-Laufwerk: Dateigrößen werden geprüft …");
                    var dl = new List<string>();
                    var dsp = scanProgress = new ScanProgress();
                    int dc = await RunRobocopy(WebDav.OversizeArgs(s, davLimit), l => { if (!dsp.Feed(l)) lock (dl) dl.Add(l); });
                    if (stopRequested)
                    {
                        Log(">>> Abgebrochen.");
                        statusText = "Abgebrochen."; color = Theme.Warning;
                        return;
                    }
                    var big = RoboSummary.Parse(dl);
                    string which = davSrc && davDst ? "Quelle und Ziel sind WebDAV-Laufwerke" : davSrc ? "Die Quelle ist ein WebDAV-Laufwerk" : "Das Ziel ist ein WebDAV-Laufwerk";
                    if (big.Valid && dc < 16 && big.FilesCopied > 0)
                    {
                        string what = $"{which}: {Pl(big.FilesCopied, "Datei ist", "Dateien sind")} größer als {Fmt.Bytes(davLimit)} ({Fmt.Bytes(big.BytesCopied)} insgesamt) und lassen sich so nicht kopieren.";
                        Log(">>> WARNUNG: " + what);
                        Log("    " + WebDav.Advice(davLimit));
                        if (!(Unattended && !interactiveRun) &&
                            Msg(what + "\n\n" + WebDav.Advice(davLimit) + "\n\nTrotzdem starten? Die kleineren Dateien werden kopiert, die zu großen als Fehler gemeldet.",
                                MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2, "WebDAV: Dateien zu groß") != DialogResult.Yes)
                        {
                            Log(">>> Nicht gestartet – es wurde nichts kopiert.");
                            statusText = "Nicht gestartet – Dateien zu groß für das WebDAV-Laufwerk."; color = Theme.Warning;
                            return;
                        }
                    }
                    else Log($"{which} – Windows erlaubt dort höchstens {Fmt.Bytes(davLimit)} je Datei. Keine der Dateien ist größer.");
                }

                // 3) Robocopy
                if (!dryRun && !await EnsureGuard(null)) return;
                if (!await FinishCollect()) return;
                // Wenige große Dateien (z. B. ein Backup-Abbild): /MT bringt dafür nichts, verbirgt aber den Fortschritt
                // innerhalb der Datei – die Anzeige bliebe bis zum Ende bei 0 %. Dann ohne /MT und /NP kopieren.
                if (!dryRun && UseFileProgress(args, totalFiles, totalBytes, s))
                {
                    args.RemoveAll(a => a.StartsWith("/MT", StringComparison.OrdinalIgnoreCase) || a.Equals("/NP", StringComparison.OrdinalIgnoreCase));
                    Log(totalFiles == 1
                        ? "Eine große Datei: Es wird ohne /MT kopiert, damit der Fortschritt innerhalb der Datei sichtbar ist."
                        : $"{totalFiles:N0} große Dateien: Es wird ohne /MT kopiert, damit der Fortschritt innerhalb der Dateien sichtbar ist.");
                }
                runNoFileList = args.Any(a => a.Equals("/NFL", StringComparison.OrdinalIgnoreCase));
                tracker = new RunTracker(src, totalFiles, totalBytes)
                {
                    LinesBeforeCopy = !args.Any(a => a.StartsWith("/MT", StringComparison.OrdinalIgnoreCase))
                };
                // Ausgabe geht an das Fenster (1 Byte je Zeichen) und ggf. in die Protokolldatei (Unicode 2 Bytes)
                ioLogFactor = 1 + (args.Any(a => a.StartsWith("/UNILOG", StringComparison.OrdinalIgnoreCase)) ? 2
                                 : args.Any(a => a.StartsWith("/LOG", StringComparison.OrdinalIgnoreCase)) ? 1 : 0);
                var tr = tracker;
                var fc = new FailureCollector(src, dst);
                phase = Phase.Copy;
                copyStart = DateTime.Now; copyPausedBase = pausedTotal;
                runPanel.ResetLive(); rateMeter.Reset(); peakRate = 0;
                SetStatus(dryRun ? "Testlauf läuft …" : modeName + " läuft …");
                try { code = await RunRobocopy(args, l => { if (!RunTracker.IsProgressLine(l)) Log(RunTracker.Pretty(l)); tr.Feed(l); fc.Feed(l); }); }
                catch (Exception ex)
                {
                    Log(">>> robocopy konnte nicht gestartet werden: " + ex.Message);
                    statusText = "Start fehlgeschlagen."; color = Theme.Error;
                    return;
                }
                tr.Finish();
                sum = RoboSummary.Parse(tr.Tail());
                if (dryRun) GuardOk(sum);
                var failed = fc.Finish();
                if (!dryRun) AddFailures(failed, s0);

                Log();
                if (stopRequested)
                {
                    Log(limitHit ? ">>> Angehalten – das Zeitlimit der Aufgabe ist erreicht." : ">>> Vom Benutzer abgebrochen.");
                    statusText = "Abgebrochen."; color = Theme.Warning;
                }
                else
                {
                    string desc = Robo.ExitCodeText(code);
                    Log($">>> Robocopy beendet – Exitcode {code}: {desc}");
                    if (sum.Valid)
                        Log($">>> Ergebnis: {Pl(sum.FilesCopied, "Datei", "Dateien")} {(dryRun ? "zu kopieren" : "kopiert")} ({Fmt.Bytes(sum.BytesCopied)})  ·  {sum.FilesSkipped:N0} bereits aktuell  ·  {sum.FilesFailed:N0} Fehler");
                    statusText = (dryRun ? "Testlauf fertig – " : "Fertig – ") + desc;
                    if (dryRun && code >= 0 && code < 8 && sum.Valid)
                    {
                        long wouldDelete = Math.Max(sum.FilesExtra, tr.Extras);
                        statusText = "Testlauf fertig – " + (sum.FilesCopied == 0 ? "nichts zu kopieren, alles aktuell" : Pl(sum.FilesCopied, "Datei würde", "Dateien würden") + " kopiert") +
                                     (s.Versioning && versionPlanned > 0 ? ", " + Pl(versionPlanned, "Eintrag käme", "Einträge kämen") + " vorher in den Versionsordner"
                                     : s.Mode == "Mirror" && wouldDelete > 0 ? ", " + Pl(wouldDelete, "Datei würde", "Dateien würden") + " im Ziel gelöscht" : "") + ".";
                    }
                    if (code >= 8 || code < 0) color = Theme.Error;
                    int tooBig = failed.Count(f => f.Code == 223);
                    if (tooBig > 0)
                    {
                        Log($">>> Fehler 223 bei {Pl(tooBig, "Datei", "Dateien")}: Die Datei ist für das Laufwerk zu groß. Erneut versuchen hilft hier nicht.");
                        Log("    " + (davSrc || davDst || failed.Any(f => f.Code == 223 && WebDav.IsDavUnc(f.Path))
                            ? WebDav.Advice(WebDav.Limit())
                            : "Häufigste Ursache ist ein WebDAV-Laufwerk (Windows begrenzt dort die Dateigröße, meist auf 50 MB, höchstens 4 GB) – dann die Freigabe über SMB verbinden. Bei FAT32-Datenträgern liegt die Grenze bei 4 GB je Datei."));
                    }
                }

                // 4) Ordner-Zeitstempel im Ziel wiederherstellen
                if (dirTimes != null && (stopRequested || (code >= 0 && code < 16)))
                {
                    phase = Phase.ApplyDirs;
                    SetStatus("Ordner-Zeitstempel werden im Ziel gesetzt …");
                    string cloudName = CloudSync.Provider(dst);
                    var keep = cloudName != null && CloudState.Available ? new CloudState.Keeper() : null;
                    var r = await Task.Run(() => Robo.ApplyDirTimes(dirTimes, dst, l => Log(l), null, keep));
                    dirResult = r;
                    Log($">>> Ordner-Zeitstempel aus der Quelle übernommen: {r.ok:N0} Ordner" + (r.fail > 0 ? $", {r.fail:N0} Fehler" : "") + (r.missing > 0 ? $", {r.missing:N0} nicht im Ziel vorhanden" : ""));
                    if (r.fail > 0 && color == Theme.Success) color = Theme.Warning;
                    LogKeeper(cloudName, keep);
                    if (r.ok > 0) await FollowUpDirTimes(dirTimes, dst);
                }

                // 5) Prüfung der kopierten Dateien
                if (!dryRun && !stopRequested && code >= 0 && code < 16 && s.Verify != "Off")
                {
                    if (s.Mode == "Move") { verifySkip = "übersprungen – beim Verschieben ist die Quelle danach gelöscht."; Log(">>> Keine Prüfung: Beim Verschieben gibt es die Quelle danach nicht mehr."); }
                    else if (s.SummaryOnly) { verifySkip = "übersprungen – „Nur Zusammenfassung“ war aktiv."; Log(">>> Keine Prüfung: „Nur Zusammenfassung“ ist aktiv, daher fehlt die Dateiliste."); }
                    else
                    {
                        var list = RunTracker.ForVerify(tr.CopiedSnapshot(), failed, out int notCopied);
                        bool content = s.Verify == "Content";
                        double tol = s.FFT ? 2.0 : 1.0;
                        bool dstFlag = s.DST;
                        phase = Phase.Verify;
                        verifyTotal = list.Count;
                        SetStatus("Kopierte Dateien werden geprüft …");
                        var vp = new Progress<(int done, long bytes)>(v => { verifyDone = v.done; verifyBytes = v.bytes; });
                        ver = await Task.Run(() => Verifier.Run(list, src, dst, content, tol, dstFlag, () => stopRequested, vp));
                        Log($">>> Prüfung ({(content ? "Inhalt Byte für Byte" : "Größe und Zeitstempel")}): {ver.Ok:N0} in Ordnung, {Pl(ver.Problems, "Abweichung", "Abweichungen")}" +
                            (stopRequested ? " – abgebrochen" : ""));
                        foreach (var m in ver.Messages) Log("    " + m);
                        if (notCopied > 0)
                            Log($"    Nicht geprüft: {Pl(notCopied, "Datei", "Dateien")}, die robocopy nicht kopieren konnte – sie stehen oben als Fehler und in der Fehlerliste.");
                        AddFailures(ver.Failed.Select(f => new FailedItem
                        {
                            Kind = "Prüfung", Rel = f.Rel, Path = Robo.JoinRel(dst, f.Rel), Reason = f.Text, Action = "Prüfung"
                        }).ToList(), s0);
                        if (ver.Problems > 0)
                        {
                            color = color == Theme.Error ? Theme.Error : Theme.Warning;
                            statusText = $"Fertig – aber die Prüfung meldet {Pl(ver.Problems, "Abweichung", "Abweichungen")} (siehe Ausgabe).";
                        }
                    }
                }

                // 6) Alte Versionen aufräumen
                if (!dryRun && s.Versioning && s.VersionDays > 0 && code >= 0 && code < 16 && !stopRequested)
                {
                    var pr = await Task.Run(() => Versioner.Prune(s.VersionRoot(), s.VersionDays, DateTime.Now));
                    if (pr.removed > 0 || pr.failed > 0)
                        Log($">>> Versionen älter als {s.VersionDays} Tage gelöscht: {pr.removed:N0}" + (pr.failed > 0 ? $" ({pr.failed:N0} nicht löschbar)" : ""));
                }
            }
            catch (Exception ex)
            {
                Log(">>> Fehler: " + ex.Message);
                statusText = "Fehler: " + ex.Message; color = Theme.Error;
            }
            finally
            {
                collectCancel.Cancel();          // falls vorzeitig beendet wurde: die Erfassung im Hintergrund nicht weiterlaufen lassen
                if (shadow != null)
                {
                    var sh = shadow;
                    await Task.Run(() => sh.Dispose());
                    Log("Schattenkopie wieder entfernt.");
                }
                var dur = ActiveTime(opStart, TimeSpan.Zero);
                Log($">>> Dauer: {Fmt.Duration(dur)}");
                phase = Phase.None;
                FlushOutput();
                SetBusy(false);
                SetStatus(statusText, color);
                ShowResult(s0, dryRun, code, sum, ver, dirResult, dur, statusText, color);
                RecordRun(s0, dryRun, code, sum, ver, dirResult, dur, statusText, color, verifySkip, Robo.FormatArgs(args));
                tracker?.ReleaseCopied();        // die Dateiliste wird nicht mehr gebraucht (Bericht behält Anzahl und Anfang) – Speicher freigeben
                outcome.Code = code; outcome.Status = statusText; outcome.Color = color; outcome.Duration = dur;
                outcome.Stopped = stopRequested; outcome.VerifyProblems = ver?.Problems ?? 0; outcome.Sum = sum;
                UpdateFailuresUi();
                if (closeWhenDone && !chainMore) BeginInvoke(new Action(Close));
            }
        }

        private static string DescribeVersions(VersionPlan p)
        {
            var parts = new List<string>();
            if (p.Files > 0) parts.Add(Pl(p.Files, "Datei", "Dateien"));
            if (p.Dirs > 0) parts.Add(Pl(p.Dirs, "Ordner", "Ordner"));
            string d = p.Deleted > 0 && p.Overwritten > 0 ? $"{p.Deleted:N0} zu löschen, {p.Overwritten:N0} zu überschreiben"
                     : p.Deleted > 0 ? "würden gelöscht" : "würden überschrieben";
            return string.Join(" und ", parts) + $" ({d})";
        }

        private static string Pl(long n, string one, string many) => $"{n:N0} {(n == 1 ? one : many)}";

        private void ShowResult(Settings s, bool dryRun, int code, RoboSummary sum, VerifyResult ver,
                                (int ok, int fail, int missing)? dirs, TimeSpan dur, string statusText, Color color)
        {
            var t = tracker;
            string title;
            if (stopRequested) title = "Abgebrochen";
            else if (code < 0) title = statusText.Length > 0 ? statusText : "Nicht ausgeführt";
            else if (dryRun) title = "Testlauf fertig – es wurde nichts verändert";
            else if (color == Theme.Error) title = "Fertig – mit Fehlern";
            else if (ver != null && ver.Problems > 0) title = "Fertig – Prüfung meldet Abweichungen";
            else if (code == 0) title = "Fertig – alles war bereits aktuell";
            else title = "Fertig – erfolgreich";

            var stats = new List<Stat>();
            bool ok = sum != null && sum.Valid;
            long copied = ok ? sum.FilesCopied : t?.DoneFiles ?? 0;
            long copiedBytes = ok ? sum.BytesCopied : t?.DoneBytes ?? 0;
            stats.Add(new Stat(dryRun ? "Zu kopieren" : "Kopiert", $"{copied:N0}", Fmt.Bytes(copiedBytes), Theme.Heading));
            stats.Add(new Stat(dryRun ? "Unverändert" : "Übersprungen", ok ? $"{sum.FilesSkipped:N0}" : "–", ok ? "bereits aktuell" : "", Theme.Heading));
            long failed = ok ? sum.FilesFailed + sum.DirsFailed : t?.ErrorLines ?? 0;
            if (failuresNow > 0 && failed == 0) failed = failuresNow;
            stats.Add(failuresNow > 0 && !dryRun
                ? new Stat("Fehler", $"{failed:N0}", "Fehlerliste ›", Theme.Error) { Click = () => ShowFailures() }
                : new Stat("Fehler", $"{failed:N0}", failed > 0 ? "siehe Ausgabe" : "keine", failed > 0 ? Theme.Error : Theme.Heading));
            if (s.Versioning && (s.Mode == "Mirror" || versionedNow > 0 || (dryRun && versionPlanned > 0)))
            {
                int n = dryRun ? versionPlanned : versionedNow;
                stats.Add(new Stat(dryRun ? "Zu versionieren" : "Versioniert", $"{n:N0}", versionOverwrites > 0 ? (dryRun ? "zur Sicherung" : "vorher gesichert") : "statt gelöscht", n > 0 ? Theme.Primary : Theme.Heading));
            }
            else if (s.Mode == "Mirror")
            {
                long ex = Math.Max(ok ? sum.FilesExtra : 0, t?.Extras ?? 0);
                stats.Add(new Stat(dryRun ? "Zu löschen" : "Im Ziel gelöscht", $"{ex:N0}", "nicht in Quelle", ex > 0 ? Theme.Accent : Theme.Heading));
            }
            if (ver != null && ver.Ok + ver.Problems == 0)
                stats.Add(new Stat("Geprüft", "–", "nichts zu prüfen", Theme.Heading));
            else if (ver != null)
                stats.Add(ver.Problems == 0
                    ? new Stat("Geprüft", "✓ " + ver.Ok.ToString("N0"), "alles identisch", Theme.Success)
                    : new Stat("Geprüft", $"{ver.Ok:N0} {L.T("von")} {ver.Ok + ver.Problems:N0}", Pl(ver.Problems, "Abweichung", "Abweichungen"), Theme.Warning));
            else if (stats.Count < 5)
                stats.Add(new Stat("Dauer", Fmt.Duration(dur), code >= 0 ? "Exitcode " + code : "", Theme.Heading));

            var detail = new List<string>();
            if (ver != null) detail.Add("Dauer " + Fmt.Duration(dur));
            if (code >= 0 && ver != null) detail.Add("Exitcode " + code);
            if (dirs.HasValue) detail.Add($"Ordner-Zeitstempel: {dirs.Value.ok:N0} gesetzt" + (dirs.Value.fail > 0 ? $", {dirs.Value.fail:N0} Fehler" : ""));
            if (versionedNow > 0) detail.Add("Versionen in " + s.VersionDir);
            if (dryRun) detail.Add("Starten (F5) führt den Vorgang aus");
            else if (code >= 0 && !cliMode) detail.Add("Bericht: Strg+B");
            runPanel.SetResult(title, stopRequested ? Theme.Warning : color, stats, string.Join("  ·  ", detail));
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct FLASHWINFO { public uint cbSize; public IntPtr hwnd; public uint dwFlags; public uint uCount; public uint dwTimeout; }

        private void AfterRun(Settings s, bool dryRun, string statusText, Color color, TimeSpan dur, bool unattended)
        {
            if (stopRequested || closeWhenDone) return;
            bool closing = unattended && cli.Exit;
            bool away = !ContainsFocus || WindowState == FormWindowState.Minimized;
            if (!closing && s.AfterRun != "None" && (away || s.AfterRun == "Shutdown") && dur.TotalSeconds >= 5)
            {
                try
                {
                    if (color == Theme.Success) System.Media.SystemSounds.Asterisk.Play();
                    else System.Media.SystemSounds.Exclamation.Play();
                    if (notify == null) notify = new NotifyIcon { Icon = AppIcon, Text = AppName, Visible = true };
                    notify.BalloonTipClicked -= OnBalloonClick;
                    notify.BalloonTipClicked += OnBalloonClick;
                    notify.ShowBalloonTip(10000, AppName + (dryRun ? " – Testlauf" : ""), statusText,
                        color == Theme.Success ? ToolTipIcon.Info : color == Theme.Error ? ToolTipIcon.Error : ToolTipIcon.Warning);
                    if (ProcessControl.IsWindows)
                    {
                        var fi = new FLASHWINFO { hwnd = Handle, dwFlags = 3 | 12, uCount = 0, dwTimeout = 0 };  // Titel + Taskleiste, bis aktiv
                        fi.cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(fi);
                        FlashWindowEx(ref fi);
                    }
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            }
            if (s.AfterRun == "Shutdown" && !dryRun)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(Robo.SysExe("shutdown.exe"), $"/s /t 120 /c \"{AppName}: Vorgang abgeschlossen. Der Computer wird in 2 Minuten heruntergefahren.\"")
                    { UseShellExecute = false, CreateNoWindow = true });
                    Log(">>> Der Computer wird in 2 Minuten heruntergefahren.");
                    if (!unattended && Msg("Der Computer wird in 2 Minuten heruntergefahren.\n\nHerunterfahren abbrechen?", MessageBoxIcon.Question,
                            MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button1, "Herunterfahren") == DialogResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo(Robo.SysExe("shutdown.exe"), "/a") { UseShellExecute = false, CreateNoWindow = true });
                        Log(">>> Herunterfahren abgebrochen.");
                        SetStatus("Herunterfahren abgebrochen.", Theme.Warning);
                    }
                }
                catch (Exception ex) { Log(">>> Herunterfahren nicht möglich: " + ex.Message); }
            }
        }

        private void OnBalloonClick(object sender, EventArgs e)
        {
            if (!Visible) { ShowFromTray(); return; }
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        private void StopRun()
        {
            if (!busy) return;
            stopRequested = true;
            var p = proc;
            try
            {
                if (p != null && !p.HasExited)
                {
                    if (paused) { try { ProcessControl.Resume(p); } catch (Exception dx) { Diag.Ignored(dx); } }
                    p.Kill();
                }
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            SetStatus("Wird abgebrochen …", Theme.Warning);
        }

        // =====================================================================
        //  Befehl einfügen / Skript exportieren
        // =====================================================================
        private void PasteCommand()
        {
            if (busy) return;
            string clip = "";
            try { if (Clipboard.ContainsText()) clip = Clipboard.GetText(); } catch (Exception dx) { Diag.Ignored(dx); }
            if (clip.IndexOf("robocopy", StringComparison.OrdinalIgnoreCase) < 0) clip = "";
            string text = InputDialog.Show(this, "Robocopy-Befehl einfügen",
                "Einen vorhandenen robocopy-Befehl einfügen, z. B. aus einer .bat-Datei. Quelle, Ziel und Optionen werden übernommen – " +
                "unbekannte Schalter landen unter Optionen › Protokoll › „Weitere Parameter“.", clip.Trim(), "Übernehmen");
            if (string.IsNullOrWhiteSpace(text)) return;
            try
            {
                var notes = new List<string>();
                var st = CommandParser.Parse(text, ReadUi(), notes);
                ApplySettings(st);
                Log();
                Log(">>> Befehl übernommen: " + text.Trim());
                foreach (var n in notes) Log("    • " + n);
                SetStatus("Befehl übernommen – bitte Einstellungen prüfen.", Theme.Success);
                if (notes.Count > 0)
                    Msg("Die Einstellungen wurden übernommen. Bitte beachten:\n\n" + string.Join("\n", notes.Select(n => "• " + n)),
                        MessageBoxIcon.Information, heading: "Befehl übernommen");
            }
            catch (Exception ex) { Msg("Der Befehl konnte nicht gelesen werden:\n" + ex.Message, MessageBoxIcon.Warning); }
        }

        private void ExportScript()
        {
            var s = ReadUi();
            if (s.Source.Length == 0 || s.Destination.Length == 0) { Msg("Bitte zuerst Quelle und Ziel angeben.", MessageBoxIcon.Warning); return; }
            string name = Path.GetFileName(Robo.NormalizePath(s.Source).TrimEnd('\\', Robo.Sep));
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            if (string.IsNullOrWhiteSpace(name) || name.Contains(":")) name = "Auftrag";
            using var dlg = new SaveFileDialog
            {
                Title = "Als PowerShell-Skript exportieren", Filter = "PowerShell-Skript (*.ps1)|*.ps1",
                FileName = "CopySync-" + name + ".ps1", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                File.WriteAllText(dlg.FileName, ScriptExport.PowerShell(s, AppName, AppVer), new UTF8Encoding(true));
                string cmd = Path.ChangeExtension(dlg.FileName, ".cmd");
                File.WriteAllText(cmd, ScriptExport.CmdLauncher(Path.GetFileName(dlg.FileName)), Robo.OemEncoding());
                SetStatus("Skript gespeichert: " + dlg.FileName, Theme.Success);
                Msg("Gespeichert:\n\n• " + Path.GetFileName(dlg.FileName) + " – das PowerShell-Skript\n• " + Path.GetFileName(cmd) +
                    " – zum Starten per Doppelklick oder in der Windows-Aufgabenplanung (mit /q ohne Pause am Ende)\n\n" +
                    "Das Skript setzt nach dem Kopieren auch die Ordner-Zeitstempel aus der Quelle.", heading: "Skript exportiert");
            }
            catch (Exception ex) { Msg("Das Skript konnte nicht gespeichert werden:\n" + ex.Message, MessageBoxIcon.Error); }
        }

        // =====================================================================
        //  Zeitstempel vergleichen
        // =====================================================================
        /// <summary>Extras › Cloud-Status der Zielordner bereinigen (neu in 1.7.1): Ordner im Ziel, deren Inhalt vollständig
        /// synchronisiert ist, die aber dauerhaft „Synchronisierung ausstehend“ zeigen, als synchronisiert kennzeichnen.</summary>
        private async void RepairCloudState()
        {
            if (busy || preparing) return;
            string dst = Robo.NormalizePath(ReadUi().Destination);
            if (!await DirsExistAsync(dst)) { Msg("Bitte zuerst den Zielordner angeben.", MessageBoxIcon.Warning); return; }
            string cloud = CloudSync.Provider(dst);
            if (cloud == null || !CloudState.Available)
            {
                Msg("Der Zielordner liegt in keinem synchronisierten Ordner (OneDrive oder ein anderer Cloud-Abgleich).\n\n" + dst, MessageBoxIcon.Information);
                return;
            }
            if (Msg($"Alle Ordner unter\n{dst}\nwerden geprüft. Ordner, deren Inhalt vollständig synchronisiert ist, die aber noch „Synchronisierung ausstehend“ (blaue Pfeile) zeigen, werden als synchronisiert gekennzeichnet.\n\n" +
                    "Dateien werden nicht verändert, nichts wird hoch- oder heruntergeladen. Ordner mit noch nicht synchronisiertem Inhalt bleiben unberührt.\n\nJetzt bereinigen?",
                    MessageBoxIcon.Question, MessageBoxButtons.YesNo, heading: $"{cloud}-Status bereinigen") != DialogResult.Yes) return;
            SetBusy(true);
            stopRequested = false;
            SetStatus($"{cloud}-Status der Ordner wird geprüft …");
            Log();
            Log($">>> {cloud}-Status der Ordner wird geprüft: {dst}");
            try
            {
                var r = await Task.Run(() => CloudState.Settle(CloudState.Tree(dst, () => stopRequested), () => stopRequested, true));
                Log(CloudState.Describe(cloud, r));
                if (r.Pending > 0 && r.FirstPending != null) Log("    z. B. „" + r.FirstPending + "“ – dort ist noch mindestens eine Datei oder ein Unterordner nicht synchronisiert.");
                if (r.Checked > 0 && r.Marked == 0 && r.Pending == 0 && r.Failed == 0)
                    Log("    Zeigt der Explorer trotzdem blaue Pfeile, ist nur seine Anzeige veraltet: F5 drücken oder die Synchronisierung kurz anhalten und fortsetzen.");
                if (r.Marked > 0) Log("    Der Explorer zeigt die neuen Symbole gelegentlich erst nach F5 oder nach dem erneuten Öffnen des Ordners.");
                SetStatus(r.Failed > 0 ? $"{cloud}-Status: {r.Failed:N0} Ordner nicht änderbar." : r.Marked > 0 ? $"{cloud}-Status: {r.Marked:N0} Ordner als synchronisiert gekennzeichnet." : $"{cloud}-Status: nichts zu bereinigen.",
                          r.Failed > 0 ? Theme.Warning : Theme.Success);
            }
            catch (Exception ex)
            {
                Log(">>> Fehler: " + ex.Message);
                SetStatus("Fehler: " + ex.Message, Theme.Error);
            }
            finally { SetBusy(false); }
        }

        private async void CompareTimestamps()
        {
            if (busy || preparing) return;
            var s = ReadUi();
            string src = Robo.NormalizePath(s.Source), dst = Robo.NormalizePath(s.Destination);
            if (!await DirsExistAsync(src, dst))
            {
                Msg("Für den Vergleich müssen Quell- und Zielordner existieren.\n\nHinweis: Nach „Verschieben“ ist kein Vergleich möglich, weil die Dateien in der Quelle gelöscht wurden.", MessageBoxIcon.Warning);
                return;
            }
            double tol = s.FFT ? 2.0 : 1.0;
            var incl = Robo.SplitList(s.FileFilter);
            var inclSet = new PatternSet(incl.Count == 0 ? new List<string> { "*" } : incl);
            var xf = new PatternSet(Robo.SplitList(s.ExcludeFiles));
            var xd = new PatternSet(Robo.SplitList(s.ExcludeDirs));
            bool recurse = s.Recurse, dstFlag = s.DST, dstIsRoot = Robo.IsRootPath(dst);

            SetBusy(true);
            stopRequested = false;
            Log();
            Log(new string('=', 90));
            Log($"{opStart:dd.MM.yyyy HH:mm:ss}   Zeitstempel-Vergleich (es wird nichts verändert)");
            Log("Quelle: " + src);
            Log("Ziel:   " + dst);
            Log($"Geprüft werden „Geändert“ und „Erstellt“, Toleranz {tol} s{(dstFlag ? ", 1 Std. Sommerzeit wird ignoriert" : "")}");
            Log(new string('=', 90));
            SetStatus("Zeitstempel werden verglichen …");

            int files = 0, dirs = 0, diff = 0, missing = 0, errs = 0, shown = 0;
            void Report(string text)
            {
                if (shown < 500) Log(text);
                else if (shown == 500) Log("… (weitere Abweichungen werden nicht einzeln angezeigt)");
                shown++;
            }
            var prog = new Progress<string>(t => SetStatus(t));

            try
            {
                await Task.Run(() =>
                {
                    var stack = new Stack<string>();
                    stack.Push("");
                    int tick = 0;
                    while (stack.Count > 0 && !stopRequested)
                    {
                        string rel = stack.Pop();
                        string label = rel.Length > 0 ? rel : "(Stammordner)";
                        var sDir = new DirectoryInfo(Robo.JoinRel(src, rel));
                        string dPath = Robo.JoinRel(dst, rel);
                        if (!Directory.Exists(dPath)) { missing++; Report("FEHLT     [Ordner] " + label); continue; }
                        var dDir = new DirectoryInfo(dPath);
                        dirs++;
                        if (rel.Length > 0 || !dstIsRoot)
                        {
                            string d = Robo.CompareTimes(sDir, dDir, tol, dstFlag);
                            if (d != null) { diff++; Report($"ABWEICHT  [Ordner] {label}   –   {d}"); }
                        }
                        FileInfo[] sFiles, dFiles;
                        try { sFiles = sDir.GetFiles(); dFiles = dDir.GetFiles(); }
                        catch (Exception ex) { errs++; Report($"FEHLER    {label}   –   {ex.Message}"); continue; }
                        var map = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
                        foreach (var f in dFiles) map[f.Name] = f;
                        foreach (var f in sFiles)
                        {
                            if (!inclSet.Match(f.Name) || xf.Match(f.Name)) continue;
                            files++;
                            string fl = rel.Length > 0 ? rel + Robo.Sep + f.Name : f.Name;
                            if (!map.TryGetValue(f.Name, out var df)) { missing++; Report("FEHLT     " + fl); continue; }
                            string d = Robo.CompareTimes(f, df, tol, dstFlag);
                            if (d != null) { diff++; Report($"ABWEICHT  {fl}   –   {d}"); }
                        }
                        if (recurse)
                        {
                            DirectoryInfo[] subs;
                            try { subs = sDir.GetDirectories(); } catch { subs = new DirectoryInfo[0]; }
                            foreach (var sd in subs)
                            {
                                if ((sd.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                                if (xd.Match(sd.Name) || xd.Match(sd.FullName)) continue;
                                stack.Push(rel.Length > 0 ? rel + Robo.Sep + sd.Name : sd.Name);
                            }
                        }
                        if (++tick % 20 == 0)
                            ((IProgress<string>)prog).Report($"Zeitstempel werden verglichen … {files:N0} Dateien, {dirs:N0} Ordner");
                    }
                });

                Log();
                if (stopRequested) Log(">>> Vergleich abgebrochen.");
                Log($">>> Geprüft: {files:N0} Dateien und {dirs:N0} Ordner  –  {diff:N0} abweichend, {missing:N0} fehlen im Ziel, {errs:N0} Lesefehler");
                string statusText; Color color;
                if (diff == 0 && missing == 0 && errs == 0 && !stopRequested)
                {
                    Log(">>> Alle Zeitstempel stimmen überein.");
                    statusText = "Vergleich: alle Zeitstempel stimmen überein."; color = Theme.Success;
                }
                else
                {
                    if (diff > 0) Log(">>> Hinweis: Manche NAS-Systeme speichern das Erstelldatum nicht. Weicht nur „Erstellt“ ab, liegt es meist daran.");
                    statusText = $"Vergleich: {diff:N0} abweichend, {missing:N0} fehlen im Ziel."; color = Theme.Warning;
                }
                FlushOutput();
                SetBusy(false);
                SetStatus(statusText, color);
            }
            catch (Exception ex)
            {
                Log(">>> Fehler beim Vergleich: " + ex.Message);
                FlushOutput();
                SetBusy(false);
                SetStatus("Fehler beim Vergleich.", Theme.Error);
            }
            if (closeWhenDone) BeginInvoke(new Action(Close));
        }

        // =====================================================================
        //  Kleine Aktionen und Dialoge
        // =====================================================================
        /// <summary>Pfad unterhalb der Quelle → genaue Pfade in Quelle und Ziel; sonst nur der Name (gilt dann in allen Ordnern).</summary>
        private IEnumerable<string> ExcludeEntries(string full)
        {
            string src = Robo.NormalizePath(tbSource.Text).TrimEnd('\\', Robo.Sep), dst = Robo.NormalizePath(tbDest.Text);
            if (src.Length > 0 && full.Length > src.Length + 1 && full.StartsWith(src, StringComparison.OrdinalIgnoreCase) && (full[src.Length] == Robo.Sep || full[src.Length] == '\\'))
            {
                string rel = full.Substring(src.Length + 1);
                yield return Robo.JoinRel(src, rel);
                if (dst.Length > 0) yield return Robo.JoinRel(dst, rel);
            }
            else yield return Path.GetFileName(full.TrimEnd('\\', Robo.Sep));
        }

        private void PickFilterFiles(bool exclude)
        {
            string src = Robo.NormalizePath(tbSource.Text);
            using var dlg = new OpenFileDialog
            {
                Title = exclude ? "Dateien ausschließen" : "Nur diese Dateien kopieren", Multiselect = true, CheckFileExists = true,
                Filter = "Alle Dateien (*.*)|*.*", InitialDirectory = src.Length > 0 && Directory.Exists(src) ? src : ""
            };
            if (dlg.ShowDialog(this) != DialogResult.OK || dlg.FileNames.Length == 0) return;
            if (exclude) tbExclFiles.Text = PreviewDialog.AppendList(tbExclFiles.Text, dlg.FileNames.SelectMany(ExcludeEntries));
            else
            {
                string cur = tbFilter.Text.Trim();
                tbFilter.Text = PreviewDialog.AppendList(cur == "*.*" || cur == "*" ? "" : cur, dlg.FileNames.Select(Path.GetFileName));
            }
        }

        private void PickExcludeDir()
        {
            string src = Robo.NormalizePath(tbSource.Text);
            string p = FolderPicker.Pick(this, "Ordner ausschließen", src.Length > 0 && Directory.Exists(src) ? src : "");
            if (!string.IsNullOrEmpty(p)) tbExclDirs.Text = PreviewDialog.AppendList(tbExclDirs.Text, ExcludeEntries(p));
        }

        private void BrowseFolder(TextBox tb, string title)
        {
            string cur = Robo.NormalizePath(tb.Text);
            string p = FolderPicker.Pick(this, title, cur);
            if (!string.IsNullOrEmpty(p)) tb.Text = p;
        }

        private void BrowseLogFile()
        {
            using var dlg = new SaveFileDialog
            {
                Title = "Protokolldatei wählen", Filter = "Protokoll (*.log;*.txt)|*.log;*.txt|Alle Dateien (*.*)|*.*",
                OverwritePrompt = false, FileName = tbLog.Text.Length > 0 ? tbLog.Text : "robocopy.log"
            };
            if (dlg.ShowDialog(this) == DialogResult.OK) tbLog.Text = dlg.FileName;
        }

        private async void OpenInExplorer(string path)
        {
            string p = Robo.NormalizePath(path);
            if (p.Length > 0 && await Task.Run(() => Directory.Exists(p))) Process.Start(Robo.WinExe("explorer.exe"), Robo.Quote(p));
            else Msg("Der Ordner existiert (noch) nicht:\n" + p);
        }

        private void SaveProfile()
        {
            Directory.CreateDirectory(CfgDir);
            using var dlg = new SaveFileDialog
            {
                Title = "Profil speichern", Filter = "Copy&Sync-Profil (*.json)|*.json|Alle Dateien (*.*)|*.*",
                FileName = "Profil.json", InitialDirectory = CfgDir
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try { ReadUi().Save(dlg.FileName); SetStatus("Profil gespeichert: " + dlg.FileName, Theme.Success); }
            catch (Exception ex) { Msg("Profil konnte nicht gespeichert werden:\n" + ex.Message, MessageBoxIcon.Error); }
        }

        private void OpenProfile()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Profil laden", Filter = "Copy&Sync-Profil (*.json)|*.json|Alle Dateien (*.*)|*.*",
                InitialDirectory = Directory.Exists(CfgDir) ? CfgDir : ""
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try { ApplySettings(Settings.Load(dlg.FileName)); SetStatus("Profil geladen: " + dlg.FileName, Theme.Success); }
            catch (Exception ex) { Msg("Profil konnte nicht geladen werden:\n" + ex.Message, MessageBoxIcon.Error); }
        }

        private void ResetSettings()
        {
            if (Msg("Alle Einstellungen auf die Standardwerte zurücksetzen?", MessageBoxIcon.Question, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            ApplySettings(new Settings());
            SetStatus("Einstellungen zurückgesetzt.");
        }

        private void SwapPaths()
        {
            string t = tbSource.Text;
            tbSource.Text = tbDest.Text;
            tbDest.Text = t;
        }

        private void CopyCommand()
        {
            try { Clipboard.SetText(tbCommand.Text); SetStatus("Robocopy-Befehl in die Zwischenablage kopiert."); } catch (Exception dx) { Diag.Ignored(dx); }
        }

        private void SaveOutput()
        {
            using var dlg = new SaveFileDialog
            {
                Title = "Ausgabe speichern", Filter = "Textdatei (*.txt)|*.txt|Alle Dateien (*.*)|*.*",
                FileName = $"CopySync-Ausgabe_{DateTime.Now:yyyy-MM-dd_HH-mm}.txt"
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            FlushOutput();
            File.WriteAllText(dlg.FileName, string.Join("\r\n", outLines.Select(l => l.text)) + "\r\n", Encoding.UTF8);
            SetStatus("Ausgabe gespeichert: " + dlg.FileName, Theme.Success);
        }

        private void ShowTimestampHelp() => Msg(
@"SO BLEIBEN DIE ORIGINAL-ZEITSTEMPEL ERHALTEN

• /COPY:DAT übernimmt bei Dateien Inhalt, Attribute und Zeitstempel („Erstellt“ und „Geändert“).
• /DCOPY:DAT übernimmt die Zeitstempel der Ordner.
• Zusätzlich setzt dieses Tool am Ende die Zeitstempel aller Ordner nochmals aus der Quelle. Windows ändert nämlich das Änderungsdatum eines Ordners, sobald darin Dateien angelegt oder gelöscht werden.
• Nach dem Kopieren prüft das Tool jede kopierte Datei (Optionen › Sicherheit). Über Extras → Zeitstempel vergleichen (F7) lässt sich der ganze Ordner jederzeit kontrollieren.

NETZLAUFWERK / NAS

• NAS mit Linux/Samba speichern Zeiten teils nur sekundengenau. Dann /FFT aktivieren (Optionen › Zeitstempel), sonst werden Dateien bei jedem Lauf erneut kopiert.
• Nicht jedes NAS speichert das Erstelldatum. Das „Geändert“-Datum bleibt in jedem Fall erhalten.
• Ziel in OneDrive (oder einem anderen synchronisierten Ordner): Die Synchronisierung gibt neuen Ordnern oft nachträglich das aktuelle Datum. HPC Copy&Sync kontrolliert die Ordner deshalb nach dem Lauf weiter (im Fenster bis zu 30 Minuten) und setzt das Datum der Quelle erneut – so lange das Programm geöffnet lassen. Dateien behalten ihr Datum ohnehin.
• Läuft das Programm als Administrator, zeigt Windows dort die Netzlaufwerke (Z:) des Benutzers nicht. HPC Copy&Sync bindet dauerhaft verbundene Laufwerke deshalb beim Start selbst ein (auch über Extras › Netzlaufwerke einbinden). Klappt das nicht, den UNC-Pfad verwenden: \\Server\Freigabe\Ordner
• 8–16 Threads (/MT) beschleunigen das Kopieren vieler kleiner Dateien über das Netzwerk deutlich.
• SMB-Komprimierung (/COMPRESS) hilft bei WLAN und 1-Gbit-Netzen (Optionen › Tempo).
• Tempo: „Schonend“ kopiert mit 2 Threads und niedriger Priorität – der PC bleibt beim Arbeiten flüssig. „Schnell“ und „Maximal“ nutzen 16 bzw. 32 Threads. Ein Tempolimit in MB/s schont die Leitung; robocopy kopiert dann mit einem Thread.
• Verlangt das NAS Benutzer und Passwort, fragt HPC Copy&Sync beim Start danach (oder Extras › Mit Netzwerkfreigabe verbinden). Mit „Anmeldung in Windows speichern“ finden auch geplante Aufgaben den Zugang. Das Passwort verwahrt Windows, nicht HPC Copy&Sync.

SICHERHEIT

• Versionen aufheben (Optionen › Sicherheit): Was beim Synchronisieren im Ziel gelöscht oder beim Kopieren überschrieben würde, kommt vorher nach Ziel\_Versionen\Datum_Uhrzeit – mit Original-Zeitstempeln. Alte Versionen werden nach der eingestellten Zahl von Tagen entfernt.
• Fehlerliste (Strg+L): Dateien, die nicht kopiert werden konnten, mit Grund und Tipp. „Erneut versuchen“ kopiert nur diese Dateien noch einmal.
• Zugriff verweigert? Datei › Als Administrator neu starten – die Einstellungen werden übernommen. Danach kopiert der Sicherungsmodus (/B, Optionen › Kopieren) auch Dateien ohne Leserecht.

KOPIERBERICHT

• Datei › Bericht erstellen (Strg+B) fasst die Läufe seit dem letzten Start zusammen: Ergebnis, Prüfung, Fehler, auf Wunsch die Liste der kopierten Dateien – mit Kunde/Auftrag und Bemerkung, als PDF oder HTML.
• Automatisch nach jedem Lauf (Optionen › Protokoll › Bericht), auch bei geplanten Aufgaben und der Warteschlange. Ablage: Dokumente\HPC CopySync Berichte (Extras › Berichte öffnen).
• PDF entsteht über Microsoft Edge (in Windows enthalten). Fehlt Edge, wird der Bericht als HTML gespeichert.

EMPFOHLENER ABLAUF

1. Quelle und Ziel wählen, Modus festlegen
2. Testlauf (F6) – zeigt, was passieren würde, ohne etwas zu ändern
3. Starten (F5) – mit Pause (F8) lässt sich der Vorgang jederzeit anhalten
4. Ergebnis und Prüfung erscheinen in der Karte über der Ausgabe

FARBEN IM AUSGABEFENSTER

• Rot – Fehler (z. B. Zugriff verweigert, Datei gesperrt, Prüfung: Inhalt weicht ab)
• Orange – Warnung (Wiederholung, Pause, Abbruch, Abweichungen)
• Grün – erfolgreich abgeschlossen
• Koralle – wird im Ziel gelöscht (*EXTRA beim Synchronisieren)
• Türkis – Ordner und Hinweise des Programms, Weiß – kopierte Dateien, Grau – Kopfzeilen", heading: "Zeitstempel & Netzlaufwerke");

        private void ShowExitCodeHelp() => Msg(
@"Die Codes können kombiniert auftreten, z. B. 3 = 1 + 2.

  0   Keine Änderungen – alles bereits identisch
  1   Dateien wurden erfolgreich kopiert
  2   Zusätzliche Dateien/Ordner im Ziel (nicht in der Quelle)
  4   Abweichende Dateien/Ordner gefunden
  8   Einige Dateien/Ordner konnten nicht kopiert werden
 16   Schwerer Fehler – nichts kopiert

0 bis 7 = erfolgreich,  ab 8 = Fehler (Details stehen in der Ausgabe).", heading: "Robocopy-Exitcodes");

        private void ShowAbout()
        {
            using var dlg = new AboutDialog(LoadLogo(), AppName, AppVer, CfgDir);
            dlg.ShowDialog(this);
        }

        // =====================================================================
        //  Beenden
        // =====================================================================
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (busy)
            {
                if (closeWhenDone) { e.Cancel = true; return; }
                if (Msg("Es läuft noch ein Vorgang. Abbrechen und beenden?", MessageBoxIcon.Warning,
                        MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
                // Vorgang sauber beenden (Ordner-Zeitstempel werden noch gesetzt), danach schließt das Fenster selbst.
                closeWhenDone = true;
                e.Cancel = true;
                StopRun();
                return;
            }
            dirWatch?.Cancel();
            if (outWin != null) { RememberFloat(); SavePrefs(); closingAll = true; outWin.Close(); outWin = null; }
            if (!cliMode) SaveLast(ReadUi());
            timer.Stop();
            notify?.Dispose();
            DisposeSymbol();
            base.OnFormClosing(e);
        }
    }
}
