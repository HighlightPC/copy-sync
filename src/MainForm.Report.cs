using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    /// <summary>Kopierbericht (HTML/PDF) und Neustart als Administrator – neu in 1.5.</summary>
    public sealed partial class MainForm
    {
        private readonly List<RunRecord> runRecords = new List<RunRecord>();
        private string currentJobName = "", lastReportCustomer = "", lastReportAuthor = Environment.UserName;

        // =====================================================================
        //  Ergebnisse sammeln
        // =====================================================================
        private void RecordRun(Settings s, bool dryRun, int code, RoboSummary sum, VerifyResult ver,
                               (int ok, int fail, int missing)? dirs, TimeSpan dur, string statusText, Color color,
                               string verifySkip, string argsText)
        {
            var t = tracker;
            var copied = dryRun || t == null ? (head: (List<CopiedFile>)null, count: 0) : t.CopiedHead(ReportBuilder.MaxListedFiles);
            bool ok = sum != null && sum.Valid;
            var mine = failures.Where(f => f.Job == s).ToList();
            long failed = ok ? sum.FilesFailed + sum.DirsFailed : t?.ErrorLines ?? 0;
            failed = Math.Max(failed, mine.Count(f => f.Kind == "robocopy"));
            string vroot = s.VersionRoot();
            runRecords.Add(new RunRecord
            {
                Name = currentJobName.Length > 0 ? currentJobName : queueNoun == "Erneuter Versuch" ? "Erneuter Versuch" : "",
                Source = Robo.NormalizePath(s.Source),
                Destination = Robo.NormalizePath(s.Destination),
                ModeName = runModeName,
                Start = opStart,
                Duration = dur,
                DryRun = dryRun,
                Stopped = stopRequested,
                Code = code,
                Status = statusText,
                Command = argsText ?? "",
                Level = color == Theme.Error ? "error" : color == Theme.Warning || stopRequested ? "warn" : "ok",
                Copied = ok ? sum.FilesCopied : t?.DoneFiles ?? 0,
                CopiedBytes = ok ? sum.BytesCopied : t?.DoneBytes ?? 0,
                Skipped = ok ? sum.FilesSkipped : -1,
                Failed = failed,
                Extras = Math.Max(ok ? sum.FilesExtra : 0, t?.Extras ?? 0),
                Mirror = s.Mode == "Mirror",
                Versioning = s.Versioning,
                Versioned = versionedNow,
                VersionPlanned = versionPlanned,
                VersionDir = versionedNow > 0 ? Robo.JoinRel(vroot, opStart.ToString(Versioner.StampFormat)) : vroot,
                Verify = s.Verify,
                VerifyOk = ver?.Ok ?? -1,
                VerifyProblems = ver?.Problems ?? 0,
                VerifySkipped = verifySkip ?? "",
                DirTimesOk = dirs?.ok ?? -1,
                DirTimesFailed = dirs?.fail ?? 0,
                CopyFlags = s.CopyFlags,
                DirTimes = s.DirTimes,
                Failures = mine,
                Files = copied.head,
                FileCount = copied.count,
                ReportMode = s.ReportMode ?? "",
                ReportFolder = s.ReportFolder(),
            });
            UpdateReportUi();
        }

        private void RecordNotStarted(string name, Settings s, string err)
        {
            runRecords.Add(new RunRecord
            {
                Name = name ?? "",
                Source = s != null ? Robo.NormalizePath(s.Source) : "",
                Destination = s != null ? Robo.NormalizePath(s.Destination) : "",
                ModeName = s == null ? "" : Robo.ModeName(s.Mode),
                Start = DateTime.Now,
                NotStarted = true,
                Level = "error",
                Status = "Nicht gestartet – " + (err ?? "").Replace("\n", " "),
                ReportMode = s?.ReportMode ?? "",
                ReportFolder = s?.ReportFolder() ?? "",
            });
            UpdateReportUi();
        }

        private void UpdateReportUi()
        {
            if (miReport == null) return;
            miReport.Enabled = !busy && runRecords.Count > 0;
        }

        private static byte[] LogoBytes()
        {
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("hpc-logo-white.png");
                if (s == null) return null;
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                return ms.ToArray();
            }
            catch (Exception dx) { Diag.Ignored(dx); return null; }
        }

        private static string SafeName(string s)
        {
            var bad = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (char c in (s ?? "").Trim()) sb.Append(bad.Contains(c) ? '-' : c);
            string r = sb.ToString().Trim(' ', '.');
            return r.Length > 60 ? r.Substring(0, 60).Trim() : r;
        }

        // =====================================================================
        //  Bericht schreiben
        // =====================================================================
        /// <summary>Schreibt den Bericht. Bei PDF-Fehler wird ersatzweise HTML gespeichert. Rückgabe: (gespeicherte Datei, Hinweis oder null).</summary>
        private static async Task<(string file, string note)> WriteReport(string file, string format, ReportInfo info, List<RunRecord> runs)
        {
            string html = ReportBuilder.Html(runs, info);
            string dir = Path.GetDirectoryName(Path.GetFullPath(file));
            Directory.CreateDirectory(dir);
            if (!string.Equals(format, "Pdf", StringComparison.OrdinalIgnoreCase))
            {
                File.WriteAllText(file, html, new UTF8Encoding(true));
                return (file, null);
            }
            string tmp = Path.Combine(Path.GetTempPath(), "HPC-CopySync-Bericht-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".html");
            try
            {
                File.WriteAllText(tmp, html, new UTF8Encoding(true));
                string err = await Task.Run(() => PdfPrinter.Convert(tmp, file));
                if (err == null) return (file, null);
                string alt = Path.ChangeExtension(file, ".html");
                File.Copy(tmp, alt, true);
                return (alt, err + " Ersatzweise als HTML gespeichert.");
            }
            finally { try { File.Delete(tmp); } catch (Exception dx) { Diag.Ignored(dx); } }
        }

        private async void ShowReportDialog()
        {
            if (busy || runRecords.Count == 0) return;
            var runs = runRecords.ToList();
            bool hasFiles = runs.Any(r => r.Files != null && r.Files.Count > 0);
            bool pdf = PdfPrinter.FindBrowser() != null;
            ReportInfo info; string format;
            using (var dlg = new ReportDialog(ReportBuilder.Summary(runs), lastReportCustomer, lastReportAuthor, hasFiles, pdf, prefs.ReportMaxFiles))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                info = dlg.Info; format = dlg.Format;
            }
            lastReportCustomer = info.Customer; lastReportAuthor = info.Author;
            info.AppName = AppName; info.AppVersion = AppVer; info.Logo = LogoBytes(); info.Created = DateTime.Now;

            string ext = format == "Pdf" ? "pdf" : "html";
            string folder = runs.Select(r => r.ReportFolder).FirstOrDefault(f => !string.IsNullOrEmpty(f)) ?? ReadUi().ReportFolder();
            string name = $"{SafeName(info.Title)} {info.Created:yyyy-MM-dd HH-mm}" + (info.Customer.Trim().Length > 0 ? " " + SafeName(info.Customer) : "");
            string file;
            using (var sfd = new SaveFileDialog
            {
                Title = "Bericht speichern",
                Filter = format == "Pdf" ? "PDF-Dokument (*.pdf)|*.pdf" : "Webseite (*.html)|*.html",
                DefaultExt = ext, FileName = name + "." + ext, AddExtension = true, OverwritePrompt = true,
            })
            {
                try { Directory.CreateDirectory(folder); sfd.InitialDirectory = folder; } catch (Exception dx) { Diag.Ignored(dx); }
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                file = sfd.FileName;
            }

            Cursor = Cursors.WaitCursor;
            SetStatus(format == "Pdf" ? "PDF wird erstellt …" : "Bericht wird gespeichert …");
            try
            {
                var (saved, note) = await WriteReport(file, format, info, runs);
                Log(">>> Bericht gespeichert: " + saved);
                if (note != null) { Log(">>> " + note); Msg(note, MessageBoxIcon.Warning, heading: "Bericht"); }
                SetStatus("Bericht gespeichert: " + saved, Theme.Success);
                try { Process.Start(new ProcessStartInfo(saved) { UseShellExecute = true }); } catch (Exception dx) { Diag.Ignored(dx); }
            }
            catch (Exception ex)
            {
                SetStatus("Bericht konnte nicht gespeichert werden.", Theme.Error);
                Msg("Der Bericht konnte nicht gespeichert werden:\n" + ex.Message, MessageBoxIcon.Warning, heading: "Bericht");
            }
            finally { Cursor = Cursors.Default; }
        }

        /// <summary>Nach einem Lauf (oder einer Warteschlange) automatisch einen Bericht ablegen, wenn im Profil eingestellt.</summary>
        private async Task AutoReport()
        {
            var first = runRecords.FirstOrDefault(r => !r.DryRun && !string.IsNullOrEmpty(r.ReportMode));
            if (first == null || closeWhenDone) return;
            var runs = runRecords.ToList();
            string name = runs.Count == 1 ? (runs[0].Name.Length > 0 ? runs[0].Name : runs[0].ModeName) : queueNoun;
            string ext = first.ReportMode == "Pdf" ? ".pdf" : ".html";
            string file = Path.Combine(first.ReportFolder, $"{runs[0].Start:yyyy-MM-dd_HH-mm-ss} {SafeName(name)}{ext}");
            var info = new ReportInfo { Author = Environment.UserName, AppName = AppName, AppVersion = AppVer, Logo = LogoBytes() };
            SetStatus("Bericht wird gespeichert …");
            try
            {
                var (saved, note) = await WriteReport(file, first.ReportMode, info, runs);
                Log(">>> Bericht gespeichert: " + saved);
                lastAutoReport = saved;
                if (note != null) Log(">>> " + note);
                FlushOutput();
            }
            catch (Exception ex) { Log(">>> Bericht konnte nicht gespeichert werden: " + ex.Message); FlushOutput(); }
        }

        private void BrowseReportDir()
        {
            string cur = ReadUi().ReportFolder();
            string p = FolderPicker.Pick(this, "Ordner für automatische Berichte", Directory.Exists(cur) ? cur : "");
            if (string.IsNullOrEmpty(p)) return;
            reportDir = p;
            UpdateReportDirTip();
            UpdatePreview();
            SetStatus("Berichte werden gespeichert in: " + p, Theme.Success);
        }

        private void UpdateReportDirTip()
        {
            if (btnReportDir == null) return;
            tip.SetToolTip(btnReportDir, "Berichte werden gespeichert in:\n" + ReadUi().ReportFolder());
        }

        private void OpenReportFolder()
        {
            string dir = ReadUi().ReportFolder();
            try { Directory.CreateDirectory(dir); Process.Start(Robo.WinExe("explorer.exe"), Robo.Quote(dir)); }
            catch (Exception ex) { Msg("Der Ordner konnte nicht geöffnet werden:\n" + ex.Message, MessageBoxIcon.Warning); }
        }

        // =====================================================================
        //  Als Administrator neu starten
        // =====================================================================
        private void RestartAsAdmin(string reason)
        {
            if (busy || Robo.IsAdmin()) return;
            var s = ReadUi();
            var notes = new List<string>();
            string src = NetShare.ToUnc(s.Source), dst = NetShare.ToUnc(s.Destination);
            if (!string.Equals(src, Robo.NormalizePath(s.Source), StringComparison.OrdinalIgnoreCase)) { notes.Add($"Quelle {s.Source} → {src}"); s.Source = src; }
            if (!string.Equals(dst, Robo.NormalizePath(s.Destination), StringComparison.OrdinalIgnoreCase)) { notes.Add($"Ziel {s.Destination} → {dst}"); s.Destination = dst; }

            string text = (reason != null ? reason + "\n\n" : "") +
                          "HPC Copy&Sync wird mit Administratorrechten neu gestartet. Die aktuellen Einstellungen werden übernommen." +
                          (notes.Count > 0 ? "\n\nNetzlaufwerke sind als Administrator nicht verbunden, deshalb wird der UNC-Pfad verwendet:\n" + string.Join("\n", notes) : "") +
                          (!s.BackupMode ? "\n\nTipp: Unter Optionen › Kopieren lässt sich dann der Sicherungsmodus (/B) einschalten – er kopiert auch Dateien ohne Leserecht." : "") +
                          "\n\nWindows fragt gleich nach der Bestätigung. Jetzt neu starten?";
            if (Msg(text, MessageBoxIcon.Question, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button1, "Als Administrator neu starten") != DialogResult.Yes) return;

            string file = Path.Combine(CfgDir, "admin-neustart.json");
            try { Directory.CreateDirectory(CfgDir); s.Save(file); }
            catch (Exception ex) { Msg("Die Einstellungen konnten nicht übergeben werden:\n" + ex.Message, MessageBoxIcon.Warning); return; }
            try
            {
                var psi = new ProcessStartInfo(Application.ExecutablePath, $"{Robo.Quote(file)} /neustart")
                { UseShellExecute = true, Verb = "runas", WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath) };
                Process.Start(psi);
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                SetStatus("Neustart abgebrochen – die Bestätigung wurde abgelehnt.", Theme.Warning);
                try { File.Delete(file); } catch (Exception dx) { Diag.Ignored(dx); }
                return;
            }
            catch (Exception ex)
            {
                Msg("Der Neustart als Administrator ist nicht möglich:\n" + ex.Message, MessageBoxIcon.Warning);
                try { File.Delete(file); } catch (Exception dx) { Diag.Ignored(dx); }
                return;
            }
            SaveLast(ReadUi());
            Close();
        }
    }
}
