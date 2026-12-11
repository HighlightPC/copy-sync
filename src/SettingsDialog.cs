using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Einstellungen (neu gegliedert in 2.1): links die Bereiche, rechts die Seite.
    //  Jede Seite hat eine Spalte, sodass lange Beschreibungen nicht überlaufen.
    // =========================================================================
    internal sealed class SettingsDialog : HpcForm
    {
        public enum Page { General, Look, Dashboard, Window, Network, Mail }

        private static readonly int[] WatchMinutes = { 0, 5, 15, 30, 60 };
        private static readonly int[] ReportLimits = { 100, 500, 1000, 5000 };
        private static readonly string[] MinimizeKeys = { "Taskbar", "Tray" }, CloseKeys = { "Exit", "Tray", "Ask" };
        private static readonly int[] PlotSizes = { RunPanel.PlotSmall, RunPanel.PlotNormal, RunPanel.PlotLarge };

        private readonly AppPrefs prefs;
        private readonly List<L.Pack> packs = L.Packs();
        private readonly ToggleSwitch tConfirm, tWrap, tNet, tAdmin, tUpdate, tDark, tLock, tSlim, tDots, tSymbol, tSymColor, tSymMotion, tHeader;
        private readonly HpcCombo cbView, cbWatch, cbLang, cbDesign, cbReportMax, cbMinimize, cbClose, cbPlot;
        private readonly Dictionary<string, ToggleSwitch> tTiles = new Dictionary<string, ToggleSwitch>();
        private readonly List<Panel> pages = new List<Panel>();
        private readonly List<NavItem> nav = new List<NavItem>();
        private Panel cur;                               // Seite, die gerade aufgebaut wird
        private int y, cw;                               // nächste Zeile und Breite in der Seite
        private Label mailState;

        /// <summary>„Anordnung zurücksetzen“ wurde gewählt.</summary>
        public bool ResetLayout { get; private set; }
        /// <summary>Scrollbalken oder Hilfe-Punkte geändert – das Fenster muss neu aufgebaut werden.</summary>
        public bool NeedsRebuild { get; private set; }

        public SettingsDialog(AppPrefs p, Page start = Page.General)
            : base("Einstellungen", "Gelten für das ganze Programm – unabhängig von Quelle, Ziel und Profil.", 860)
        {
            prefs = p;
            int top = Y, navW = Px(214), gap = Px(24), px = Pad + navW + gap;
            cw = W - px - Pad;

            var navPanel = new Panel { BackColor = Theme.Surface, Location = new Point(Pad, top) };
            Controls.Add(navPanel);

            // ---- Allgemein ----
            Begin("Allgemein", "Sprache, Start und Updates");
            cbLang = Combo("Sprache", Math.Max(0, packs.FindIndex(x => string.Equals(x.Code, p.Language, StringComparison.OrdinalIgnoreCase))),
                           packs.Select(x => x.Name).ToArray());
            Section("Start");
            tConfirm = Toggle("Vor Verschieben und Synchronisieren nachfragen", "Aus: „Starten“ beginnt sofort (außer bei ganzen Laufwerken).", p.ConfirmStart);
            tAdmin = Toggle("Immer als Administrator starten", "Ab dem nächsten Start; Windows fragt jedes Mal nach.", p.AlwaysAdmin);
            Section("Updates");
            tUpdate = Toggle("Nach neuen Versionen suchen", "Einmal pro Woche bei GitHub nachsehen. Es wird nichts installiert.", p.UpdateCheck);

            // ---- Darstellung ----
            Begin("Darstellung", "Design, Dunkelmodus, Sprachen");
            cbDesign = Combo("Design", Math.Max(0, Array.IndexOf(Theme.Designs, p.Design)), Theme.DesignNames);
            tDark = Toggle("Dunkelmodus", "Auch über das Symbol rechts oben oder Strg+D.", p.Dark);
            tSlim = Toggle("Schlanke Scrollbalken", "Aus: die Rollbalken von Windows verwenden.", p.SlimScroll);
            tDots = Toggle("Hilfe-Punkte anzeigen", "Kleine „?“ an den Kacheln mit kurzen Erklärungen.", p.HelpDots);
            Section("Sprachpakete");
            Text("Eigene Sprachpakete (xx.lang.json) in den Ordner „Sprachen“ legen – beim nächsten Öffnen erscheinen sie in der Liste.");
            y += Px(4);
            var bDir = Link("Ordner öffnen");
            y -= bDir.Height + Px(8);
            var bTpl = Link("Vorlage exportieren", bDir.Right + Px(8));
            bDir.Click += (s, e) => { try { Directory.CreateDirectory(L.UserDir); System.Diagnostics.Process.Start(L.UserDir); } catch (Exception ex) { Warn(ex.Message); } };
            bTpl.Click += (s, e) =>
            {
                try
                {
                    string file = Path.Combine(L.UserDir, "Vorlage.lang.json");
                    int n = L.ExportTemplate(file);
                    HpcDialog.Show(this, "Vorlage exportiert", $"{n:N0} Texte stehen in\n{file}\n\nDatei kopieren, in xx.lang.json umbenennen (xx = Sprachkürzel) und die Übersetzungen eintragen.",
                                   MessageBoxIcon.Information, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1);
                }
                catch (Exception ex) { Warn(ex.Message); }
            };

            // ---- Dashboard ----
            Begin("Dashboard", "Bausteine, Fortschritt, Ausgabe");
            Text("Kacheln an der Titelzeile verschieben, mit ✕ ausblenden, die Spalten am Rand dazwischen breiter oder schmaler ziehen. Die Fortschrittskachel wird an der Unterkante höher oder flacher gezogen.");
            Section("Bausteine");
            var hidden = new HashSet<string>((p.HiddenTiles ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            foreach (var t in TileLayout.Hideable)
                tTiles[t.id] = Toggle(t.name, t.desc, !hidden.Contains(t.id));
            tHeader = Toggle("Fortschritt in der Kopfleiste", "Prozent, Tempokurve, Restzeit, Pause und Stopp im dunklen Kopf des Fensters.", p.HeaderProgress);
            cbPlot = Combo("Höhe der Fortschrittskachel", Math.Max(0, Array.IndexOf(PlotSizes, ClosestPlot(p.ProgressPlot))), "Kompakt", "Normal", "Groß");
            Section("Anordnung");
            tLock = Toggle("Kacheln fixieren", "Nichts lässt sich versehentlich verschieben oder ausblenden.", p.LockLayout);
            var bReset = Link("Anordnung zurücksetzen");
            bReset.Click += (s, e) => { ResetLayout = true; bReset.Enabled = false; };
            Section("Ausgabe");
            cbView = Combo("Ansicht beim Programmstart", p.OutputView == "Alle" ? 1 : 0, "Übersicht", "Alle Zeilen");
            tWrap = Toggle("Lange Zeilen umbrechen", "Aus: eine Zeile je Meldung, mit Rollbalken.", p.WrapOutput);

            // ---- Fenster ----
            Begin("Fenster und Symbol", "Minimieren, Schließen, Symbol");
            Section("Fensterverhalten");
            cbMinimize = Combo("Beim Minimieren", Math.Max(0, Array.IndexOf(MinimizeKeys, p.MinimizeTo)), "In die Taskleiste", "In den Infobereich");
            cbClose = Combo("Beim Schließen (X)", Math.Max(0, Array.IndexOf(CloseKeys, p.CloseAction)), "Programm beenden", "In den Infobereich", "Jedes Mal fragen");
            Section("Fortschritt im minimierten Fenster");
            tSymbol = Toggle("Fortschritt als Symbol anzeigen", "Das Programmsymbol zeigt den Fortschritt als Prozent-Kachel.", p.ProgressSymbol);
            tSymColor = Toggle("Farbe nach Aufgabenart", "Jede Aufgabenart in ihrer eigenen Farbe.", p.SymbolModeColors);
            tSymMotion = Toggle("Bewegung zeigt das Tempo", "Aus: ruhige Kachel nur mit Zahl und Linie.", p.SymbolMotion);
            Text("Der grüne Fortschrittsbalken auf dem Taskleisten-Symbol ist während eines Laufs immer zu sehen.");

            // ---- Netzwerk ----
            Begin("Netzwerk und Cloud", "Netzlaufwerke, OneDrive");
            tNet = Toggle("Netzlaufwerke als Administrator einbinden", "Beim Start; sonst über Extras › Netzlaufwerke einbinden.", p.AutoNetDrives);
            cbWatch = Combo("Ordnerdatum in OneDrive nachkontrollieren", Math.Max(0, Array.IndexOf(WatchMinutes, p.CloudWatchMinutes)),
                            "Aus", "5 Minuten", "15 Minuten", "30 Minuten (Standard)", "60 Minuten");

            // ---- Bericht und E-Mail ----
            Begin("Bericht und E-Mail", "Bericht, E-Mail-Versand");
            Section("Bericht");
            cbReportMax = Combo("Dateiliste im Bericht höchstens", Math.Max(0, Array.FindLastIndex(ReportLimits, v => v <= p.ReportMaxFiles)),
                                "100 Dateien", "500 Dateien", "1.000 Dateien", "5.000 Dateien");
            Section("E-Mail-Versand");
            Text("Für den Bericht nach geplanten Aufgaben: über Microsoft 365, Gmail oder einen eigenen SMTP-Server. Ob und wann gesendet wird, legen Sie in der Aufgabe unter „Benachrichtigungen“ fest.");
            mailState = Text("");
            UpdateMailState();
            y += Px(4);
            var bMail = Link("E-Mail einrichten …");
            bMail.Click += (s, e) => { using (var d = new MailSettingsDialog()) d.ShowDialog(this); UpdateMailState(); };

            // ---- Navigation und Größe ----
            int pageH = pages.Max(pg => pg.Tag is int h ? h : 0);
            foreach (var pg in pages) { pg.SetBounds(px, top, cw, pageH); Controls.Add(pg); }
            navPanel.Size = new Size(navW, pageH);
            int ny = Px(8);
            foreach (var n in nav) { n.SetBounds(Px(6), ny, navW - Px(12), Px(50)); navPanel.Controls.Add(n); ny += Px(54); }
            navPanel.Paint += (s, e) =>
            {
                Theme.Smooth(e.Graphics);
                Theme.FillRound(e.Graphics, Theme.Surface, Theme.Border, new RectangleF(0.5f, 0.5f, navPanel.Width - 1.5f, navPanel.Height - 1.5f), Px(10));
            };
            Y = top + pageH;
            Show((int)start);

            var ok = AddButton("Speichern", ButtonKind.Primary, 120, DialogResult.OK);
            var cancel = AddButton("Abbrechen", ButtonKind.Secondary, 110, DialogResult.Cancel);
            AcceptButton = ok; CancelButton = cancel;
            Finish();
        }

        private static int ClosestPlot(int v) => PlotSizes.OrderBy(x => Math.Abs(x - v)).First();

        private void UpdateMailState()
        {
            var m = MailSettings.Load();
            string state = !m.Configured ? L.T("Noch nicht eingerichtet.")
                : string.Format(L.T("Eingerichtet: {0} · Absender {1}"),
                    m.Provider == OAuthProvider.Microsoft ? "Microsoft 365" : m.Provider == OAuthProvider.Google ? "Gmail" : "SMTP " + m.Server, m.SenderAddress);
            mailState.Text = state;
            mailState.ForeColor = m.Configured ? Theme.Success : Theme.Muted;
            mailState.Font = Theme.SemiBold(9f);
        }

        private void Show(int index)
        {
            for (int i = 0; i < pages.Count; i++) { pages[i].Visible = i == index; nav[i].Selected = i == index; }
        }

        // ---------------------------------------------------------------------
        //  Bausteine einer Seite
        // ---------------------------------------------------------------------
        private void Begin(string title, string sub)
        {
            cur = new Panel { BackColor = Theme.Card, Visible = false, AutoScroll = false };
            pages.Add(cur);
            int index = nav.Count;
            var n = new NavItem(L.T(title), L.T(sub));
            n.Click += (s, e) => Show(index);
            nav.Add(n);
            y = 0;
            var h = new Label { Text = L.T(title), Font = Theme.SemiBold(12f), ForeColor = Theme.Heading, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card };
            h.SetBounds(0, y, cw, Px(28));
            cur.Controls.Add(h);
            y = h.Bottom + Px(6);
            // letzte Seite: Höhe merken, sobald der Konstruktor fertig ist
            cur.Tag = y;
            cur.ControlAdded += (s, e) => { var pg = (Panel)s; pg.Tag = Math.Max(pg.Tag is int t ? t : 0, e.Control.Bottom + Px(8)); };
        }

        private void Section(string title)
        {
            y += Px(10);
            var l = new Label { Text = L.T(title), Font = Theme.SemiBold(10f), ForeColor = Theme.Primary, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card };
            l.SetBounds(0, y, cw, Px(22));
            cur.Controls.Add(l);
            y = l.Bottom + Px(4);
        }

        private Label Text(string text)
        {
            text = L.T(text);
            var font = Theme.Regular(8.75f);
            var sz = TextRenderer.MeasureText(text, font, new Size(cw, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            var l = new Label { Text = text, ForeColor = Theme.Muted, Font = font, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card };
            l.SetBounds(0, y, cw, Math.Max(sz.Height, Px(16)) + Px(2));
            cur.Controls.Add(l);
            y = l.Bottom + Px(6);
            return l;
        }

        private ToggleSwitch Toggle(string title, string desc, bool on)
        {
            var t = new ToggleSwitch(title, desc) { Checked = on, BackColor = Theme.Card, Location = new Point(0, y) };
            cur.Controls.Add(t);
            y = t.Bottom + Px(10);
            return t;
        }

        private FlatButton Link(string text, int x = 0)
        {
            var b = new FlatButton(text, ButtonKind.Secondary, 110, 30) { Location = new Point(x, y) };
            cur.Controls.Add(b);
            y = b.Bottom + Px(8);
            return b;
        }

        private HpcCombo Combo(string label, int index, params string[] items)
        {
            int w = Px(220);
            var l = new Label { Text = L.T(label), ForeColor = Theme.Text, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card, TextAlign = ContentAlignment.MiddleLeft };
            l.SetBounds(0, y, cw - w - Px(12), Px(32));
            var c = new HpcCombo(32) { Width = w, Location = new Point(cw - w, y) };
            c.Items.AddRange(items);
            c.SelectedIndex = index;
            cur.Controls.Add(l); cur.Controls.Add(c);
            y = c.Bottom + Px(10);
            return c;
        }

        /// <summary>Überträgt die Auswahl in die Einstellungen (nach „Speichern“).</summary>
        public void Apply()
        {
            prefs.ConfirmStart = tConfirm.Checked;
            prefs.AlwaysAdmin = tAdmin.Checked;
            prefs.UpdateCheck = tUpdate.Checked;
            prefs.OutputView = cbView.SelectedIndex == 1 ? "Alle" : "Kurz";
            prefs.WrapOutput = tWrap.Checked;
            prefs.AutoNetDrives = tNet.Checked;
            prefs.CloudWatchMinutes = WatchMinutes[Math.Max(0, cbWatch.SelectedIndex)];
            prefs.ReportMaxFiles = ReportLimits[Math.Max(0, cbReportMax.SelectedIndex)];
            prefs.Language = packs[Math.Max(0, cbLang.SelectedIndex)].Code;
            prefs.Design = Theme.Designs[Math.Max(0, cbDesign.SelectedIndex)];
            prefs.Dark = tDark.Checked;
            prefs.LockLayout = tLock.Checked;
            NeedsRebuild = prefs.SlimScroll != tSlim.Checked || prefs.HelpDots != tDots.Checked;
            prefs.SlimScroll = tSlim.Checked;
            prefs.HelpDots = tDots.Checked;
            prefs.ProgressSymbol = tSymbol.Checked;
            prefs.SymbolModeColors = tSymColor.Checked;
            prefs.SymbolMotion = tSymMotion.Checked;
            prefs.MinimizeTo = MinimizeKeys[Math.Max(0, cbMinimize.SelectedIndex)];
            prefs.CloseAction = CloseKeys[Math.Max(0, cbClose.SelectedIndex)];
            prefs.HiddenTiles = string.Join(",", tTiles.Where(kv => !kv.Value.Checked).Select(kv => kv.Key));
            prefs.HeaderProgress = tHeader.Checked;
            int plot = PlotSizes[Math.Max(0, cbPlot.SelectedIndex)];
            if (plot != ClosestPlot(prefs.ProgressPlot)) prefs.ProgressPlot = plot;
        }

        // ---------------------------------------------------------------------
        //  Eintrag in der Navigation links
        // ---------------------------------------------------------------------
        private sealed class NavItem : Control
        {
            private readonly string sub;
            private readonly Font titleFont = Theme.SemiBold(10f), subFont = Theme.Regular(8.25f);
            private bool hover, selected;
            public bool Selected { get => selected; set { selected = value; Invalidate(); } }

            public NavItem(string title, string sub)
            {
                Text = title; this.sub = sub;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(Theme.Surface);
                Theme.Smooth(g);
                if (selected || hover)
                    Theme.FillRound(g, selected ? Theme.Card : Theme.Soft, selected ? Theme.Border : Color.Empty, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Px(8), selected ? 1 : 0);
                if (selected)
                    using (var b = new SolidBrush(Theme.Primary)) g.FillRectangle(b, Theme.Px(6), Theme.Px(12), Theme.Px(3), Height - Theme.Px(24));
                var one = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                int x = Theme.Px(16), w = Width - x - Theme.Px(6);
                TextRenderer.DrawText(g, Text, titleFont, new Rectangle(x, Theme.Px(7), w, Theme.Px(20)), selected ? Theme.Primary : Theme.Heading, one);
                TextRenderer.DrawText(g, sub, subFont, new Rectangle(x, Theme.Px(27), w, Theme.Px(18)), Theme.Muted, one);
            }
        }
    }
}
