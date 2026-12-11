using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    // Fehlerliste, Netzwerk-Anmeldung und Explorer-Kontextmenü (neu in 1.4).
    public sealed partial class MainForm
    {
        private readonly List<FailedItem> failures = new List<FailedItem>();
        private string queueNoun = "Warteschlange";
        private string lastShareUser = "";

        // =====================================================================
        //  Fehlerliste
        // =====================================================================
        /// <summary>Neuer Lauf (einzeln, Warteschlange, Befehlszeile, erneuter Versuch): Fehlerliste leeren.</summary>
        private void BeginRunSet(bool keepRecords = false)
        {
            failures.Clear();
            if (!keepRecords) runRecords.Clear();
            UpdateFailuresUi();
            UpdateReportUi();
        }

        private void AddFailures(List<FailedItem> items, Settings job)
        {
            foreach (var f in items) { f.Job = job; failures.Add(f); }
            failuresNow += items.Count;
        }

        private void UpdateFailuresUi()
        {
            if (miFailures == null) return;
            miFailures.Enabled = failures.Count > 0;
            miFailures.Text = L.T(failures.Count > 0 ? $"Fehler&liste ({failures.Count:N0}) …" : "Fehler&liste …");
        }

        private void ShowFailures()
        {
            if (failures.Count == 0) { Msg("Beim letzten Lauf ist kein Fehler aufgetreten.", heading: "Fehlerliste"); return; }
            bool retry, admin;
            using (var dlg = new FailuresDialog(failures.ToList(), !busy && !queueRunning && !cliMode))
            {
                dlg.ShowDialog(this);
                retry = dlg.Retry; admin = dlg.RestartAdmin;
            }
            if (retry) RetryFailures();
            else if (admin) RestartAsAdmin("Einige Dateien konnten wegen fehlender Rechte nicht kopiert werden („Zugriff verweigert“).");
        }

        private static string ParentRel(string rel)
        {
            int i = Math.Max(rel.LastIndexOf('\\'), rel.LastIndexOf(Robo.Sep));
            return i < 0 ? "" : rel.Substring(0, i);
        }

        private static string LeafRel(string rel)
        {
            int i = Math.Max(rel.LastIndexOf('\\'), rel.LastIndexOf(Robo.Sep));
            return i < 0 ? rel : rel.Substring(i + 1);
        }

        /// <summary>Einstellungen für einen erneuten Versuch: nie löschen, keine Versionen, kein fremdes Protokoll überschreiben.</summary>
        private static Settings RetrySettings(Settings job, bool forceFiles)
        {
            var c = job.Clone();
            c.Mode = "Copy";
            string extra = (job.ExtraArgs ?? "").Trim();
            if (forceFiles) extra += " /IS";                // auch kopieren, wenn robocopy die (Teil-)Datei für gleich hält
            if (job.Mode == "Move") extra += " /MOV";       // beim Verschieben: nur Dateien verschieben, keine Ordner löschen
            c.ExtraArgs = extra.Trim();
            c.PreScan = false;
            c.Versioning = false;
            c.LogFile = "";
            c.AfterRun = "None";
            return c;
        }

        /// <summary>Nur die fehlgeschlagenen Dateien/Ordner erneut kopieren – je Ordner ein robocopy-Aufruf.</summary>
        private async void RetryFailures()
        {
            if (busy || queueRunning || preparing) return;
            var items = failures.Where(f => f.Job != null && f.Rel != null).ToList();
            if (items.Count == 0) return;

            var jobs = new List<Job>();
            foreach (var g in items.GroupBy(f => f.Job))
            {
                var job = g.Key;
                string src = Robo.NormalizePath(job.Source), dst = Robo.NormalizePath(job.Destination);
                string At(string root, string rel) => rel.Length == 0 ? root : Robo.JoinRel(root, rel);

                var dirs = g.Where(f => f.IsDir).Select(f => f.Rel).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                dirs = dirs.Where(d => !dirs.Any(o => o != d && (o.Length == 0 || d.StartsWith(o + Robo.Sep, StringComparison.OrdinalIgnoreCase) ||
                                                                 d.StartsWith(o + "\\", StringComparison.OrdinalIgnoreCase)))).ToList();
                bool InDir(string rel) => dirs.Any(d => d.Length == 0 || rel.StartsWith(d + Robo.Sep, StringComparison.OrdinalIgnoreCase) ||
                                                        rel.StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase));
                foreach (var d in dirs)
                {
                    var c = RetrySettings(job, false);
                    c.Source = At(src, d); c.Destination = At(dst, d);
                    if (job.Mode == "Mirror") c.Subdirs = "E";
                    jobs.Add(new Job { Name = (d.Length == 0 ? "Gesamter Ordner" : d) + "  (Ordner)", Settings = c });
                }
                foreach (var fg in g.Where(f => !f.IsDir && !InDir(f.Rel)).GroupBy(f => ParentRel(f.Rel), StringComparer.OrdinalIgnoreCase))
                {
                    var names = fg.Select(f => LeafRel(f.Rel)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    var c = RetrySettings(job, true);
                    c.Source = At(src, fg.Key); c.Destination = At(dst, fg.Key);
                    c.Subdirs = "None";
                    c.FileFilter = string.Join(";", names);
                    jobs.Add(new Job { Name = (fg.Key.Length == 0 ? "Oberste Ebene" : fg.Key) + " – " + Pl(names.Count, "Datei", "Dateien"), Settings = c });
                }
            }
            if (jobs.Count == 0) return;

            BeginRunSet(true);
            queueNoun = "Erneuter Versuch";
            Log();
            Log($">>> Erneuter Versuch: {Pl(items.Count, "Eintrag", "Einträge")} aus der Fehlerliste – nur diese werden kopiert.");
            var before = ReadUi();
            JobsResult res;
            try { res = await RunJobs(jobs, false, false, false); }
            finally { queueNoun = "Warteschlange"; }
            ApplySettings(before);
            if (failures.Count == 0 && res.Worst < 8)
            {
                Log(">>> Erneuter Versuch erfolgreich – die Fehlerliste ist leer.");
                SetStatus("Erneuter Versuch erfolgreich – keine Fehler mehr.", Theme.Success);
            }
            AfterRun(res.Last ?? before, false, res.Status, res.Color, res.Duration, false);
        }

        // =====================================================================
        //  Netzwerkfreigaben: Anmeldung
        // =====================================================================
        /// <summary>
        /// Prüft UNC-Freigaben von Quelle und Ziel. Nicht erreichbar → erst gespeicherte Windows-Anmeldung versuchen,
        /// dann (nur interaktiv) Anmeldedialog. false = Benutzer hat abgebrochen.
        /// </summary>
        private async Task<bool> EnsureSharesAsync(Settings s, bool interactive)
        {
            List<NetProfile> profiles = null;
            foreach (var path in new[] { s.Source, s.Destination })
            {
                string share = NetShare.ShareRoot(path), letter = NetShare.DriveLetter(path);
                if (share == null && letter == null) continue;
                profiles ??= NetProfileFile.Load();
                var prof = NetProfileFile.Match(profiles, path);
                if (share == null && prof == null) continue;        // lokales Laufwerk oder Netzlaufwerk ohne Anmeldeprofil
                string root = share ?? letter + "\\";
                // Netzwerkzugriffe im Hintergrund: Ein nicht erreichbares NAS blockiert sonst das Fenster, bis Windows aufgibt (20–60 Sekunden).
                var r = await Task.Run(() =>
                {
                    if (Directory.Exists(root)) return (ok: true, code: 0, via: (string)null);
                    if (prof != null)
                    {
                        int c = NetLogin.Connect(prof);
                        if (c == 0 && Directory.Exists(root)) return (ok: true, code: 0, via: prof.Name);
                        if (share == null || c != 0) return (ok: false, code: c == 0 ? 53 : c, via: prof.Name);
                    }
                    int c2 = NetShare.Connect(share, null, null);
                    return (ok: c2 == 0 && Directory.Exists(share), code: c2, via: "");
                });
                if (r.ok)
                {
                    if (r.via == "") Log($">>> Verbunden mit {share} (gespeicherte Windows-Anmeldung).");
                    else if (r.via != null) Log($">>> Verbunden mit {root.TrimEnd('\\')} (Anmeldeprofil „{r.via}“).");
                    continue;
                }
                if (!string.IsNullOrEmpty(r.via))
                {
                    string why = await Task.Run(() => NetShare.Diagnose(r.code, prof.Share, prof.Letter));
                    Log($">>> Anmeldeprofil „{r.via}“ nicht verbunden – " + OneLine(why));
                }
                if (!interactive || share == null) continue;
                if (!LoginTo(share, r.code == 53 || r.code == 67 ? NetShare.ErrorText(r.code) : null)) return false;
            }
            return true;
        }

        /// <summary>Mehrzeilige Erklärung für eine Zeile der Ausgabe.</summary>
        private static string OneLine(string text) =>
            string.Join(" ", (text ?? "").Split('\n').Select(x => L.T(x.Trim())).Where(x => x.Length > 0));

        /// <summary>Extras › Anmeldeprofile für Netzlaufwerke.</summary>
        private void ShowNetProfiles()
        {
            using var dlg = new NetProfilesDialog(Log);
            dlg.ShowDialog(this);
        }

        /// <summary>Beim Programmstart: Profile mit „Beim Programmstart verbinden“ im Hintergrund verbinden.</summary>
        private async Task ConnectAutoProfiles()
        {
            List<NetProfile> auto;
            try { auto = NetProfileFile.Load().Where(p => p.AutoConnect).ToList(); } catch (Exception dx) { Diag.Ignored(dx); return; }
            foreach (var p in auto)
            {
                var r = await Task.Run(() => NetLogin.IsConnected(p) ? (done: true, code: 0) : (done: false, code: NetLogin.Connect(p)));
                if (IsDisposed) return;
                if (r.done) continue;
                string where = p.Letter.Length > 0 ? p.Letter + " → " + p.Share : p.Share;
                if (r.code == 0)
                {
                    bool dav = await Task.Run(() => NetLogin.OverWebDav(p));
                    if (IsDisposed) return;
                    Log($">>> Anmeldeprofil „{p.Name}“: verbunden ({where})" + (dav ? " – " + WebDav.ConnectedNote(p.Server) : ""));
                }
                else
                {
                    string why = await Task.Run(() => NetShare.Diagnose(r.code, p.Share, p.Letter));
                    if (IsDisposed) return;
                    Log($">>> Anmeldeprofil „{p.Name}“ nicht verbunden – " + OneLine(why));
                }
            }
        }

        /// <summary>Quelle/Ziel prüfen, ohne das Fenster zu blockieren. Rückgabe: (weiter?, Fehlermeldung).</summary>
        private async Task<(bool go, string error)> CheckPathsAsync(Settings s, bool interactive)
        {
            preparing = true;
            bool startWas = btnStart.Enabled, testWas = btnTest.Enabled;
            btnStart.Enabled = btnTest.Enabled = btnPreview.Enabled = false;
            UseWaitCursor = true;
            SetStatus("Quelle und Ziel werden geprüft …");
            try
            {
                if (!await EnsureSharesAsync(s, interactive)) return (false, null);
                return (true, await Task.Run(() => Validate(s)));
            }
            finally
            {
                preparing = false; UseWaitCursor = false;
                if (!busy) { btnStart.Enabled = btnPreview.Enabled = startWas; btnTest.Enabled = testWas; SetStatus("Bereit."); }
            }
        }

        /// <summary>Ordnerprüfung im Hintergrund (für Extras-Funktionen) – sperrt so lange weitere Starts.</summary>
        private async Task<bool> DirsExistAsync(params string[] dirs)
        {
            preparing = true; UseWaitCursor = true;
            try { return await Task.Run(() => dirs.All(d => d.Length > 0 && Directory.Exists(d))); }
            finally { preparing = false; UseWaitCursor = false; }
        }

        private bool LoginTo(string share, string error)
        {
            using var dlg = new LoginDialog(share, lastShareUser, $"„{share}“ ist nicht erreichbar oder verlangt eine Anmeldung.");
            if (error != null) dlg.ShowError(error);
            if (dlg.ShowDialog(this) != DialogResult.OK) return false;
            lastShareUser = dlg.User;
            Log($">>> Verbunden mit {dlg.Share} als {dlg.User}" + (dlg.Saved ? " – Anmeldung in Windows gespeichert (auch für geplante Aufgaben)." : "."));
            SetStatus($"Verbunden mit {dlg.Share}.", Theme.Success);
            return true;
        }

        private void ConnectShareManually()
        {
            string share = NetShare.ShareRoot(tbDest.Text) ?? NetShare.ShareRoot(tbSource.Text) ?? "\\\\";
            using var dlg = new LoginDialog(share, lastShareUser, "Verbindung zu einer Freigabe herstellen, z. B. wenn das NAS Benutzer und Passwort verlangt.");
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            lastShareUser = dlg.User;
            Log($">>> Verbunden mit {dlg.Share} als {dlg.User}" + (dlg.Saved ? " – Anmeldung in Windows gespeichert." : "."));
            SetStatus($"Verbunden mit {dlg.Share}.", Theme.Success);
        }

        // =====================================================================
        //  Explorer-Kontextmenü
        // =====================================================================
        private static string ExeLocationHint(string exe)
        {
            string l = exe.ToLowerInvariant();
            if (AppPaths.Portable)
                return $"Portable-Version: Der Eintrag wird in Windows auf diesem PC gespeichert und startet das Programm von „{Path.GetDirectoryName(exe)}“. " +
                       "Ändert sich der Laufwerksbuchstabe (z. B. beim USB-Stick), funktioniert er nicht mehr.";
            return l.Contains(@"\downloads\") || l.Contains(@"\temp\") || l.Contains(@"\desktop\")
                ? $"Das Programm liegt in „{Path.GetDirectoryName(exe)}“. Der Eintrag startet es von dort – besser vorher an einen festen Ort legen (z. B. C:\\Tools)."
                : null;
        }

        private void SyncShellMenu()
        {
            string exe = Application.ExecutablePath;
            try
            {
                // Programm wurde verschoben: Eintrag still auf den neuen Ort umstellen
                if (ShellMenu.IsInstalled && !ShellMenu.PointsTo(exe) && ExeLocationHint(exe) == null) ShellMenu.Install(exe);
                // Eintrag einer Version bis 1.9 (anderer Name): entfernen und neu eintragen
                if (ShellMenu.RemoveLegacy() && !ShellMenu.IsInstalled && ExeLocationHint(exe) == null) ShellMenu.Install(exe);
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            if (miShellMenu != null) miShellMenu.Checked = ShellMenu.IsInstalled;
        }

        private void ToggleShellMenu()
        {
            string exe = Application.ExecutablePath;
            try
            {
                if (ShellMenu.IsInstalled)
                {
                    ShellMenu.Uninstall();
                    SetStatus("Explorer-Kontextmenü entfernt.");
                }
                else
                {
                    string hint = ExeLocationHint(exe);
                    if (hint != null && Msg(hint + "\n\nTrotzdem eintragen?", MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                    ShellMenu.Install(exe);
                    SetStatus("Explorer-Kontextmenü eingetragen.", Theme.Success);
                    Msg($"Rechtsklick auf einen Ordner oder ein Laufwerk › „{ShellMenu.Text.Replace(" …", "\u00A0…")}“ öffnet HPC Copy&Sync mit diesem Ordner als Quelle.\n\n" +
                        "Windows 11: Der Eintrag steht unter „Weitere Optionen anzeigen“ (oder Umschalt+F10).\n\n" +
                        "Gilt nur für Ihr Benutzerkonto, Administratorrechte sind nicht nötig. Ausschalten: Extras › Im Explorer-Kontextmenü anzeigen.",
                        heading: "Explorer-Kontextmenü");
                }
            }
            catch (Exception ex) { Msg("Das Kontextmenü konnte nicht geändert werden:\n" + ex.Message, MessageBoxIcon.Warning); }
            miShellMenu.Checked = ShellMenu.IsInstalled;
        }

        /// <summary>Start aus dem Explorer (/quelle): Ordner als Quelle übernehmen, Ziel von zuletzt behalten.</summary>
        private void ApplyCliPaths()
        {
            if (string.IsNullOrEmpty(cli.Source) && string.IsNullOrEmpty(cli.Dest)) return;
            if (!string.IsNullOrEmpty(cli.Source)) tbSource.Text = Robo.NormalizePath(cli.Source);
            if (!string.IsNullOrEmpty(cli.Dest)) tbDest.Text = Robo.NormalizePath(cli.Dest);
            if (!string.IsNullOrEmpty(cli.Source) && string.IsNullOrEmpty(cli.Dest))
            {
                tbDest.Focus(); tbDest.SelectAll();
                SetStatus("Quelle übernommen: " + tbSource.Text + " – jetzt Ziel prüfen, dann Testlauf (F6) oder Starten (F5).", Theme.Success);
            }
            else SetStatus("Quelle und Ziel übernommen.", Theme.Success);
            Log($"Quelle aus dem Explorer übernommen: {tbSource.Text}");
        }
    }
}
