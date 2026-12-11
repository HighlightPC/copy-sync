using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    // Neu in 2.0: Löschbremse, Abgleich in beide Richtungen, Vorschau der Änderungen, Überwachung
    public partial class MainForm
    {
        private bool interactiveRun;     // Lauf über „Starten“ im Fenster – Rückfragen sind möglich
        private bool watchRunning;

        // =====================================================================
        //  Löschbremse
        // =====================================================================
        /// <summary>true = trotzdem löschen. Ohne Bediener wird nie gelöscht.</summary>
        private bool ConfirmGuard(string what, string src, string dst)
        {
            if (Unattended && !interactiveRun) return false;
            string q = "LÖSCHBREMSE\n\n" + L.T(what) + $"\n\nQuelle:  {src}\nZiel:      {dst}\n\n" +
                       "Das passiert zum Beispiel, wenn ein Laufwerk nicht eingehängt ist oder der falsche Ordner gewählt wurde.\n\nTrotzdem fortfahren und löschen?";
            return Msg(q, MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        // =====================================================================
        //  Abgleich in beide Richtungen
        // =====================================================================
        private async Task ExecuteTwoWay(Settings s, bool dryRun, RunOutcome outcome)
        {
            string a = Robo.NormalizePath(s.Source), b = Robo.NormalizePath(s.Destination);
            Settings fwd = s.TwoWayPass(false), back = s.TwoWayPass(true);
            var roots = s.TwoWayVersionRoots();
            SyncPlan plan = null;
            int deleted = 0, deleteFailed = 0;
            var begun = DateTime.Now;
            chainMore = true;
            try
            {
                if (Robo.PurgesDestination(s) || Robo.DeletesSource(s))
                {
                    Log(">>> Abgleichen: Die Schalter /MIR, /PURGE, /MOV und /MOVE unter „Weitere Parameter“ sind in diesem Modus nicht erlaubt – sie würden auf beiden Seiten löschen.");
                    EndTwoWay(s, outcome, "Nicht gestartet – löschende Schalter unter „Weitere Parameter“ sind beim Abgleichen nicht erlaubt.", Theme.Error, true);
                    return;
                }
                // 1) Löschungen seit dem letzten Abgleich erkennen und übertragen
                if (s.TwoWayDeletes)
                {
                    SetBusy(true);
                    stopRequested = false;
                    phase = Phase.Scan;
                    Log();
                    Log(new string('=', 90));
                    Log($"{DateTime.Now:dd.MM.yyyy HH:mm:ss}   Abgleichen – Löschungen übertragen{(dryRun ? "   –   TESTLAUF: es wird nichts verändert" : "")}");
                    Log(new string('=', 90));
                    SetStatus("Abgleich: Bestand beider Seiten wird erfasst …");
                    var state = await Task.Run(() => SyncState.Load(a, b));
                    if (state == null)
                        Log("Abgleich: Erster Lauf für dieses Ordnerpaar – es wird nur zusammengeführt und nichts gelöscht. Ab dem nächsten Lauf werden Löschungen übertragen.");
                    else
                    {
                        var ta = Task.Run(() => SyncState.Scan(a, fwd, roots, () => stopRequested));
                        var tb = Task.Run(() => SyncState.Scan(b, fwd, roots, () => stopRequested));
                        SyncScan sa = await ta, sb = await tb;
                        if (stopRequested)
                        {
                            Log(">>> Abgebrochen.");
                            EndTwoWay(s, outcome, "Abgebrochen.", Theme.Warning, false);
                            return;
                        }
                        if (sa.Errors > 0 || sb.Errors > 0 || sa.RootMissing || sb.RootMissing)
                            Log($">>> Abgleich: Nicht alle Ordner waren lesbar ({(sa.FirstError.Length > 0 ? sa.FirstError : sb.FirstError.Length > 0 ? sb.FirstError : "Ordner fehlt")}) – Löschungen werden in diesem Lauf nicht übertragen.");
                        else
                        {
                            plan = SyncState.Plan(state, sa, sb, s.DST);
                            Log($"Abgleich: {state.Files.Count:N0} Dateien im gemerkten Stand  ·  in der Quelle gelöscht: {plan.InDest:N0}  ·  im Ziel gelöscht: {plan.InSource:N0}");
                            if (plan.Conflicts.Count > 0)
                            {
                                Log($">>> {Pl(plan.Conflicts.Count, "Datei wurde", "Dateien wurden")} auf einer Seite gelöscht, auf der anderen aber geändert – dort wird nichts gelöscht, die geänderte Fassung wird zurückkopiert:");
                                foreach (var c in plan.Conflicts.Take(20)) Log("    " + c);
                                if (plan.Conflicts.Count > 20) Log($"    … und {plan.Conflicts.Count - 20:N0} weitere");
                            }
                            // Löschbremse – eine leere Seite stoppt immer, auch wenn die Bremse ausgeschaltet ist
                            foreach (bool inSource in new[] { false, true })
                            {
                                long n = inSource ? plan.InSource : plan.InDest;
                                var g = DeleteGuard.Check(n, state.Files.Count, inSource ? sb.Files.Count : sa.Files.Count, s.DeleteGuardPercent);
                                if (!g.Hit || (!g.SourceEmpty && !s.DeleteGuard)) continue;
                                string what = DeleteGuard.Describe(g, inSource);
                                Log(">>> LÖSCHBREMSE: " + what);
                                if (dryRun) { Log(">>> Im echten Lauf wird an dieser Stelle nachgefragt; ein Lauf ohne Bediener (Aufgabe, Warteschlange) bricht ab."); continue; }
                                if (ConfirmGuard(what, a, b)) { Log(">>> Löschbremse: vom Benutzer bestätigt – es wird fortgefahren."); continue; }
                                Log(">>> Nicht gestartet – es wurde nichts gelöscht und nichts kopiert.");
                                EndTwoWay(s, outcome, "Nicht gestartet – Löschbremse: zu viele Löschungen.", Theme.Error, true);
                                return;
                            }
                            if (plan.Deletes.Count > 0 && dryRun)
                            {
                                foreach (var d in plan.Deletes.Take(200))
                                    Log("    würde gelöscht   " + Robo.JoinRel(d.InSource ? a : b, d.Rel));
                                if (plan.Deletes.Count > 200) Log($"    … und {plan.Deletes.Count - 200:N0} weitere");
                                Log(">>> Hinweis zum Testlauf: Diese Dateien sind noch vorhanden und erscheinen unten deshalb als „zu kopieren“.");
                            }
                            else if (plan.Deletes.Count > 0)
                            {
                                SetStatus("Abgleich: Löschungen werden übertragen …");
                                string stamp = begun.ToString(Versioner.StampFormat);
                                string vb = s.Versioning ? Robo.JoinRel(fwd.VersionRoot(), stamp) : null, va = s.Versioning ? Robo.JoinRel(back.VersionRoot(), stamp) : null;
                                var rb = await Task.Run(() => SyncState.Apply(plan, false, b, vb, () => stopRequested));
                                var ra = await Task.Run(() => SyncState.Apply(plan, true, a, va, () => stopRequested));
                                foreach (var m in rb.messages.Concat(ra.messages).Take(200)) Log(m);
                                deleted = rb.done + ra.done; deleteFailed = rb.failed + ra.failed;
                                if (deleted > 200) Log($"    … und {deleted - 200:N0} weitere");
                                Log($">>> Löschungen übertragen: {Pl(deleted, "Datei", "Dateien")}" + (s.Versioning ? " in den Versionsordner verschoben" : " gelöscht") +
                                    (deleteFailed > 0 ? $" – {Pl(deleteFailed, "Fehler", "Fehler")}" : ""));
                                if (stopRequested)
                                {
                                    Log(">>> Abgebrochen.");
                                    EndTwoWay(s, outcome, "Abgebrochen.", Theme.Warning, false);
                                    return;
                                }
                            }
                        }
                    }
                }

                // 2) Hinweg und Rückweg – jeweils gewinnt die neuere Datei
                var o1 = new RunOutcome();
                passLabel = "Abgleichen – Hinweg (Quelle → Ziel)";
                await ExecuteRunCore(fwd, dryRun, o1);
                RunOutcome o2 = null;
                if (!o1.Stopped && o1.Code >= 0 && o1.Code < 16)
                {
                    o2 = new RunOutcome();
                    passLabel = "Abgleichen – Rückweg (Ziel → Quelle)";
                    await ExecuteRunCore(back, dryRun, o2);
                }
                passLabel = null;

                // 3) Stand merken: nur was jetzt auf beiden Seiten gleich vorhanden ist
                bool finished = o2 != null && !o2.Stopped && o2.Code >= 0 && o2.Code < 16;
                if (s.TwoWayDeletes && !dryRun && finished)
                {
                    SetBusy(true);
                    phase = Phase.Scan;
                    SetStatus("Abgleich: Stand wird gemerkt …");
                    var ta = Task.Run(() => SyncState.Scan(a, fwd, roots, () => false));
                    var tb = Task.Run(() => SyncState.Scan(b, fwd, roots, () => false));
                    SyncScan sa = await ta, sb = await tb;
                    if (sa.Errors > 0 || sb.Errors > 0 || sa.RootMissing || sb.RootMissing)
                        Log(">>> Abgleich: Der Stand konnte nicht vollständig erfasst werden – der bisherige bleibt gültig.");
                    else
                    {
                        var common = SyncState.Common(sa, sb, s.DST);
                        bool saved = await Task.Run(() => SyncState.Save(a, b, common));
                        Log(saved ? $"Abgleich: Stand gemerkt – {common.Files.Count:N0} Dateien sind auf beiden Seiten gleich."
                                  : ">>> Abgleich: Der Stand ließ sich nicht speichern – beim nächsten Lauf werden keine Löschungen übertragen.");
                    }
                    FlushOutput();
                    phase = Phase.None;
                    SetBusy(false);
                }

                // 4) Gesamtergebnis
                long c1 = o1.Sum != null && o1.Sum.Valid ? o1.Sum.FilesCopied : 0, c2 = o2?.Sum != null && o2.Sum.Valid ? o2.Sum.FilesCopied : 0;
                long b1 = o1.Sum != null && o1.Sum.Valid ? o1.Sum.BytesCopied : 0, b2 = o2?.Sum != null && o2.Sum.Valid ? o2.Sum.BytesCopied : 0;
                long failed = (o1.Sum != null && o1.Sum.Valid ? o1.Sum.FilesFailed + o1.Sum.DirsFailed : 0) + (o2?.Sum != null && o2.Sum.Valid ? o2.Sum.FilesFailed + o2.Sum.DirsFailed : 0) + deleteFailed;
                bool stopped = o1.Stopped || (o2?.Stopped ?? false);
                int planned = plan?.Deletes.Count ?? 0;
                Color color = o1.Color == Theme.Error || o2?.Color == Theme.Error || deleteFailed > 0 ? Theme.Error
                            : o1.Color == Theme.Warning || o2?.Color == Theme.Warning ? Theme.Warning : Theme.Success;
                string status;
                if (stopped) status = "Abgebrochen.";
                else if (o2 == null) status = o1.Status;
                else if (dryRun)
                    status = planned > 0 ? $"Testlauf fertig – zu kopieren: {c1:N0} ins Ziel und {c2:N0} in die Quelle; zu löschen: {planned:N0}."
                                         : $"Testlauf fertig – ins Ziel würden {c1:N0} Dateien kopiert, in die Quelle {c2:N0}.";
                else if (color == Theme.Error) status = "Abgleich fertig – mit Fehlern (siehe Ausgabe).";
                else if (o1.VerifyProblems + o2.VerifyProblems > 0) status = $"Abgleich fertig – aber die Prüfung meldet {Pl(o1.VerifyProblems + o2.VerifyProblems, "Abweichung", "Abweichungen")} (siehe Ausgabe).";
                else if (c1 + c2 + deleted == 0) status = "Abgleich fertig – beide Seiten waren bereits gleich.";
                else status = deleted > 0 ? $"Abgleich fertig – kopiert: {c1:N0} ins Ziel und {c2:N0} in die Quelle; gelöscht: {deleted:N0}."
                                          : $"Abgleich fertig – {c1:N0} ins Ziel kopiert, {c2:N0} in die Quelle.";

                outcome.Code = o2 == null ? o1.Code : Math.Max(0, o1.Code) | Math.Max(0, o2.Code);
                if (deleteFailed > 0 && outcome.Code >= 0 && outcome.Code < 8) outcome.Code |= 8;
                outcome.Status = status; outcome.Color = color; outcome.Stopped = stopped;
                outcome.Duration = o1.Duration + (o2?.Duration ?? TimeSpan.Zero);
                outcome.VerifyProblems = o1.VerifyProblems + (o2?.VerifyProblems ?? 0);
                if (o2 != null)
                {
                    Log($">>> Abgleich gesamt: {c1:N0} → Ziel ({Fmt.Bytes(b1)})  ·  {c2:N0} → Quelle ({Fmt.Bytes(b2)})  ·  {(dryRun ? planned : deleted):N0} gelöscht  ·  {failed:N0} Fehler");
                    var stats = new List<Stat>
                    {
                        new Stat(dryRun ? "Ins Ziel" : "Ins Ziel kopiert", $"{c1:N0}", Fmt.Bytes(b1), Theme.Heading),
                        new Stat(dryRun ? "In die Quelle" : "In die Quelle kopiert", $"{c2:N0}", Fmt.Bytes(b2), Theme.Heading),
                    };
                    if (s.TwoWayDeletes) stats.Add(new Stat(dryRun ? "Zu löschen" : "Gelöscht", $"{(dryRun ? planned : deleted):N0}", s.Versioning ? "in den Versionsordner" : "auf der Gegenseite", (dryRun ? planned : deleted) > 0 ? Theme.Accent : Theme.Heading));
                    stats.Add(failuresNow > 0 && !dryRun
                        ? new Stat("Fehler", $"{Math.Max(failed, failuresNow):N0}", "Fehlerliste ›", Theme.Error) { Click = () => ShowFailures() }
                        : new Stat("Fehler", $"{failed:N0}", failed > 0 ? "siehe Ausgabe" : "keine", failed > 0 ? Theme.Error : Theme.Heading));
                    stats.Add(new Stat("Dauer", Fmt.Duration(outcome.Duration), "", Theme.Heading));
                    string title = stopped ? "Abgebrochen" : dryRun ? "Testlauf fertig – es wurde nichts verändert"
                                 : color == Theme.Error ? "Abgleich fertig – mit Fehlern" : c1 + c2 + deleted == 0 ? "Abgleich fertig – beide Seiten waren bereits gleich" : "Abgleich fertig – erfolgreich";
                    runPanel.SetResult(title, stopped ? Theme.Warning : color, stats, dryRun ? "Starten (F5) führt den Vorgang aus" : cliMode ? "" : "Bericht: Strg+B");
                    SetStatus(status, stopped ? Theme.Warning : color);
                }
            }
            finally
            {
                passLabel = null;
                chainMore = false;
                if (closeWhenDone) BeginInvoke(new Action(Close));
            }
        }

        /// <summary>Abgleich vor dem Kopieren beendet (Abbruch, Löschbremse).</summary>
        private void EndTwoWay(Settings s, RunOutcome outcome, string status, Color color, bool record)
        {
            phase = Phase.None;
            FlushOutput();
            SetBusy(false);
            SetStatus(status, color);
            outcome.Code = -1; outcome.Status = status; outcome.Color = color; outcome.Stopped = stopRequested;
            if (record) RecordNotStarted(currentJobName, s, status);
        }

        // =====================================================================
        //  Vorschau der Änderungen
        // =====================================================================
        private async void ShowPreview()
        {
            if (busy || queueRunning || preparing) return;
            var s = ReadUi();
            var (go, err) = await CheckPathsAsync(s, true);
            if (!go) return;
            if (err != null) { Msg(err, MessageBoxIcon.Warning); return; }
            string src = Robo.NormalizePath(s.Source), dst = Robo.NormalizePath(s.Destination);
            List<ChangeItem> items = null;
            string problem = null, note = null;
            SetBusy(true);
            stopRequested = false;
            runPriority = "Normal";
            phase = Phase.Scan;
            SetStatus("Vorschau: Änderungen werden ermittelt …");
            try
            {
                async Task<List<string>> List(Settings x)
                {
                    var lines = new List<string>();
                    var sp = scanProgress = new ScanProgress();
                    int code = await RunRobocopy(Versioner.BuildListArgs(x), l => { sp.Feed(l); lock (lines) lines.Add(l); });
                    if (code >= 16 && !stopRequested) problem = "robocopy konnte Quelle oder Ziel nicht auflisten (Exitcode " + code + ").";
                    return lines;
                }
                if (!s.TwoWay)
                {
                    var lines = await List(s);
                    if (problem == null && !stopRequested)
                        items = await Task.Run(() => ChangeList.Parse(lines, src, dst, Robo.PurgesDestination(s)));
                    if (s.Mode == "Move") note = "Verschieben: Die kopierten Dateien werden danach in der Quelle gelöscht.";
                }
                else
                {
                    Settings fwd = s.TwoWayPass(false), back = s.TwoWayPass(true);
                    var l1 = await List(fwd);
                    var l2 = problem == null && !stopRequested ? await List(back) : new List<string>();
                    if (problem == null && !stopRequested)
                    {
                        var roots = s.TwoWayVersionRoots();
                        bool dstFlag = s.DST, wantDeletes = s.TwoWayDeletes;
                        string firstRun = null;
                        items = await Task.Run(() =>
                        {
                            var all = ChangeList.Parse(l1, src, dst, false);
                            all.AddRange(ChangeList.Parse(l2, dst, src, false, true));
                            if (!wantDeletes) return all;
                            var state = SyncState.Load(src, dst);
                            if (state == null) { firstRun = "Erster Abgleich für dieses Ordnerpaar: Es wird nur zusammengeführt, nichts gelöscht."; return all; }
                            SyncScan sa = SyncState.Scan(src, fwd, roots, () => stopRequested), sb = SyncState.Scan(dst, fwd, roots, () => stopRequested);
                            if (sa.Errors > 0 || sb.Errors > 0 || sa.RootMissing || sb.RootMissing) { firstRun = "Nicht alle Ordner waren lesbar – Löschungen würden in diesem Lauf nicht übertragen."; return all; }
                            var plan = SyncState.Plan(state, sa, sb, dstFlag);
                            // Was gelöscht wird, taucht im Auflisten noch als „zu kopieren“ auf – dort entfernen
                            var delA = new HashSet<string>(plan.Deletes.Where(d => d.InSource).Select(d => d.Rel), StringComparer.OrdinalIgnoreCase);
                            var delB = new HashSet<string>(plan.Deletes.Where(d => !d.InSource).Select(d => d.Rel), StringComparer.OrdinalIgnoreCase);
                            all.RemoveAll(i => i.Back ? delB.Contains(i.Rel) : delA.Contains(i.Rel));
                            all.AddRange(plan.Deletes.Select(d => new ChangeItem { Kind = ChangeKind.Delete, Rel = d.Rel, Size = d.Size, Back = d.InSource }));
                            return all;
                        });
                        note = firstRun;
                    }
                }
            }
            catch (Exception ex) { problem = ex.Message; }
            finally
            {
                phase = Phase.None;
                SetBusy(false);
                ShowIdlePanel();
            }
            if (stopRequested) { SetStatus("Vorschau abgebrochen.", Theme.Warning); return; }
            if (problem != null || items == null) { SetStatus("Vorschau nicht möglich.", Theme.Error); Msg("Die Vorschau konnte nicht erstellt werden:\n\n" + (problem ?? ""), MessageBoxIcon.Warning); return; }
            SetStatus(items.Count == 0 ? "Vorschau: nichts zu tun – alles ist aktuell." : $"Vorschau: {items.Count:N0} Änderungen.", Theme.Success);
            if (items.Count == 0) { Msg("Es gibt nichts zu tun – Quelle und Ziel sind bereits auf dem gleichen Stand.", MessageBoxIcon.Information, heading: "Vorschau"); return; }

            List<string> skipDirs;
            Settings run;
            using (var dlg = new PreviewDialog(s, items, note, SavePreviewProfile, AddPreviewToQueue))
            {
                var res = dlg.ShowDialog(this);
                // Per Rechtsklick ausgeschlossene Dateien und Ordner bleiben im Filter stehen – auch ohne Start
                List<string> xf = dlg.FilterFiles(), xd = dlg.FilterDirs();
                if (xf.Count + xd.Count > 0)
                {
                    tbExclFiles.Text = PreviewDialog.AppendList(tbExclFiles.Text, xf);
                    tbExclDirs.Text = PreviewDialog.AppendList(tbExclDirs.Text, xd);
                    SetStatus("Ausschlüsse aus der Vorschau stehen jetzt unter Optionen › Filter.", Theme.Success);
                }
                if (res != DialogResult.OK) return;
                skipDirs = dlg.SkippedDirs;
                s = dlg.BuildSettings(false);
                run = dlg.BuildSettings(true);
            }
            SaveLast(s);
            BeginRunSet();
            if (skipDirs.Count > 0) Log($">>> Vorschau: für diesen Lauf abgewählte Ordner: {string.Join(", ", skipDirs)}");
            RunOutcome o;
            interactiveRun = true;
            try { o = await ExecuteRun(run, false); }
            finally { interactiveRun = false; }
            await AutoReport();
            AfterRun(run, false, o.Status, o.Color, o.Duration, false);
        }

        private bool SavePreviewProfile(Settings x)
        {
            Directory.CreateDirectory(ProfileDir);
            using var dlg = new SaveFileDialog
            {
                Title = "Profil speichern", Filter = "Copy&Sync-Profil (*.json)|*.json|Alle Dateien (*.*)|*.*",
                FileName = DefaultJobName(x) + ".json", InitialDirectory = ProfileDir
            };
            if (dlg.ShowDialog(ActiveForm ?? this) != DialogResult.OK) return false;
            try { x.Save(dlg.FileName); SetStatus("Profil gespeichert: " + dlg.FileName, Theme.Success); return true; }
            catch (Exception ex) { Msg("Profil konnte nicht gespeichert werden:\n" + ex.Message, MessageBoxIcon.Error); return false; }
        }

        private bool AddPreviewToQueue(Settings x)
        {
            Directory.CreateDirectory(ProfileDir);
            using var dlg = new SaveFileDialog
            {
                Title = "Als Profil speichern und an die Warteschlange anhängen", Filter = "Copy&Sync-Profil (*.json)|*.json",
                FileName = DefaultJobName(x) + ".json", InitialDirectory = ProfileDir
            };
            if (dlg.ShowDialog(ActiveForm ?? this) != DialogResult.OK) return false;
            try
            {
                x.Save(dlg.FileName);
                var q = QueueFile.Load(QueuePath);
                if (!q.Profiles.Any(p => string.Equals(p, dlg.FileName, StringComparison.OrdinalIgnoreCase))) q.Profiles.Add(dlg.FileName);
                q.Save(QueuePath);
                SetStatus("An die Warteschlange angehängt: " + dlg.FileName, Theme.Success);
                Msg("Der Auftrag steht jetzt in der Warteschlange.\n\nStarten über Ausführen › Warteschlange.", MessageBoxIcon.Information, heading: "Warteschlange");
                return true;
            }
            catch (Exception ex) { Msg("Der Auftrag konnte nicht gespeichert werden:\n" + ex.Message, MessageBoxIcon.Error); return false; }
        }

        // =====================================================================
        //  Überwachung: bei Änderungen automatisch starten
        // =====================================================================
        private FolderWatch watch;           // null, solange auf das Laufwerk gewartet wird
        private Settings watchSettings;      // gesetzt = Überwachung eingeschaltet
        private Timer watchTimer;
        private DateTime watchQuietUntil;
        private ToolStripMenuItem miWatch;
        private bool watchProbing;
        private int watchTicks;
        private const int WatchDelaySeconds = 15;

        private async void ToggleWatch()
        {
            if (watchSettings != null) { StopWatch("Überwachung beendet."); return; }
            if (busy || queueRunning || preparing) return;
            var s = ReadUi();
            var (go, err) = await CheckPathsAsync(s, true);
            if (!go) return;
            if (err != null) { Msg(err, MessageBoxIcon.Warning); return; }
            string q = $"ÜBERWACHUNG: Sobald sich in {(s.TwoWay ? "Quelle oder Ziel" : "der Quelle")} etwas ändert, startet „{Robo.ModeName(s.Mode)}“ automatisch – ohne Rückfrage, mit den jetzt eingestellten Optionen.\n\n" +
                       $"Quelle:  {Robo.NormalizePath(s.Source)}\nZiel:      {Robo.NormalizePath(s.Destination)}\n\n" +
                       "Die Überwachung läuft, solange das Programm geöffnet ist. Wird das Laufwerk entfernt, wartet sie, bis es wieder angeschlossen ist. Die Löschbremse bleibt aktiv.\n\nJetzt einschalten?";
            if (Msg(q, MessageBoxIcon.Question, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;
            SaveLast(s);
            StartWatch(s, true);
        }

        private static List<string> WatchRoots(Settings s)
        {
            var roots = new List<string> { s.Source };
            if (s.TwoWay) roots.Add(s.Destination);
            return roots;
        }

        private static bool WatchRootsThere(Settings s)
        {
            try { return WatchRoots(s).All(r => Directory.Exists(Robo.JoinRel(Robo.NormalizePath(r), ""))); }
            catch (Exception dx) { Diag.Ignored(dx); return false; }
        }

        /// <summary>Überwachung einschalten. Ist das Laufwerk gerade nicht da, wird darauf gewartet.</summary>
        private bool StartWatch(Settings s, bool runNow)
        {
            StopWatch(null);
            watchSettings = s.Clone();
            if (watchTimer == null)
            {
                watchTimer = new Timer { Interval = 1000 };
                watchTimer.Tick += (o, e) => WatchTick();
            }
            watchTimer.Start();
            if (miWatch != null) miWatch.Checked = true;
            Log($">>> Überwachung eingeschaltet: {Robo.NormalizePath(s.Source)}{(s.TwoWay ? "  ⇄  " : "  →  ")}{Robo.NormalizePath(s.Destination)}  ({Robo.ModeName(s.Mode)})");
            if (!AttachWatch())
            {
                Log(">>> Überwachung: Quelle oder Ziel ist gerade nicht erreichbar – es wird gewartet, bis das Laufwerk angeschlossen ist.");
                SetStatus("Überwachung aktiv – wartet auf das Laufwerk.", Theme.Warning);
                return true;
            }
            SetStatus("Überwachung aktiv – wartet auf Änderungen.", Theme.Success);
            if (runNow) _ = RunWatch("Erster Lauf nach dem Einschalten.");
            return true;
        }

        private bool AttachWatch()
        {
            var s = watchSettings;
            if (s == null || !WatchRootsThere(s)) return false;
            var roots = WatchRoots(s);
            var w = new FolderWatch(roots, s.TwoWayVersionRoots());
            if (w.Count < roots.Count) { w.Dispose(); return false; }
            watch = w;
            return true;
        }

        private void StopWatch(string status)
        {
            if (watchSettings == null) return;
            watchTimer?.Stop();
            watch?.Dispose();
            watch = null; watchSettings = null;
            if (miWatch != null) miWatch.Checked = false;
            if (status != null) { Log(">>> " + status); if (!busy) SetStatus(status); }
        }

        private async void WatchTick()
        {
            if (watchSettings == null || busy || queueRunning || preparing || watchRunning) return;
            // Alle paar Sekunden: Ist das Laufwerk (noch) da?
            if (++watchTicks % 5 == 0 && !watchProbing)
            {
                var s = watchSettings;
                watchProbing = true;
                bool there;
                try { there = await Task.Run(() => WatchRootsThere(s)); }
                finally { watchProbing = false; }
                if (watchSettings != s || busy || watchRunning) return;
                if (watch == null && there && AttachWatch())
                {
                    _ = RunWatch("Das Laufwerk ist angeschlossen.");
                    return;
                }
                if (watch != null && !there)
                {
                    watch.Dispose();
                    watch = null;
                    Log(">>> Überwachung: Quelle oder Ziel ist nicht mehr erreichbar – es wird gewartet, bis das Laufwerk wieder angeschlossen ist.");
                    SetStatus("Überwachung aktiv – wartet auf das Laufwerk.", Theme.Warning);
                    return;
                }
            }
            if (watch == null) return;
            if (DateTime.UtcNow < watchQuietUntil) { watch.Reset(); return; }      // eigene Schreibzugriffe des letzten Laufs
            if (!watch.Dirty || (DateTime.UtcNow - watch.LastEvent).TotalSeconds < WatchDelaySeconds) return;
            _ = RunWatch("Änderung erkannt.");
        }

        private async Task RunWatch(string why)
        {
            if (watch == null || watchSettings == null || watchRunning) return;
            var s = watchSettings;
            watchRunning = true;
            watch.Reset();
            try
            {
                Log();
                Log(">>> Überwachung: " + why);
                var chk = await CheckPathsAsync(s, false);
                if (chk.error != null)
                {
                    Log(">>> Überwachung: Lauf nicht möglich – " + chk.error.Replace("\n", " "));
                    SetStatus("Überwachung: Lauf nicht möglich – " + chk.error.Split('\n')[0], Theme.Warning);
                    return;
                }
                BeginRunSet();
                var o = await ExecuteRun(s, false);
                await AutoReport();
                if (watchSettings != null && !o.Stopped && o.Color == Theme.Success) SetStatus(L.T("Überwachung aktiv") + " – " + L.T(o.Status), Theme.Success);
                if (o.Stopped) StopWatch("Überwachung beendet – der Lauf wurde abgebrochen.");
            }
            catch (Exception ex) { Log(">>> Überwachung: Fehler – " + ex.Message); }
            finally
            {
                // Beim Abgleich schreibt der Lauf selbst in die überwachten Ordner – diese Änderungen zählen nicht
                if (s != null && s.TwoWay) { watch?.Reset(); watchQuietUntil = DateTime.UtcNow.AddSeconds(5); }
                watchRunning = false;
            }
        }
    }
}
