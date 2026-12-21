using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Aufgabe planen / bearbeiten (ab 1.6 mit Reitern)
    // =========================================================================
    internal sealed class TaskEditDialog : HpcForm
    {
        public TaskOptions Options { get; private set; }
        /// <summary>Kennwort für „auch ohne Anmeldung“ – wird nur an die Aufgabenplanung übergeben, nie gespeichert.</summary>
        public string Password { get; private set; }
        /// <summary>Quelle, Ziel oder Modus wurden im Dialog geändert – dann steht hier das geänderte Profil (sonst null).</summary>
        public Settings ChangedJob { get; private set; }

        private static readonly (string Key, string Text)[] Kinds =
        {
            ("Daily", "Täglich"), ("Weekly", "Wöchentlich – an bestimmten Wochentagen"), ("Monthly", "Monatlich – an bestimmten Tagen"),
            ("MonthlyDow", "Monatlich – z. B. am ersten Montag"), ("Once", "Einmalig"),
            ("Logon", "Bei der Anmeldung"), ("Boot", "Beim Systemstart"), ("Drive", "Beim Anstecken eines Laufwerks (z. B. USB-Festplatte)"),
        };
        private static readonly string[] InstanceKeys = { "IgnoreNew", "Queue", "StopExisting" };
        private static readonly string[] NotifyKeys = { "Off", "Error", "Always" };
        private static readonly string[] ReportKeys = { "", "Html", "Pdf", "Both" };
        private static readonly string[] AttachKeys = { "Html", "Pdf", "Both" };
        private static readonly string[] ModeKeys = { "Copy", "Move", "Mirror", "TwoWay" };

        private sealed class Page : Panel
        {
            public readonly List<Control> Rows = new List<Control>();
            private readonly HashSet<Control> hidden = new HashSet<Control>();
            public Page() { BackColor = Theme.Card; }
            /// <summary>Zeile ein- oder ausblenden. (Control.Visible taugt hier nicht: es ist false, solange die Seite selbst nicht sichtbar ist.)</summary>
            public void Show(Control row, bool visible)
            {
                if (visible) hidden.Remove(row); else hidden.Add(row);
                row.Visible = visible;
            }
            public void Relayout()
            {
                int y = Theme.Px(4);
                foreach (var r in Rows) { if (hidden.Contains(r)) continue; r.Top = y; y = r.Bottom; }
            }
        }

        private readonly TaskOptions opts;
        private readonly string user;
        private readonly bool isAdmin;
        private readonly DateTime now;
        private readonly Segmented tabs;
        private readonly Page[] pages = new Page[6];
        private int LabelW => Px(112);
        private int PageW => W - 2 * Pad;

        // Auftrag (nur bei Aufgaben mit einem Profil)
        private readonly Settings job;
        private TextBox tbSrc, tbDst;
        private Segmented segMode;
        // Zeitplan
        private TextBox tbName, tbDate, tbEvery, tbMonthDays, tbTimes, tbDelay, tbRepeat, tbRepeatFor, tbFrom, tbUntil;
        private HpcCombo cbKind, cbWeek, cbRepeatUnit;
        private readonly ChipCheck[] days = new ChipCheck[7];
        private Label lEveryUnit, lDelay, lPreview;
        private ToggleSwitch tDelete;
        private Control rDate, rEvery, rDays, rMonthDays, rWeek, rTimes, rDelay, rRepeat, rValid, rDelete, rBootInfo, rDriveInfo;
        // Bedingungen
        private ToggleSwitch tCatch, tBattery, tWake, tNet;
        private TextBox tbWait, tbFree;
        // Ausführung
        private Segmented segAccount, segInstances;
        private TextBox tbPass, tbLimit, tbRetry, tbRetryMin;
        private ToggleSwitch tHighest, tMin;
        private Control rPass;
        // Vor und nach dem Lauf
        private TextBox tbPre, tbPost, tbKeep;
        private ToggleSwitch tPreMust, tAfterOk;
        private HpcCombo cbAfter;
        // Meldungen
        private Segmented segNotify;
        private Segmented segMail, segAttach;
        private TextBox tbMailTo;
        // Bericht
        private Segmented segReport;
        private TextBox tbReportDir;
        private ToggleSwitch tStay, tEvent, tWarn;

        public TaskEditDialog(string what, TaskOptions options, IList<string> hints, bool isNew, string user, bool isAdmin,
                              Settings job = null, DateTime? at = null)
            : base(isNew ? "Aufgabe planen" : "Aufgabe bearbeiten",
                   "Die Windows-Aufgabenplanung startet HPC Copy&Sync zur gewählten Zeit. Der Auftrag läuft ohne Rückfragen, danach schließt sich " +
                   "das Programm. Protokoll und Verlauf jedes Laufs stehen unter Ausführen › Geplante Aufgaben.", 760)
        {
            opts = options.Clone();
            this.user = user; this.isAdmin = isAdmin; now = at ?? DateTime.Now;
            var spec = opts.Spec;

            this.job = job;
            if (job != null)
            {
                // Ein Profil: Quelle, Ziel und Modus lassen sich hier direkt ändern
                tbSrc = PathRow("Quelle", job.Source, "Quellordner auswählen");
                tbDst = PathRow("Ziel", job.Destination, "Zielordner auswählen (z. B. auf dem Netzlaufwerk)");
                RowLabel("Modus", Y, Px(38));
                segMode = new Segmented(9.25f, "Kopieren", "Verschieben", "Synchronisieren", "Abgleichen") { Location = new Point(FieldX, Y + Px(1)) };
                segMode.Selected = Math.Max(0, Array.IndexOf(ModeKeys, job.Mode));
                Controls.Add(segMode);
                Y = segMode.Bottom + Px(12);
            }
            else
            {
                RowLabel("Auftrag", Y, Px(22));
                var wl = AddText(what, Theme.Heading, Theme.SemiBold(9.5f), FieldX);
                wl.Top += Px(2);
                Y += Px(6);
            }

            RowLabel("Name", Y, Px(34));
            tbName = new TextBox { Text = spec.Name };
            var fName = new FieldBox(tbName) { Anchor = AnchorStyles.Top | AnchorStyles.Left };
            fName.SetBounds(FieldX, Y, W - FieldX - Pad, Px(34));
            Controls.Add(fName);
            Y = fName.Bottom + Px(14);

            tabs = new Segmented(9.25f, "Zeitplan", "Bedingungen", "Ausführung", "Vor und nach dem Lauf", "Meldungen", "Bericht") { Location = new Point(Pad, Y) };
            Controls.Add(tabs);
            Y = tabs.Bottom + Px(10);

            var host = new Panel { BackColor = Theme.Card };
            host.SetBounds(Pad, Y, PageW, Px(400));
            Controls.Add(host);
            for (int i = 0; i < pages.Length; i++) { pages[i] = new Page { Dock = DockStyle.Fill, Visible = i == 0 }; host.Controls.Add(pages[i]); }
            Y = host.Bottom + Px(4);

            BuildSchedule(pages[0], spec);
            BuildConditions(pages[1], spec);
            BuildExecution(pages[2], spec);
            BuildBeforeAfter(pages[3]);
            BuildMessages(pages[4]);
            BuildReport(pages[5]);
            foreach (var p in pages) p.Relayout();

            if (hints != null && hints.Count > 0)
                foreach (var h in hints) AddText("⚠  " + h, Theme.Warning, Theme.Regular(9f));

            tabs.SelectedChanged += (s, e) => { for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == tabs.Selected; };

            var cancel = AddButton("Abbrechen", ButtonKind.Secondary, 100, DialogResult.Cancel);
            var ok = AddButton(isNew ? "Aufgabe anlegen" : "Speichern", ButtonKind.Primary, 150);
            Bar.Controls.SetChildIndex(ok, 0);
            ok.Click += (s, e) => Accept();
            AcceptButton = ok; CancelButton = cancel;
            Finish();
            SyncSchedule();
            Shown += (o, e) => { if (isNew) { tbName.Focus(); tbName.SelectAll(); } };
            if (!isNew) ActiveControl = tbName;
        }

        // -----------------------------------------------------------------
        //  Bausteine
        // -----------------------------------------------------------------
        private TextBox PathRow(string label, string path, string pickTitle)
        {
            RowLabel(label, Y, Px(34));
            var tb = new TextBox { Text = path ?? "" };
            var b = new FlatButton("Durchsuchen …", ButtonKind.Secondary, 120, 34);
            var fb = new FieldBox(tb) { Anchor = AnchorStyles.Top | AnchorStyles.Left };
            Controls.Add(fb); Controls.Add(b);
            // Die Schaltfläche richtet ihre Breite nach dem Text – rechtsbündig mit dem Namensfeld, das Feld füllt den Rest
            int Y0 = Y;
            void Place() { b.Location = new Point(W - Pad - b.Width, Y0); fb.SetBounds(FieldX, Y0, b.Left - Px(8) - FieldX, Px(34)); }
            b.SizeChanged += (s, e) => Place();
            Place();
            b.Click += (s, e) =>
            {
                string cur = tb.Text.Trim();
                string p = FolderPicker.Pick(this, pickTitle, cur.Length > 0 && Directory.Exists(cur) ? cur : "");
                if (!string.IsNullOrEmpty(p)) tb.Text = p;
            };
            Y = Y0 + Px(34) + Px(8);
            return tb;
        }

        private static Label T(string text, Color? color = null) => new Label
        {
            Text = text, AutoSize = true, UseMnemonic = false, ForeColor = color ?? Theme.Text, BackColor = Theme.Card,
            Margin = new Padding(Theme.Px(2), Theme.Px(11), Theme.Px(4), 0)
        };

        private static TextBox Box(string text, bool center = true) =>
            new TextBox { Text = text, TextAlign = center ? HorizontalAlignment.Center : HorizontalAlignment.Left };

        private static FieldBox F(TextBox tb, int width) => new FieldBox(tb, width);

        private static HpcCombo Combo(int width, params string[] items)
        {
            var c = new HpcCombo(34) { Width = Theme.Px(width), Margin = new Padding(Theme.Px(3), Theme.Px(4), Theme.Px(6), Theme.Px(4)) };
            c.Items.AddRange(items);
            c.SelectedIndex = 0;
            return c;
        }

        private Control Row(Page p, string label, params Control[] items)
        {
            var row = new Panel { BackColor = Theme.Card };
            var l = new Label { Text = label, ForeColor = Theme.Text, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card, TextAlign = ContentAlignment.MiddleLeft };
            l.SetBounds(0, Px(4), LabelW - Px(6), Px(34));
            row.Controls.Add(l);
            var flow = new FlowLayoutPanel { WrapContents = false, BackColor = Theme.Card, AutoSize = false };
            foreach (var c in items)
            {
                if (c is Segmented || c is ChipCheck) c.Margin = new Padding(c.Margin.Left, Px(c is ChipCheck ? 6 : 4), c.Margin.Right, 0);
                flow.Controls.Add(c);
            }
            flow.SetBounds(LabelW - Px(3), 0, PageW - LabelW + Px(3), Px(42));
            row.Controls.Add(flow);
            row.SetBounds(0, 0, PageW, Px(42));
            p.Controls.Add(row);
            p.Rows.Add(row);
            return row;
        }

        private ToggleSwitch Toggle(Page p, string title, string desc, bool on, out Control row)
        {
            var t = new ToggleSwitch(title, desc) { Checked = on, BackColor = Theme.Card };
            var r = new Panel { BackColor = Theme.Card };
            t.Location = new Point(LabelW - Px(2), Px(3));
            r.Controls.Add(t);
            r.SetBounds(0, 0, PageW, t.Height + Px(8));
            p.Controls.Add(r);
            p.Rows.Add(r);
            row = r;
            return t;
        }

        private ToggleSwitch Toggle(Page p, string title, string desc, bool on) => Toggle(p, title, desc, on, out _);

        private Label Info(Page p, string text, Color? color = null, int lines = 0)
        {
            var font = Theme.Regular(8.75f);
            int w = PageW - LabelW;
            var sz = TextRenderer.MeasureText(text, font, new Size(w, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int h = lines > 0 ? TextRenderer.MeasureText("Xg", font).Height * lines : sz.Height;
            var l = new Label { Text = text, Font = font, ForeColor = color ?? Theme.Muted, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card };
            var r = new Panel { BackColor = Theme.Card };
            l.SetBounds(LabelW, Px(2), w, h + Px(2));
            r.Controls.Add(l);
            r.SetBounds(0, 0, PageW, h + Px(10));
            p.Controls.Add(r);
            p.Rows.Add(r);
            return l;
        }

        private static int IndexOf((string Key, string Text)[] items, string key) => Math.Max(0, Array.FindIndex(items, i => i.Key == key));

        // -----------------------------------------------------------------
        //  Seite 1: Zeitplan
        // -----------------------------------------------------------------
        private void BuildSchedule(Page p, ScheduleSpec spec)
        {
            cbKind = Combo(330, Kinds.Select(k => k.Text).ToArray());
            cbKind.SelectedIndex = IndexOf(Kinds, spec.Kind);
            Row(p, "Wann", cbKind);

            tbDate = Box(spec.Date.Length > 0 ? ScheduleSpec.German(spec.Date) : now.AddDays(1).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
            rDate = Row(p, "Datum", F(tbDate, 120), T("z. B. 24.12.2026", Theme.Muted));

            tbEvery = Box(spec.Every.ToString());
            lEveryUnit = T("Tage");
            rEvery = Row(p, "Rhythmus", T("alle"), F(tbEvery, 56), lEveryUnit);

            cbWeek = Combo(130, ScheduleSpec.WeekNames);
            cbWeek.SelectedIndex = Math.Max(1, Math.Min(5, spec.MonthWeek)) - 1;
            rWeek = Row(p, "Im Monat", T("am"), cbWeek, T("der unten gewählten Wochentage", Theme.Muted));

            var chips = new List<Control>();
            for (int i = 0; i < 7; i++) { days[i] = new ChipCheck(ScheduleSpec.DayShort[i]) { Checked = spec.Days[i] }; chips.Add(days[i]); }
            rDays = Row(p, "Wochentage", chips.ToArray());

            tbMonthDays = Box(spec.MonthDays.Replace("L", "letzter").Replace(",", ", "), false);
            rMonthDays = Row(p, "Tage im Monat", F(tbMonthDays, 170), T("z. B. 1, 15 oder „letzter“", Theme.Muted));

            tbTimes = Box(string.Join(", ", spec.Times), false);
            rTimes = Row(p, "Uhrzeit", F(tbTimes, 170), T("hh:mm – mehrere mit Komma, z. B. 12:00, 22:00", Theme.Muted));

            tbDelay = Box(spec.DelayMinutes.ToString());
            lDelay = T("Minuten nach der Anmeldung");
            rDelay = Row(p, "Verzögerung", F(tbDelay, 56), lDelay);
            rBootInfo = Info(p, "„Beim Systemstart“ ist noch niemand angemeldet – dafür unter „Ausführung“ die Option „Auch ohne Anmeldung“ wählen.").Parent;
            rDriveInfo = Info(p, "Startet, sobald Windows ein NTFS-Laufwerk einhängt. Ist das Laufwerk aus Quelle oder Ziel nicht dabei, passiert nichts. Für exFAT/FAT-Laufwerke: Ausführen › Ordner überwachen.").Parent;

            bool hours = spec.RepeatMinutes > 0 && spec.RepeatMinutes % 60 == 0;
            tbRepeat = Box((hours ? spec.RepeatMinutes / 60 : spec.RepeatMinutes).ToString());
            cbRepeatUnit = Combo(100, "Minuten", "Stunden");
            cbRepeatUnit.SelectedIndex = hours ? 1 : 0;
            tbRepeatFor = Box(spec.RepeatForHours.ToString());
            rRepeat = Row(p, "Wiederholen", T("alle"), F(tbRepeat, 56), cbRepeatUnit, T("für"), F(tbRepeatFor, 56), T("Std.  (0 = aus bzw. ganzer Tag)", Theme.Muted));

            tbFrom = Box(ScheduleSpec.German(spec.ValidFrom));
            tbUntil = Box(ScheduleSpec.German(spec.ValidUntil));
            rValid = Row(p, "Gültig", T("ab"), F(tbFrom, 112), T("bis"), F(tbUntil, 112), T("leer = unbegrenzt", Theme.Muted));
            tDelete = Toggle(p, "Aufgabe nach dem Enddatum automatisch löschen", null, spec.DeleteWhenExpired, out rDelete);

            lPreview = Info(p, "", Theme.Heading, 2);
            lPreview.Font = Theme.Regular(9.25f);

            cbKind.SelectedIndexChanged += (s, e) => SyncSchedule();
            EventHandler changed = (s, e) => UpdatePreview();
            foreach (var tb in new[] { tbDate, tbEvery, tbMonthDays, tbTimes, tbDelay, tbRepeat, tbRepeatFor, tbFrom, tbUntil }) tb.TextChanged += changed;
            foreach (var d in days) d.CheckedChanged += changed;
            cbWeek.SelectedIndexChanged += changed;
            cbRepeatUnit.SelectedIndexChanged += changed;
            tbUntil.TextChanged += (s, e) => SyncSchedule();
        }

        private string Kind => Kinds[Math.Max(0, cbKind.SelectedIndex)].Key;

        private void SyncSchedule()
        {
            string k = Kind;
            bool time = k != "Logon" && k != "Boot" && k != "Drive";
            var p = pages[0];
            p.Show(rDate, k == "Once");
            p.Show(rEvery, k == "Daily" || k == "Weekly");
            lEveryUnit.Text = L.T(k == "Weekly" ? "Wochen" : "Tage");
            p.Show(rWeek, k == "MonthlyDow");
            p.Show(rDays, k == "Weekly" || k == "MonthlyDow");
            p.Show(rMonthDays, k == "Monthly");
            p.Show(rTimes, time);
            p.Show(rRepeat, time);
            p.Show(rDelay, !time);
            lDelay.Text = L.T(k == "Boot" ? "Minuten nach dem Systemstart" : k == "Drive" ? "Minuten nach dem Anstecken  (0 = nach 10 Sekunden)" : "Minuten nach der Anmeldung");
            p.Show(rBootInfo, k == "Boot");
            p.Show(rDriveInfo, k == "Drive");
            p.Show(rValid, k != "Once");
            p.Show(rDelete, k != "Once" && tbUntil.Text.Trim().Length > 0);
            pages[0].Relayout();
            UpdatePreview();
        }

        private static int Int(TextBox tb, int fallback = -1) => int.TryParse(tb.Text.Trim(), out int v) ? v : fallback;

        /// <summary>Zeitplan aus den Feldern lesen. Fehlertext, wenn eine Eingabe nicht zu deuten ist.</summary>
        private string ReadSchedule(ScheduleSpec s)
        {
            s.Name = tbName.Text.Trim();
            s.Kind = Kind;
            s.Days = days.Select(d => d.Checked).ToArray();
            s.MonthWeek = cbWeek.SelectedIndex + 1;
            if (s.UsesTime)
            {
                if (!ScheduleSpec.TryParseTimes(tbTimes.Text, out var times)) return "Bitte die Uhrzeit im Format hh:mm angeben, z. B. 22:00 – mehrere mit Komma.";
                s.Times = times;
                int rep = Int(tbRepeat), repFor = Int(tbRepeatFor);
                if (rep < 0 || repFor < 0) return "Wiederholen: bitte ganze Zahlen angeben (0 = aus).";
                s.RepeatMinutes = cbRepeatUnit.SelectedIndex == 1 ? rep * 60 : rep;
                s.RepeatForHours = repFor;
            }
            else
            {
                s.DelayMinutes = Int(tbDelay);
                if (s.DelayMinutes < 0) return "Verzögerung: bitte eine Zahl in Minuten angeben.";
                s.RepeatMinutes = 0;
            }
            if (s.Kind == "Daily" || s.Kind == "Weekly")
            {
                s.Every = Int(tbEvery);
                if (s.Every < 1) return "Rhythmus: bitte eine Zahl ab 1 angeben.";
            }
            else s.Every = 1;
            if (s.Kind == "Once")
            {
                if (!ScheduleSpec.TryParseDate(tbDate.Text, out var d)) return "Bitte ein Datum angeben, z. B. 24.12.2026.";
                s.Date = ScheduleSpec.Iso(d);
                s.ValidFrom = s.ValidUntil = ""; s.DeleteWhenExpired = false;
            }
            else
            {
                s.ValidFrom = s.ValidUntil = "";
                if (tbFrom.Text.Trim().Length > 0)
                {
                    if (!ScheduleSpec.TryParseDate(tbFrom.Text, out var f)) return "„Gültig ab“: bitte ein Datum angeben, z. B. 01.01.2027.";
                    s.ValidFrom = ScheduleSpec.Iso(f);
                }
                if (tbUntil.Text.Trim().Length > 0)
                {
                    if (!ScheduleSpec.TryParseDate(tbUntil.Text, out var u)) return "„Gültig bis“: bitte ein Datum angeben, z. B. 31.12.2027.";
                    s.ValidUntil = ScheduleSpec.Iso(u);
                }
                s.DeleteWhenExpired = tDelete.Checked && s.ValidUntil.Length > 0;
            }
            if (s.Kind == "Monthly")
            {
                if (!ScheduleSpec.TryParseMonthDays(tbMonthDays.Text, out var md)) return "Bitte die Tage im Monat angeben, z. B. „1, 15“ oder „letzter“.";
                s.MonthDays = string.Join(",", md.Select(x => x == ScheduleSpec.LastDay ? "L" : x.ToString()));
            }
            return null;
        }

        private void UpdatePreview()
        {
            if (lPreview == null) return;
            var s = new ScheduleSpec { Name = "x" };
            string err = ReadSchedule(s);
            s.Name = "x";
            s.WithoutLogon = true;                                      // die Konto-Prüfung gehört nicht in die Terminvorschau
            err ??= s.Validate(now);
            if (err != null) { lPreview.ForeColor = Theme.Warning; lPreview.Text = L.T(err); return; }
            lPreview.ForeColor = Theme.Heading;
            if (!s.UsesTime) { lPreview.Text = s.DescribeLocal() + "."; return; }
            var runs = s.NextRuns(now, 5);
            var de = L.Culture;
            lPreview.Text = runs.Count == 0
                ? L.T("Mit diesen Angaben gibt es keinen Termin mehr.")
                : L.T("Nächste Läufe:") + "  " + string.Join("  ·  ", runs.Select(r => r.ToString("ddd dd.MM. HH:mm", de)));
        }

        // -----------------------------------------------------------------
        //  Seite 2: Bedingungen
        // -----------------------------------------------------------------
        private void BuildConditions(Page p, ScheduleSpec spec)
        {
            tCatch = Toggle(p, "Verpasste Läufe nachholen", "War der PC zur geplanten Zeit aus, läuft der Auftrag nach dem nächsten Start.", spec.CatchUp);
            tBattery = Toggle(p, "Auch im Akkubetrieb starten", "Für Notebooks – sonst überspringt Windows den Lauf ohne Netzteil.", spec.OnBattery);
            tWake = Toggle(p, "Computer zum Ausführen aufwecken", "Weckt den PC aus dem Energiesparmodus – nicht, wenn er ausgeschaltet ist.", spec.Wake);
            tNet = Toggle(p, "Nur starten, wenn ein Netzwerk verbunden ist", "Windows wartet mit dem Start, bis eine Netzwerkverbindung besteht.", spec.NetworkOnly);
            tbWait = Box(opts.WaitMinutes.ToString());
            Row(p, "Warten", T("bis zu"), F(tbWait, 56), T("Minuten, bis Quelle und Ziel erreichbar sind  (0 = nicht warten)"));
            tbFree = Box(opts.MinFreeGB.ToString());
            Row(p, "Speicherplatz", T("mindestens"), F(tbFree, 64), T("GB frei im Ziel, sonst nicht starten  (0 = nicht prüfen)"));
            Info(p, "Warten hilft, wenn das NAS oder das WLAN nach dem Aufwachen einen Moment braucht. Ein Kopierfenster (nur nachts kopieren) " +
                    "gehört zum Profil: Optionen › Tempo.");
        }

        // -----------------------------------------------------------------
        //  Seite 3: Ausführung
        // -----------------------------------------------------------------
        private void BuildExecution(Page p, ScheduleSpec spec)
        {
            segAccount = new Segmented(9f, "Nur wenn ich angemeldet bin", "Auch ohne Anmeldung");
            segAccount.Selected = spec.WithoutLogon ? 1 : 0;
            Row(p, "Konto", segAccount);
            tbPass = new TextBox { UseSystemPasswordChar = true };
            rPass = Row(p, "Kennwort", F(tbPass, 210), T(L.T("für") + " " + user, Theme.Muted));
            var passInfo = Info(p, "Die Aufgabe läuft dann im Hintergrund ohne Fenster – auch wenn niemand angemeldet ist. Das Kennwort verwahrt Windows, " +
                                   "nicht HPC Copy&Sync. Ändert sich das Kennwort des Kontos, die Aufgabe bearbeiten und neu speichern.").Parent;
            tHighest = Toggle(p, "Mit höchsten Rechten ausführen", "Nötig für den Sicherungsmodus (/B). Zum Anlegen muss HPC Copy&Sync als Administrator laufen.", spec.Highest);
            tMin = Toggle(p, "Fenster minimiert starten", "Der Fortschritt bleibt über die Taskleiste sichtbar.", spec.Minimized);
            tbLimit = Box(spec.TimeLimitHours.ToString());
            Row(p, "Zeitlimit", T("nach"), F(tbLimit, 56), T("Stunden sauber anhalten  (0 = kein Limit) – der nächste Lauf setzt fort"));
            tbRetry = Box(opts.RetryCount.ToString());
            tbRetryMin = Box(opts.RetryMinutes.ToString());
            Row(p, "Bei Fehler", F(tbRetry, 56), T("mal wiederholen, alle"), F(tbRetryMin, 56), T("Minuten  (0 = nicht wiederholen)"));
            segInstances = new Segmented(9f, "Überspringen", "Anstellen", "Vorigen beenden");
            segInstances.Selected = Math.Max(0, Array.IndexOf(InstanceKeys, spec.Instances));
            Row(p, "Läuft noch", segInstances, T("wenn der vorige Lauf nicht fertig ist", Theme.Muted));

            void Sync() { p.Show(rPass, segAccount.Selected == 1); p.Show(passInfo, segAccount.Selected == 1); p.Relayout(); }
            segAccount.SelectedChanged += (s, e) => { Sync(); UpdatePreview(); };
            Sync();
        }

        // -----------------------------------------------------------------
        //  Seite 4: Vor und nach dem Lauf
        // -----------------------------------------------------------------
        private void BuildBeforeAfter(Page p)
        {
            tbPre = Box(opts.PreCommand, false);
            Row(p, "Vorher", F(tbPre, 0)).Controls.OfType<FlowLayoutPanel>().First().Controls[0].Width = PageW - LabelW - Px(8);
            tPreMust = Toggle(p, "Nicht kopieren, wenn dieser Befehl fehlschlägt", "Der Lauf endet dann mit „Nicht gestartet“ (Code 16).", opts.PreMustSucceed);
            tbPost = Box(opts.PostCommand, false);
            Row(p, "Danach", F(tbPost, 0)).Controls.OfType<FlowLayoutPanel>().First().Controls[0].Width = PageW - LabelW - Px(8);
            Info(p, "Programm, Skript oder Befehl, z. B.  net stop \"Mein Dienst\"  oder  C:\\Skripte\\vorher.cmd. Läuft unsichtbar (höchstens 60 Minuten), die Ausgabe steht im Protokoll. " +
                    "„Danach“ läuft immer und kennt das Ergebnis: %HPC_EXITCODE% (0–7 = erfolgreich) und %HPC_STATUS%.");
            cbAfter = Combo(230, TaskOptions.AfterItems.Select(a => a.Text).ToArray());
            cbAfter.SelectedIndex = IndexOf(TaskOptions.AfterItems, opts.AfterAction);
            Row(p, "Wenn fertig", cbAfter, T("mit 60 Sekunden Vorwarnung zum Abbrechen", Theme.Muted));
            tAfterOk = Toggle(p, "Nur nach einem erfolgreichen Lauf", "Bei Fehlern bleibt der Computer an, damit man nachsehen kann.", opts.AfterOnlyOk);
            tbKeep = Box(opts.KeepDays.ToString());
            Row(p, "Aufräumen", T("Protokolle und Berichte dieser Aufgabe nach"), F(tbKeep, 56), T("Tagen löschen  (0 = nie)"));
        }

        // -----------------------------------------------------------------
        //  Seite 5: Meldungen
        // -----------------------------------------------------------------
        private void BuildMessages(Page p)
        {
            segNotify = new Segmented(9f, "Aus", "Bei Fehler", "Immer");
            segNotify.Selected = Math.Max(0, Array.IndexOf(NotifyKeys, opts.Notify));
            Row(p, "Meldung", segNotify, T("Windows-Meldung nach dem Lauf", Theme.Muted));
            tStay = Toggle(p, "Bei Fehler geöffnet bleiben", "Das Fenster schließt sich dann nicht – Ergebnis und Fehlerliste bleiben sichtbar.", opts.StayOpenOnError);
            tWarn = Toggle(p, "Beim Programmstart warnen", "Hinweis beim Öffnen von HPC Copy&Sync, wenn diese Aufgabe fehlschlug oder länger nicht lief.", opts.WarnOnStart);
            tEvent = Toggle(p, "Ins Windows-Ereignisprotokoll schreiben", "Protokoll „Anwendung“, Quelle „HPC CopySync“ – auswertbar durch Überwachungssoftware (RMM).", opts.EventLog);
            Info(p, "Ereignis-IDs: 1000 = erfolgreich, 1001 = mit Warnungen, 1002 = Fehler oder nicht gestartet. Die Quelle „HPC CopySync“ trägt der Installer " +
                    "(für alle Benutzer) ein; ohne sie erscheint der Eintrag unter der Quelle „.NET Runtime“.");
            segMail = new Segmented(9f, "Aus", "Bei Fehler", "Immer");
            segMail.Selected = Math.Max(0, Array.IndexOf(NotifyKeys, opts.MailWhen));
            var lMailHint = T("Bericht per E-Mail nach dem Lauf", Theme.Muted);
            var lAttach = T("Anhang");
            lAttach.Margin = new Padding(Px(14), lAttach.Margin.Top, Px(2), 0);
            segAttach = new Segmented(9f, "HTML", "PDF", "HTML + PDF");
            segAttach.Selected = Math.Max(0, Array.IndexOf(AttachKeys, opts.MailAttach));
            Row(p, "E-Mail", segMail, lMailHint, lAttach, segAttach);
            tbMailTo = Box(opts.MailTo, false);
            var rMailTo = Row(p, "Empfänger", F(tbMailTo, 0));
            rMailTo.Controls.OfType<FlowLayoutPanel>().First().Controls[0].Width = PageW - LabelW - Px(8);
            var mailInfo = Info(p, "Mehrere Empfänger mit ; trennen. Mit Ergebnis je Auftrag und dem Bericht als Anhang. " +
                                   "Postausgang einrichten: Extras › Einstellungen › E-Mail-Versand.").Parent;
            void SyncMail()
            {
                bool on = segMail.Selected > 0;
                lMailHint.Visible = !on; lAttach.Visible = on; segAttach.Visible = on;
                p.Show(rMailTo, on); p.Show(mailInfo, on); p.Relayout();
            }
            segMail.SelectedChanged += (s, e) => SyncMail();
            SyncMail();
            Info(p, "Den Bericht zusätzlich als Datei ablegen: Reiter „Bericht“.");
        }

        // -----------------------------------------------------------------
        //  Seite 6: Bericht
        // -----------------------------------------------------------------
        private void BuildReport(Page p)
        {
            segReport = new Segmented(9f, "Aus", "HTML", "PDF", "HTML + PDF");
            segReport.Selected = Math.Max(0, Array.IndexOf(ReportKeys, opts.ReportWhat));
            Row(p, "Bericht", segReport, T("nach jedem Lauf speichern", Theme.Muted));
            tbReportDir = Box(opts.ReportDir, false);
            var bDir = new FlatButton("Durchsuchen …", ButtonKind.Secondary, 120, 34) { Margin = new Padding(Px(8), Px(4), 0, 0) };
            var rDir = Row(p, "Ordner", F(tbReportDir, 0), bDir);
            rDir.Controls.OfType<FlowLayoutPanel>().First().Controls[0].Width = PageW - LabelW - bDir.Width - Px(20);
            var dirInfo = Info(p, "Leer lassen = Ordner für Berichte aus dem Profil (Optionen › Protokoll › Bericht), sonst Dokumente › HPC CopySync Berichte.\n" +
                                  "Netzwerkordner als UNC-Pfad angeben:  \\\\Server\\Freigabe\\Ordner").Parent;
            var pdfWarn = Info(p, "Für PDF wird Microsoft Edge oder Google Chrome gebraucht – auf diesem Computer ist keins von beiden zu finden. " +
                                  "Der Bericht wird dann ersatzweise als HTML gespeichert.", Theme.Warning).Parent;
            Info(p, "Der Bericht ist der Sicherungsnachweis wie unter Datei › Bericht erstellen: Ergebnis, Dauer und Zahlen je Auftrag. Er steht danach " +
                    "im Verlauf der Aufgabe (Bericht öffnen) und wird mit „Aufräumen“ (Vor und nach dem Lauf) gelöscht. Speichert das Profil schon einen " +
                    "Bericht im selben Format, entsteht keiner doppelt. Ein Testlauf legt keinen Bericht ab.");
            bool hasBrowser = PdfPrinter.FindBrowser() != null;
            void Sync()
            {
                bool on = segReport.Selected > 0;
                p.Show(rDir, on); p.Show(dirInfo, on);
                p.Show(pdfWarn, !hasBrowser && (segReport.Selected >= 2 || (segMail.Selected > 0 && segAttach.Selected > 0)));
                p.Relayout();
            }
            segReport.SelectedChanged += (s, e) => Sync();
            segAttach.SelectedChanged += (s, e) => Sync();
            segMail.SelectedChanged += (s, e) => Sync();
            bDir.Click += (s, e) =>
            {
                string cur = Environment.ExpandEnvironmentVariables(tbReportDir.Text.Trim());
                string pick = FolderPicker.Pick(this, "Ordner für die Berichte dieser Aufgabe", cur.Length > 0 && Directory.Exists(cur) ? cur : "");
                if (!string.IsNullOrEmpty(pick)) tbReportDir.Text = pick;
            };
            Sync();
        }

        // -----------------------------------------------------------------
        //  Übernehmen
        // -----------------------------------------------------------------
        private void Fail(int page, string text, Control focus = null)
        {
            tabs.Selected = page;
            Warn(text);
            focus?.Focus();
        }

        /// <summary>Quelle, Ziel und Modus übernehmen. false = abgebrochen (Eingabe fehlt oder Rückfrage verneint).</summary>
        private bool AcceptJob()
        {
            ChangedJob = null;
            if (job == null) return true;
            string src = tbSrc.Text.Trim().Trim('"'), dst = tbDst.Text.Trim().Trim('"');
            string mode = ModeKeys[Math.Max(0, segMode.Selected)];
            if (src.Length == 0) { Warn("Bitte einen Quellordner angeben."); tbSrc.Focus(); return false; }
            if (dst.Length == 0) { Warn("Bitte einen Zielordner angeben."); tbDst.Focus(); return false; }
            if (string.Equals(Robo.NormalizePath(src), Robo.NormalizePath(dst), StringComparison.OrdinalIgnoreCase))
            { Warn("Quelle und Ziel sind derselbe Ordner."); tbDst.Focus(); return false; }
            bool srcChanged = !string.Equals(src, job.Source ?? "", StringComparison.OrdinalIgnoreCase);
            bool dstChanged = !string.Equals(dst, job.Destination ?? "", StringComparison.OrdinalIgnoreCase);
            bool modeChanged = mode != job.Mode;
            if (!srcChanged && !dstChanged && !modeChanged) return true;

            // Was sich durch die Änderung verschärft, einmal nachfragen – die Aufgabe läuft später ohne Rückfrage
            var notes = new List<string>();
            foreach (var (p, changed) in new[] { (src, srcChanged), (dst, dstChanged) })
            {
                string n = Robo.NormalizePath(p);
                if (changed && SchTasks.IsMappedNetworkDrive(n))
                    notes.Add($"{n.Substring(0, 2)} ist ein verbundenes Netzlaufwerk. In geplanten Aufgaben ist es oft nicht verbunden – besser den UNC-Pfad verwenden (\\\\Server\\Freigabe\\Ordner).");
            }
            if (modeChanged && mode == "Mirror") notes.Add("Synchronisieren löscht im Ziel, was in der Quelle fehlt.");
            if (modeChanged && mode == "Move") notes.Add("Verschieben löscht die Dateien in der Quelle.");
            if (modeChanged && mode == "TwoWay") notes.Add("Abgleichen ändert beide Ordner – die neuere Datei gewinnt.");
            if (notes.Count > 0 &&
                HpcDialog.Show(this, "Auftrag geändert", string.Join("\n\n", notes) + "\n\nDie Aufgabe läuft ohne Rückfrage. Trotzdem speichern?",
                               MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;

            var changedJob = job.Clone();
            changedJob.Source = src; changedJob.Destination = dst; changedJob.Mode = mode;
            ChangedJob = changedJob;
            return true;
        }

        private void Accept()
        {
            var s = opts.Spec;
            string err = ReadSchedule(s);
            if (err != null) { Fail(0, err); return; }

            s.CatchUp = tCatch.Checked; s.OnBattery = tBattery.Checked; s.Wake = tWake.Checked; s.NetworkOnly = tNet.Checked;
            opts.WaitMinutes = Int(tbWait); opts.MinFreeGB = Int(tbFree);
            if (opts.WaitMinutes < 0 || opts.WaitMinutes > 1440) { Fail(1, "Warten: bitte 0 bis 1440 Minuten angeben.", tbWait); return; }
            if (opts.MinFreeGB < 0) { Fail(1, "Speicherplatz: bitte eine Zahl in GB angeben (0 = nicht prüfen).", tbFree); return; }

            s.WithoutLogon = segAccount.Selected == 1;
            s.Highest = tHighest.Checked; s.Minimized = tMin.Checked;
            s.TimeLimitHours = Int(tbLimit);
            s.Instances = InstanceKeys[segInstances.Selected];
            opts.RetryCount = Int(tbRetry); opts.RetryMinutes = Int(tbRetryMin);
            if (s.TimeLimitHours < 0) { Fail(2, "Zeitlimit: bitte eine Zahl in Stunden angeben (0 = kein Limit).", tbLimit); return; }
            if (opts.RetryCount < 0 || opts.RetryCount > 20) { Fail(2, "Wiederholen: bitte 0 bis 20 Versuche angeben.", tbRetry); return; }
            if (opts.RetryCount > 0 && (opts.RetryMinutes < 1 || opts.RetryMinutes > 720)) { Fail(2, "Wiederholen: bitte einen Abstand von 1 bis 720 Minuten angeben.", tbRetryMin); return; }
            if (opts.RetryMinutes < 1) opts.RetryMinutes = 10;

            err = s.Validate(now);
            if (err != null) { Fail(err.Contains("Ausführung") ? 2 : err.StartsWith("Zeitlimit") ? 2 : 0, err); return; }
            if (s.WithoutLogon && tbPass.Text.Length == 0)
            { Fail(2, $"Bitte das Windows-Kennwort für {user} eingeben.\n\nOhne Kennwort kann Windows die Aufgabe nicht starten, wenn niemand angemeldet ist.", tbPass); return; }
            if (s.Highest && !isAdmin)
            { Fail(2, "Eine Aufgabe mit höchsten Rechten kann nur ein Administrator anlegen.\n\nBitte zuerst Datei › Als Administrator neu starten – oder die Option ausschalten."); return; }

            opts.PreCommand = tbPre.Text.Trim(); opts.PostCommand = tbPost.Text.Trim(); opts.PreMustSucceed = tPreMust.Checked;
            opts.AfterAction = TaskOptions.AfterItems[Math.Max(0, cbAfter.SelectedIndex)].Key; opts.AfterOnlyOk = tAfterOk.Checked;
            opts.KeepDays = Int(tbKeep);
            if (opts.KeepDays < 0) { Fail(3, "Aufräumen: bitte eine Zahl in Tagen angeben (0 = nie löschen).", tbKeep); return; }

            opts.Notify = NotifyKeys[segNotify.Selected];
            opts.StayOpenOnError = tStay.Checked; opts.EventLog = tEvent.Checked; opts.WarnOnStart = tWarn.Checked;
            opts.MailWhen = NotifyKeys[segMail.Selected];
            opts.MailTo = tbMailTo.Text.Trim();
            opts.MailAttach = AttachKeys[Math.Max(0, segAttach.Selected)];
            if (opts.MailWhen != "Off")
            {
                var to = Mailer.SplitRecipients(opts.MailTo, out var bad);
                if (to.Count == 0) { Fail(4, "E-Mail: Bitte mindestens einen Empfänger angeben.", tbMailTo); return; }
                if (bad.Count > 0) { Fail(4, "E-Mail: Keine gültige Adresse: " + string.Join(", ", bad), tbMailTo); return; }
                if (!MailSettings.Load().Configured)
                { Fail(4, "E-Mail: Der Postausgang ist noch nicht eingerichtet.\n\nBitte zuerst Extras › Einstellungen › E-Mail-Versand – dort lässt sich auch eine Testmail senden."); return; }
            }
            opts.ReportWhat = ReportKeys[Math.Max(0, segReport.Selected)];
            opts.ReportDir = tbReportDir.Text.Trim().Trim('"');
            if (opts.ReportWhat.Length > 0 && opts.ReportDir.Length > 0)
            {
                string d = Environment.ExpandEnvironmentVariables(opts.ReportDir);
                bool rooted = d.StartsWith("\\\\") || (d.Length > 2 && d[1] == ':' && (d[2] == '\\' || d[2] == '/'));
                if (!rooted || d.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                { Fail(5, "Bericht: Bitte den Ordner vollständig angeben, z. B.  D:\\Berichte  oder  \\\\Server\\Freigabe\\Berichte – oder leer lassen.", tbReportDir); return; }
            }
            if (s.WithoutLogon && opts.AfterAction == "Lock") { Fail(3, "„Computer sperren“ geht nur, wenn die Aufgabe in der eigenen Anmeldung läuft."); return; }

            if (!AcceptJob()) return;
            Options = opts;
            Password = s.WithoutLogon ? tbPass.Text : null;
            DialogResult = DialogResult.OK;
        }
    }

    // =========================================================================
    //  Übersicht der geplanten Aufgaben
    // =========================================================================
    internal sealed class TasksDialog : HpcForm
    {
        public enum Choice { None, New, Edit, Duplicate, OpenProfile }
        public Choice Action { get; private set; }
        public PlannedTask Selected { get; private set; }

        private readonly string dir;
        private readonly ListView list;
        private readonly Label empty;
        private readonly FlatButton bEdit, bRun, bPause, bCopy, bHistory, bDelete, bProfile;
        private List<PlannedTask> tasks = new List<PlannedTask>();
        private string keepSelected;

        public TasksDialog(string taskDir, string select = null)
            : base("Geplante Aufgaben",
                   "Aufgaben, die HPC Copy&Sync in der Windows-Aufgabenplanung angelegt hat (Ordner „HPC CopySync“). " +
                   "Jede Aufgabe startet das Programm mit ihrem Profil und schließt es nach dem Lauf.", 1010)
        {
            dir = taskDir; keepSelected = select;
            var bNew = new FlatButton("+  Neu …", ButtonKind.Primary, 92, 34);
            bEdit = new FlatButton("Bearbeiten …", ButtonKind.Secondary, 110, 34);
            bRun = new FlatButton("▶  Jetzt starten", ButtonKind.Secondary, 132, 34);
            bPause = new FlatButton("Pausieren", ButtonKind.Secondary, 104, 34);
            bCopy = new FlatButton("Duplizieren …", ButtonKind.Secondary, 112, 34);
            bHistory = new FlatButton("Verlauf …", ButtonKind.Secondary, 92, 34);
            bDelete = new FlatButton("Löschen", ButtonKind.Secondary, 84, 34);
            var bRefresh = new FlatButton("Aktualisieren", ButtonKind.Ghost, 100, 34);
            Toolbar(bNew, bEdit, bRun, bPause, bCopy, bHistory, bDelete, bRefresh);

            list = NewList(("Name", 176), ("Zeitplan", 296), ("Nächster Lauf", 126), ("Letzter Lauf", 126), ("Ergebnis", 150), ("Dauer", 80));
            var frame = Framed(list, Px(300));
            empty = new Label { Text = "Wird geladen …", ForeColor = Theme.Muted, BackColor = Theme.Card, AutoSize = false, TextAlign = ContentAlignment.MiddleCenter };
            empty.SetBounds(Px(1), Px(40), frame.Width - Px(2), Px(60));
            list.Controls.Add(empty);

            AddText("Tipp: Läuft eine Aufgabe nicht, hilft „Jetzt starten“ – Protokoll und Ergebnis stehen danach im Verlauf. " +
                    "Netzlaufwerke (Z:) sind in Aufgaben oft nicht verbunden – im Profil besser den UNC-Pfad (\\\\Server\\Freigabe) verwenden.",
                    Theme.Muted, Theme.Regular(8.75f));

            var close = AddButton("Schließen", ButtonKind.Secondary, 110, DialogResult.Cancel);
            var open = AddButton("Windows-Aufgabenplanung öffnen", ButtonKind.Ghost, 220);
            bProfile = AddButton("Profil im Hauptfenster öffnen", ButtonKind.Ghost, 210);
            open.Click += (s, e) => { try { Process.Start(Robo.SysExe("taskschd.msc")); } catch (Exception ex) { Warn(ex.Message); } };
            CancelButton = close;
            Finish();

            void Leave(Choice c) { if (c == Choice.New || Current() != null) { Selected = Current(); Action = c; DialogResult = DialogResult.OK; } }
            bNew.Click += (s, e) => Leave(Choice.New);
            bEdit.Click += (s, e) => Leave(Choice.Edit);
            bCopy.Click += (s, e) => Leave(Choice.Duplicate);
            bProfile.Click += (s, e) => Leave(Choice.OpenProfile);
            list.DoubleClick += (s, e) => Leave(Choice.Edit);
            bRun.Click += async (s, e) =>
            {
                if (!(Current() is PlannedTask t)) return;
                if (t.Running)
                {
                    if (HpcDialog.Show(this, null, $"Die laufende Aufgabe „{t.Name}“ beenden?\n\nDer Kopiervorgang wird abgebrochen. Bereits kopierte Dateien bleiben, der nächste Lauf setzt fort.",
                                       MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                    string er = await Task.Run(() => SchTasks.End(t.FullName));
                    if (er != null) Warn("Die Aufgabe konnte nicht beendet werden:\n\n" + er);
                }
                else
                {
                    string er = await Task.Run(() => SchTasks.RunNow(t.FullName));
                    if (er != null) Warn("Die Aufgabe konnte nicht gestartet werden:\n\n" + er);
                    else HpcDialog.Show(this, "Gestartet", $"Die Aufgabe „{t.Name}“ wurde gestartet." +
                                        (Options(t)?.Spec.WithoutLogon == true ? " Sie läuft im Hintergrund ohne Fenster – das Ergebnis steht danach im Verlauf."
                                                                               : " Das Programm öffnet sich in einem eigenen Fenster."),
                                        MessageBoxIcon.Information, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1);
                }
                await Reload(t.Name);
            };
            bPause.Click += async (s, e) =>
            {
                if (!(Current() is PlannedTask t)) return;
                string er = await Task.Run(() => SchTasks.SetEnabled(t.FullName, t.Disabled));
                if (er != null) Warn("Die Aufgabe konnte nicht geändert werden:\n\n" + er);
                await Reload(t.Name);
            };
            bHistory.Click += (s, e) =>
            {
                if (!(Current() is PlannedTask t)) return;
                using var dlg = new TaskHistoryDialog(t.Name, TaskHistory.Load(TaskOptions.HistoryFor(dir, t.Name)));
                dlg.ShowDialog(this);
            };
            bDelete.Click += async (s, e) =>
            {
                if (!(Current() is PlannedTask t)) return;
                if (HpcDialog.Show(this, null, $"Die geplante Aufgabe „{t.Name}“ löschen?\n\nZeitplan und Verlauf werden entfernt. Das Profil und die Protokolle bleiben erhalten.",
                                   MessageBoxIcon.Warning, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                string er = await Task.Run(() => SchTasks.Delete(t.FullName));
                if (er != null) Warn("Die Aufgabe konnte nicht gelöscht werden:\n\n" + er);
                else
                {
                    try { File.Delete(TaskOptions.FileFor(dir, t.Name)); } catch (Exception dx) { Diag.Ignored(dx); }
                    try { File.Delete(TaskOptions.HistoryFor(dir, t.Name)); } catch (Exception dx) { Diag.Ignored(dx); }
                }
                await Reload(null);
            };
            bRefresh.Click += async (s, e) => await Reload(Current()?.Name);
            list.SelectedIndexChanged += (s, e) => SyncButtons();
            Shown += async (s, e) => await Reload(keepSelected);
            SyncButtons();
        }

        private PlannedTask Current() => list.SelectedIndices.Count > 0 && list.SelectedIndices[0] < tasks.Count ? tasks[list.SelectedIndices[0]] : null;
        private TaskOptions Options(PlannedTask t) => TaskOptions.Load(dir, t.Name);

        private void SyncButtons()
        {
            var t = Current();
            bEdit.Enabled = bRun.Enabled = bPause.Enabled = bCopy.Enabled = bHistory.Enabled = bDelete.Enabled = bProfile.Enabled = t != null;
            bRun.Text = L.T(t != null && t.Running ? "■  Beenden" : "▶  Jetzt starten");
            bPause.Text = L.T(t != null && t.Disabled ? "Fortsetzen" : "Pausieren");
        }

        private async Task Reload(string select)
        {
            empty.Text = L.T("Wird geladen …"); empty.Visible = true;
            list.Items.Clear();
            try { tasks = await Task.Run(SchTasks.Query); }
            catch (Exception ex) { tasks = new List<PlannedTask>(); empty.Text = L.T("Die Aufgabenplanung konnte nicht gelesen werden:\n" + ex.Message); SyncButtons(); return; }
            int sel = 0;
            foreach (var t in tasks)
            {
                var o = Options(t);
                var last = TaskHistory.Load(TaskOptions.HistoryFor(dir, t.Name)).Last;
                var it = new ListViewItem(t.Name) { UseItemStyleForSubItems = false };
                if (t.Disabled) it.ForeColor = Theme.Muted;
                it.SubItems.Add(o != null ? o.Spec.DescribeLocal() : L.T(string.IsNullOrWhiteSpace(t.Schedule) ? "–" : t.Schedule));
                var next = it.SubItems.Add(L.T(t.Disabled ? "pausiert" : PlannedTask.ShortTime(t.NextRun)));
                if (t.Disabled) next.ForeColor = Theme.Warning;
                it.SubItems.Add(last != null && !t.Running ? last.StartTime.ToString("dd.MM.yyyy  HH:mm", CultureInfo.InvariantCulture) : PlannedTask.ShortTime(t.LastRun));
                string text; Color color;
                if (t.Running) { text = "läuft gerade"; color = Theme.Primary; }
                else if (last != null)
                {
                    bool limit = (last.Status ?? "").StartsWith("Zeitlimit");
                    text = last.Ok ? (last.ExitCode == 0 ? "OK – nichts zu tun" : "OK") : limit ? "Zeitlimit erreicht" : last.ExitCode == 16 ? "Nicht gestartet" : $"Fehler (Code {last.ExitCode})";
                    color = last.Ok ? Theme.Success : limit ? Theme.Warning : Theme.Error;
                }
                else { text = t.ResultText(); color = t.ResultOk ? Theme.Success : text.StartsWith("Fehler") ? Theme.Error : Theme.Muted; }
                it.SubItems.Add(L.T(text)).ForeColor = color;
                it.SubItems.Add(last != null && !t.Running ? Fmt.Duration(TimeSpan.FromSeconds(last.Seconds)) : "–");
                foreach (ListViewItem.ListViewSubItem si in it.SubItems) si.Font = list.Font;
                if (select != null && string.Equals(t.Name, select, StringComparison.OrdinalIgnoreCase)) sel = list.Items.Count;
                list.Items.Add(it);
            }
            empty.Text = L.T("Noch keine Aufgabe geplant.\nMit „Neu …“ wird der Auftrag aus dem Hauptfenster geplant.");
            empty.Visible = tasks.Count == 0;
            if (tasks.Count > 0) list.Items[sel].Selected = true;
            SyncButtons();
        }
    }

    // =========================================================================
    //  Verlauf einer Aufgabe
    // =========================================================================
    internal sealed class TaskHistoryDialog : HpcForm
    {
        public TaskHistoryDialog(string name, TaskHistory history)
            : base("Verlauf – " + name, Summary(history), 940)
        {
            var runs = history.Runs.AsEnumerable().Reverse().ToList();
            var bLog = new FlatButton("Protokoll öffnen", ButtonKind.Secondary, 140, 34);
            var bReport = new FlatButton("Bericht öffnen", ButtonKind.Secondary, 130, 34);
            Toolbar(bLog, bReport);
            var list = NewList(("Start", 140), ("Ergebnis", 366), ("Dauer", 88), ("Kopiert", 76), ("Menge", 86), ("Fehler", 60), ("Versuche", 70));
            var frame = Framed(list, Px(320));
            foreach (var r in runs)
            {
                var it = new ListViewItem(r.StartTime.ToString("dd.MM.yyyy  HH:mm", CultureInfo.InvariantCulture)) { UseItemStyleForSubItems = false };
                string status = (r.DryRun ? "Testlauf – " : "") + (r.Status ?? "");
                it.SubItems.Add(L.T(status)).ForeColor = r.Ok ? Theme.Success : Theme.Error;
                it.SubItems.Add(Fmt.Duration(TimeSpan.FromSeconds(r.Seconds)));
                it.SubItems.Add(r.Copied.ToString("N0", CultureInfo.GetCultureInfo("de-DE")));
                it.SubItems.Add(r.Bytes > 0 ? Fmt.Bytes(r.Bytes) : "–");
                it.SubItems.Add(r.Failed.ToString("N0", CultureInfo.GetCultureInfo("de-DE"))).ForeColor = r.Failed > 0 ? Theme.Error : Theme.Text;
                it.SubItems.Add(Math.Max(1, r.Attempt).ToString());
                foreach (ListViewItem.ListViewSubItem si in it.SubItems) si.Font = list.Font;
                list.Items.Add(it);
            }
            if (runs.Count == 0)
            {
                var empty = new Label
                {
                    Text = "Noch kein Lauf aufgezeichnet.\nDer Verlauf beginnt mit dem ersten Lauf nach dem Speichern der Aufgabe in Version 1.6.",
                    ForeColor = Theme.Muted, BackColor = Theme.Card, AutoSize = false, TextAlign = ContentAlignment.MiddleCenter
                };
                empty.SetBounds(Px(1), Px(40), frame.Width - Px(2), Px(60));
                list.Controls.Add(empty);
            }
            var close = AddButton("Schließen", ButtonKind.Secondary, 110, DialogResult.Cancel);
            CancelButton = close;
            Finish();

            TaskRun Cur() => list.SelectedIndices.Count > 0 ? runs[list.SelectedIndices[0]] : null;
            void Sync()
            {
                var r = Cur();
                bLog.Enabled = r != null && TaskHistory.IsOutputFile(r.Log) && File.Exists(r.Log);
                bReport.Enabled = r != null && TaskHistory.IsOutputFile(r.Report) && File.Exists(r.Report);
            }
            void Open(string f) { try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); } catch (Exception ex) { Warn("Die Datei konnte nicht geöffnet werden:\n" + ex.Message); } }
            bLog.Click += (s, e) => { if (Cur() is TaskRun r) Open(r.Log); };
            bReport.Click += (s, e) => { if (Cur() is TaskRun r) Open(r.Report); };
            list.DoubleClick += (s, e) => { if (bLog.Enabled) bLog.PerformClick(); };
            list.SelectedIndexChanged += (s, e) => Sync();
            if (runs.Count > 0) list.Items[0].Selected = true;
            Sync();
        }

        private static string Summary(TaskHistory h)
        {
            if (h.Runs.Count == 0) return "Für diese Aufgabe ist noch kein Lauf aufgezeichnet.";
            int ok = h.Runs.Count(r => r.Ok);
            var lastOk = h.LastOk;
            return $"{h.Runs.Count} Läufe aufgezeichnet, davon {ok} erfolgreich." +
                   (lastOk != null ? $" Letzter erfolgreicher Lauf: {lastOk.StartTime:dd.MM.yyyy HH:mm}." : " Noch kein erfolgreicher Lauf.") +
                   $" Aufgehoben werden die letzten {TaskHistory.Max} Läufe.";
        }
    }

    // =========================================================================
    //  Vorwarnung mit Countdown (Herunterfahren, Energie sparen …)
    // =========================================================================
    internal sealed class CountdownDialog : HpcForm
    {
        private int left;
        private readonly Label text;
        private readonly string template;
        private readonly Timer timer = new Timer { Interval = 1000 };

        /// <param name="template">Text mit {0} für die Sekunden.</param>
        public CountdownDialog(string heading, string template, int seconds) : base(heading, null, 520)
        {
            this.template = template; left = seconds;
            ShowInTaskbar = true; TopMost = true; StartPosition = FormStartPosition.CenterScreen;
            text = AddText(template.Replace("{0}", left.ToString()) + "\n ", Theme.Text, Theme.Regular(10f));
            text.Text = L.T(template.Replace("{0}", left.ToString()));
            var cancel = AddButton("Abbrechen", ButtonKind.Primary, 130, DialogResult.Cancel);
            var nowBtn = AddButton("Jetzt ausführen", ButtonKind.Secondary, 140, DialogResult.OK);
            AcceptButton = cancel; CancelButton = cancel;
            Finish();
            timer.Tick += (s, e) =>
            {
                left--;
                if (left <= 0) { timer.Stop(); DialogResult = DialogResult.OK; return; }
                text.Text = L.T(this.template.Replace("{0}", left.ToString()));
            };
            Shown += (s, e) => timer.Start();
            FormClosed += (s, e) => timer.Dispose();
        }
    }
}
