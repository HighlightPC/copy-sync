using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Schrittleiste links (1 Willkommen · 2 Optionen · …)
    // =========================================================================
    internal sealed class StepRail : Control
    {
        private readonly string[] steps;
        private int current;
        private readonly Font font = Theme.Regular(10f), bold = Theme.SemiBold(10f), num = Theme.SemiBold(9f), foot = Theme.Regular(8.5f);
        public string Footer = "";

        public StepRail(string[] steps)
        {
            this.steps = steps;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Left;
            Width = Theme.Px(196);
            BackColor = Theme.Surface;
        }

        public int Current { get => current; set { current = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Surface);
            Theme.Smooth(g);
            using (var line = new Pen(Theme.Border)) g.DrawLine(line, Width - 1, 0, Width - 1, Height);
            int x = Theme.Px(26), y0 = Theme.Px(30), step = Theme.Px(52), d = Theme.Px(26);
            for (int i = 0; i < steps.Length; i++)
            {
                int y = y0 + i * step;
                if (i < steps.Length - 1)
                    using (var p = new Pen(i < current ? Theme.Primary : Theme.Border, Theme.Px(2)))
                        g.DrawLine(p, x + d / 2, y + d + Theme.Px(4), x + d / 2, y + step - Theme.Px(4));
                var r = new RectangleF(x, y, d, d);
                bool done = i < current, now = i == current;
                if (done || now)
                {
                    using var b = new SolidBrush(Theme.Primary);
                    g.FillEllipse(b, r);
                }
                else
                {
                    using var b = new SolidBrush(Color.White);
                    using var p = new Pen(Theme.BorderStrong, 1.4f);
                    g.FillEllipse(b, r); g.DrawEllipse(p, r);
                }
                string mark = done ? "✓" : (i + 1).ToString();
                TextRenderer.DrawText(g, mark, num, Rectangle.Round(r), done || now ? Color.White : Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                TextRenderer.DrawText(g, steps[i], now ? bold : font, new Point(x + d + Theme.Px(12), y + (d - Theme.Px(19)) / 2),
                    now ? Theme.Heading : done ? Theme.Text : Theme.Muted, TextFormatFlags.NoPrefix);
            }
            if (Footer.Length > 0)
                TextRenderer.DrawText(g, Footer, foot, new Rectangle(x, Height - Theme.Px(70), Width - x - Theme.Px(14), Theme.Px(60)), Theme.Muted,
                    TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.Bottom);
        }
    }

    // =========================================================================
    //  Fortschrittsbalken (bestimmt)
    // =========================================================================
    internal sealed class ProgressLine : Control
    {
        private double value;
        public ProgressLine()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Theme.Px(10);
        }
        public double Value { get => value; set { this.value = Math.Max(0, Math.Min(1, value)); Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, Theme.Soft, Color.Empty, r, Height / 2f, 0);
            if (value > 0)
                Theme.FillRound(g, Theme.Primary, Color.Empty, new RectangleF(0, 0, Math.Max(Height, (float)((Width - 1) * value)), Height - 1), Height / 2f, 0);
        }
    }

    /// <summary>Großer runder Haken bzw. Hinweiskreis auf der Abschlussseite.</summary>
    internal sealed class BigMark : Control
    {
        private readonly bool ok;
        public BigMark(bool ok)
        {
            this.ok = ok;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(Theme.Px(56), Theme.Px(56));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            using (var b = new SolidBrush(ok ? Theme.Primary : Theme.Warning)) g.FillEllipse(b, 1, 1, Width - 3, Height - 3);
            using var p = new Pen(Color.White, Theme.Px(4)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            if (ok) g.DrawLines(p, new[] { new PointF(Width * 0.29f, Height * 0.52f), new PointF(Width * 0.44f, Height * 0.66f), new PointF(Width * 0.71f, Height * 0.37f) });
            else { g.DrawLine(p, Width / 2f, Height * 0.28f, Width / 2f, Height * 0.56f); g.DrawLine(p, Width / 2f, Height * 0.72f, Width / 2f, Height * 0.73f); }
        }
    }

    // =========================================================================
    //  Der Assistent
    // =========================================================================
    internal sealed class SetupForm : Form
    {
        private readonly bool uninstall;
        private readonly SetupOptions opt;
        private readonly Installed existing;           // Installation: vorhandene Version · Entfernen: die zu entfernende
        private readonly bool startAtInstall;
        private readonly StepRail rail;
        private readonly Panel content;
        private readonly FlatButton bNext, bBack, bCancel;
        private readonly Label barNote;
        private int page;
        private bool handedOver;   // Ablauf an die Instanz mit Administratorrechten übergeben – ohne Rückfrage schließen
        private bool working;
        private List<string> notes = new List<string>();
        private ToggleSwitch tLaunch;
        private Segmented segLaunch;
        private int taskCount = -1;
        private bool licenseAccepted;   // Lizenzbestimmungen bestätigt – erst dann geht es weiter
        public int Result { get; private set; } = 1;
        /// <summary>Der Benutzer hat die Sprache gewechselt – das Fenster wird in der anderen Sprache neu aufgebaut.</summary>
        public bool SwitchLanguage { get; private set; }
        private Panel langLink;

        private static int Px(double v) => Theme.Px(v);

        public SetupForm(bool uninstall, SetupOptions opt, Installed existing, bool startAtInstall)
        {
            this.uninstall = uninstall; this.opt = opt; this.existing = existing; this.startAtInstall = startAtInstall;
            Text = uninstall ? L.T("HPC Copy&Sync entfernen") : L.F("HPC Copy&Sync {0} installieren", SetupEngine.Version);
            Font = Theme.Regular(9.75f);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Px(780), Px(540));
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }

            var header = new HeaderPanel(LoadLogo(), "Copy&Sync", uninstall ? L.T("Programm entfernen") : L.T("Kopieren · Verschieben · Synchronisieren – mit Original-Zeitstempeln"))
            { Badge = uninstall ? L.T("Deinstallation") : "Setup " + SetupEngine.Version };

            rail = new StepRail(uninstall ? new[] { L.T("Entfernen"), L.T("Wird entfernt"), L.T("Fertig") } : new[] { L.T("Willkommen"), L.T("Lizenz"), L.T("Optionen"), L.T("Installation"), L.T("Fertig") })
            { Footer = "Highlight PC\nBack to business!" };

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = Px(64), BackColor = Theme.Surface };
            bottom.Paint += (s, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawLine(p, 0, 0, bottom.Width, 0); };
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false, Padding = new Padding(0, Px(14), Px(16), 0), BackColor = Theme.Surface
            };
            bNext = new FlatButton(L.T("Weiter"), ButtonKind.Primary, 130);
            bBack = new FlatButton(L.T("Zurück"), ButtonKind.Secondary, 100);
            bCancel = new FlatButton(L.T("Abbrechen"), ButtonKind.Secondary, 100);
            flow.Controls.AddRange(new Control[] { bNext, bBack, bCancel });
            barNote = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, Font = Theme.Regular(8.75f),
                Padding = new Padding(Px(16), 0, 0, 0), BackColor = Theme.Surface
            };
            // Sprachumschalter (nur auf der ersten Seite): baut das Fenster in der anderen Sprache neu auf
            langLink = new Panel { Dock = DockStyle.Left, Width = Px(120), BackColor = Theme.Surface, Visible = false };
            var bLang = new FlatButton(L.English ? "Deutsch" : "English", ButtonKind.Secondary, 96) { Location = new Point(Px(16), Px(14)) };
            bLang.Click += (s, e) => { if (working) return; L.English = !L.English; SwitchLanguage = true; handedOver = true; Close(); };
            langLink.Controls.Add(bLang);
            bottom.Controls.Add(barNote);
            bottom.Controls.Add(langLink);
            bottom.Controls.Add(flow);

            content = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(Px(30), Px(24), Px(30), Px(10)) };

            Controls.Add(content);
            Controls.Add(rail);
            Controls.Add(bottom);
            Controls.Add(header);

            bNext.Click += (s, e) => Next();
            bBack.Click += (s, e) => { if (page > 0) ShowPage(page - 1); };
            bCancel.Click += (s, e) => Close();
            AcceptButton = bNext;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.TintTitleBar(Handle);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (uninstall) ShowPage(0);
            else if (startAtInstall) { licenseAccepted = true; ShowPage(3); RunInstall(); }
            else ShowPage(0);
            if (!uninstall && taskCount < 0)
                Task.Run(() => SetupEngine.CountTasks()).ContinueWith(t => { taskCount = t.Result; if (page == 2 && !working) ShowPage(2); },
                    TaskScheduler.FromCurrentSynchronizationContext());
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (working) { e.Cancel = true; return; }
            bool done = uninstall ? page == 2 : page == 4;
            if (!done && !handedOver && e.CloseReason == CloseReason.UserClosing &&
                Ask(uninstall ? L.T("HPC Copy&Sync nicht entfernen und das Programm schließen?") : L.T("Die Installation abbrechen?")) != DialogResult.Yes)
            { e.Cancel = true; return; }
            base.OnFormClosing(e);
        }

        private static Image LoadLogo()
        {
            try
            {
                var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("hpc-logo-white.png");
                return s == null ? null : Image.FromStream(s);
            }
            catch { return null; }
        }

        private DialogResult Ask(string text) =>
            HpcDialog.Show(this, null, text, MessageBoxIcon.Question, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button2);
        private void Info(string text, MessageBoxIcon icon = MessageBoxIcon.Information) =>
            HpcDialog.Show(this, null, text, icon, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1);

        // -----------------------------------------------------------------
        //  Bausteine für die Seiten
        // -----------------------------------------------------------------
        private int Y;
        private int CW => content.ClientSize.Width - content.Padding.Horizontal;
        private int CX => content.Padding.Left;

        private Label Heading(string text)
        {
            var l = Line(text, Theme.Heading, Theme.SemiBold(15f));
            Y += Px(4);
            return l;
        }

        private Label Line(string text, Color color, Font font, int indent = 0)
        {
            int w = CW - indent;
            var size = TextRenderer.MeasureText(text, font, new Size(w, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            var l = new Label { Text = text, ForeColor = color, Font = font, AutoSize = false, UseMnemonic = false, BackColor = Color.Transparent };
            l.SetBounds(CX + indent, Y, w, size.Height + Px(2));
            content.Controls.Add(l);
            Y = l.Bottom + Px(8);
            return l;
        }

        private Label Para(string text) => Line(text, Theme.Text, Theme.Regular(10f));

        private void Bullet(string title, string desc)
        {
            var mark = new Label { Text = "✓", ForeColor = Theme.Primary, Font = Theme.SemiBold(11f), AutoSize = false, BackColor = Color.Transparent };
            mark.SetBounds(CX, Y - Px(1), Px(22), Px(22));
            content.Controls.Add(mark);
            int y0 = Y;
            Line(title, Theme.Heading, Theme.SemiBold(10f), Px(26));
            Y -= Px(8);
            if (desc != null) Line(desc, Theme.Muted, Theme.Regular(9f), Px(26));
            Y += Px(2);
        }

        private Panel InfoBox(string text, Color accent)
        {
            int w = CW;
            var font = Theme.Regular(9.5f);
            var size = TextRenderer.MeasureText(text, font, new Size(w - Px(30), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            var box = new Panel { BackColor = Color.White };
            box.SetBounds(CX, Y, w, size.Height + Px(20));
            box.Paint += (s, e) =>
            {
                var g = e.Graphics; Theme.Smooth(g);
                Theme.FillRound(g, accent == Theme.Primary ? Theme.Soft : Color.FromArgb(255, 255, 246, 232), Color.Empty, new RectangleF(0, 0, box.Width - 1, box.Height - 1), Px(8), 0);
                using var b = new SolidBrush(accent);
                g.FillRectangle(b, 0, Px(6), Px(4), box.Height - Px(12));
                TextRenderer.DrawText(g, text, font, new Rectangle(Px(16), Px(10), box.Width - Px(28), box.Height - Px(14)), Theme.Text,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            };
            content.Controls.Add(box);
            Y = box.Bottom + Px(12);
            return box;
        }

        private ToggleSwitch Toggle(string title, string desc, bool on, Action<bool> set)
        {
            var t = new ToggleSwitch(title, desc) { Checked = on, BackColor = Color.White };
            t.Location = new Point(CX - Px(2), Y);
            t.CheckedChanged += (s, e) => set(t.Checked);
            content.Controls.Add(t);
            Y = t.Bottom + Px(4);
            return t;
        }

        private void SetButtons(string next, bool back, bool cancel, ButtonKind kind = ButtonKind.Primary)
        {
            bNext.Kind = kind;
            bNext.Text = next;
            bNext.Visible = next != null;
            bBack.Visible = back;
            bCancel.Visible = cancel;
            bNext.Enabled = bBack.Enabled = bCancel.Enabled = true;
        }

        // -----------------------------------------------------------------
        //  Seiten
        // -----------------------------------------------------------------
        private void ShowPage(int p)
        {
            page = p;
            rail.Current = p;
            content.SuspendLayout();
            foreach (Control c in content.Controls.Cast<Control>().ToList()) { content.Controls.Remove(c); c.Dispose(); }
            Y = content.Padding.Top;
            barNote.Text = "";
            langLink.Visible = !uninstall && !startAtInstall && p == 0 && !working;
            if (uninstall) { if (p == 0) PageRemove(); else if (p == 1) PageProgress(); else PageDone(); }
            else if (p == 0) PageWelcome();
            else if (p == 1) PageLicense();
            else if (p == 2) PageOptions();
            else if (p == 3) PageProgress();
            else PageDone();
            content.ResumeLayout();
            if (bNext.Visible) bNext.Focus();
        }

        private void PageWelcome()
        {
            Heading(L.F("Willkommen bei HPC Copy&Sync {0}", SetupEngine.Version));
            Para(L.T("Kopiert, verschiebt und synchronisiert Ordner mit robocopy – Dateien und Ordner behalten dabei ihr Original-Datum, auch auf Netzlaufwerken und NAS."));
            Y += Px(4);
            Bullet(L.T("Original-Zeitstempel für Dateien und Ordner"), L.T("„Erstellt“ und „Geändert“ bleiben erhalten, Ordnerzeiten werden am Ende nachgesetzt."));
            Bullet(L.T("Prüfung nach dem Kopieren und Fehlerliste"), L.T("Byte für Byte vergleichen, Fehlgeschlagenes gezielt erneut versuchen."));
            Bullet(L.T("Versionen aufheben statt löschen"), L.T("Beim Synchronisieren landet Gelöschtes vorher im Versionsordner."));
            Bullet(L.T("Warteschlange, Zeitplanung und Kopierbericht"), L.T("Mehrere Aufträge, Windows-Aufgabenplanung, Nachweis als PDF."));
            Y += Px(4);
            if (existing != null)
                InfoBox(SameVersion
                    ? L.F("HPC Copy&Sync {0} ist bereits installiert in {1} und wird erneut installiert – Einstellungen, Profile und geplante Aufgaben bleiben erhalten.", SetupEngine.Version, existing.Folder)
                    : L.F("HPC Copy&Sync {0} ist installiert in {1} und wird auf Version {2} aktualisiert – ", ShortVersion(existing.Version), existing.Folder, SetupEngine.Version) +
                      L.T("Einstellungen, Profile und geplante Aufgaben bleiben erhalten."), Theme.Primary);
            if (existing != null && !SetupEngine.SameFolder(existing.Folder, opt.Folder) && SetupEngine.SameFolder(SetupEngine.UpdateFolder(existing.Folder), opt.Folder))
                InfoBox(L.F("Der Programmordner heißt ab dieser Version „{0}“. Das Programm zieht dorthin um; der alte Ordner wird entfernt, Verknüpfungen und geplante Aufgaben werden umgestellt.", SetupEngine.FolderName), Theme.Primary);
            barNote.Text = L.T("Windows 10 oder 11 · .NET Framework 4.8 (in Windows enthalten)");
            SetButtons(L.T("Weiter"), false, true);
        }

        private void PageLicense()
        {
            Heading(L.T("Lizenzbestimmungen"));
            Line(L.T("Bitte lesen Sie die Lizenzbestimmungen. Zum Installieren müssen Sie ihnen zustimmen."), Theme.Text, Theme.Regular(9.75f));
            var box = LicenseText.Box(out _);
            int h = content.ClientSize.Height - content.Padding.Bottom - Y - Px(48);
            box.SetBounds(CX, Y, CW, Math.Max(Px(120), h));
            content.Controls.Add(box);
            Y = box.Bottom + Px(12);
            var privacy = LicenseText.Link(L.T("Datenschutzerklärung"), LicenseText.PrivacyUrl, Color.White);
            content.Controls.Add(privacy);
            privacy.Location = new Point(CX + CW - privacy.PreferredSize.Width, Y + Px(2));
            var accept = Toggle(L.T("Ich stimme den Lizenzbestimmungen zu"), null, licenseAccepted, v =>
            {
                licenseAccepted = v;
                bNext.Enabled = v;
                barNote.Text = v ? "" : L.T("„Weiter“ ist möglich, sobald Sie zugestimmt haben.");
            });
            accept.MaxWidth = privacy.Left - CX - Px(12);
            SetButtons(L.T("Weiter"), true, true);
            bNext.Enabled = licenseAccepted;
            barNote.Text = licenseAccepted ? "" : L.T("„Weiter“ ist möglich, sobald Sie zugestimmt haben.");
        }

        private void PageOptions()
        {
            Heading(L.T("Wie soll installiert werden?"));
            var all = new ModeTile(L.T("Für alle Benutzer"), L.T("In „Programme“. Windows fragt nach Administratorrechten.")) { Dock = DockStyle.None };
            var me = new ModeTile(L.T("Nur für mich"), L.T("Im eigenen Benutzerordner – ohne Administratorrechte.")) { Dock = DockStyle.None };
            int tw = (CW - Px(12)) / 2;
            all.SetBounds(CX, Y, tw, Px(84)); me.SetBounds(CX + tw + Px(12), Y, tw, Px(84));
            all.Checked = opt.AllUsers; me.Checked = !opt.AllUsers;
            content.Controls.Add(all); content.Controls.Add(me);
            Y = all.Bottom + Px(14);

            var lbl = Line(L.T("Zielordner"), Theme.Heading, Theme.SemiBold(9.5f));
            Y -= Px(4);
            var tb = new TextBox { Text = opt.Folder };
            var fb = new FieldBox(tb) { Anchor = AnchorStyles.Top | AnchorStyles.Left };
            var change = new FlatButton(L.T("Ändern …"), ButtonKind.Secondary, 100);
            change.Location = new Point(CX + CW - change.PreferredSize.Width - Px(2), Y);
            fb.SetBounds(CX, Y, change.Left - CX - Px(8), Px(34));
            content.Controls.Add(fb); content.Controls.Add(change);
            Y = fb.Bottom + Px(14);
            tb.TextChanged += (s, e) => opt.Folder = tb.Text.Trim().Trim('"');
            change.Click += (s, e) =>
            {
                using var d = new FolderBrowserDialog { Description = L.T("Installationsordner wählen"), SelectedPath = Directory.Exists(opt.Folder) ? opt.Folder : "" };
                if (d.ShowDialog(this) == DialogResult.OK)
                    tb.Text = d.SelectedPath.EndsWith(SetupEngine.FolderName, StringComparison.OrdinalIgnoreCase) ? d.SelectedPath : Path.Combine(d.SelectedPath, SetupEngine.FolderName);
            };

            void Mode(bool a)
            {
                bool wasDefault = string.Equals(opt.Folder, SetupEngine.DefaultFolder(!a), StringComparison.OrdinalIgnoreCase) || opt.Folder.Length == 0;
                opt.AllUsers = a;
                if (wasDefault) tb.Text = SetupEngine.DefaultFolder(a);
                UpdateInstallButton();
            }
            all.CheckedChanged += (s, e) => { if (all.Checked) Mode(true); };
            me.CheckedChanged += (s, e) => { if (me.Checked) Mode(false); };

            Toggle(L.T("Verknüpfung im Startmenü"), null, opt.StartMenu, v => opt.StartMenu = v);
            Toggle(L.T("Verknüpfung auf dem Desktop"), null, opt.Desktop, v => opt.Desktop = v);
            Toggle(L.T("Im Explorer-Kontextmenü anzeigen"), L.T("Rechtsklick auf einen Ordner › „Mit HPC Copy&Sync kopieren …“"), opt.ShellMenu, v => opt.ShellMenu = v);
            if (taskCount > 0)
                Toggle(L.F("Geplante Aufgaben auf diese Version umstellen ({0} gefunden)", taskCount),
                       L.T("Aufgaben, die HPC Copy&Sync noch von einem anderen Ort starten (z. B. „Downloads“), nutzen dann die installierte Version."),
                       opt.RetargetTasks, v => opt.RetargetTasks = v);
            UpdateInstallButton();
        }

        private void UpdateInstallButton()
        {
            bool elevate = opt.AllUsers && !SetupEngine.IsAdmin();
            SetButtons(elevate ? L.T("🛡  Installieren") : L.T("Installieren"), true, true);
            barNote.Text = elevate ? L.T("Windows fragt gleich nach Administratorrechten.") : L.T("Platzbedarf: ") + ((SetupEngine.PayloadSize() + new FileInfo(Assembly.GetExecutingAssembly().Location).Length) / 1024 + 1) + " KB";
        }

        private readonly List<Label> stepLabels = new List<Label>();
        private ProgressLine bar;
        private Label status;

        private void PageProgress()
        {
            Heading(uninstall ? L.T("HPC Copy&Sync wird entfernt …") : L.F("HPC Copy&Sync {0} wird installiert …", SetupEngine.Version));
            status = Line(L.T("Bitte einen Moment Geduld."), Theme.Muted, Theme.Regular(9.5f));
            bar = new ProgressLine();
            bar.SetBounds(CX, Y, CW, Px(10));
            content.Controls.Add(bar);
            Y = bar.Bottom + Px(18);
            stepLabels.Clear();
            SetButtons(null, false, false);
            bCancel.Visible = true; bCancel.Enabled = false;
        }

        private void AddStep(string text)
        {
            if (stepLabels.Count > 0) { var last = stepLabels[stepLabels.Count - 1]; last.Text = "✓  " + last.Text.Substring(3); last.ForeColor = Theme.Text; }
            if (text == L.T("Fertig")) return;
            var l = Line("›  " + text, Theme.Heading, Theme.Regular(9.75f));
            Y -= Px(2);
            stepLabels.Add(l);
            status.Text = text + " …";
        }

        private bool SameVersion => existing != null && ShortVersion(existing.Version) == SetupEngine.Version;
        private static string ShortVersion(string v) => v != null && v.EndsWith(".0") && v.Count(c => c == '.') >= 2 ? v.Substring(0, v.Length - 2) : v ?? "";

        private void PageDone()
        {
            rail.Current = uninstall ? 3 : 5;            // alle Schritte abgehakt
            bool ok = notes.Count == 0;
            var mark = new BigMark(ok) { Location = new Point(CX, Y) };
            content.Controls.Add(mark);
            Y = mark.Bottom + Px(14);
            if (uninstall)
            {
                Heading(ok ? L.T("HPC Copy&Sync wurde entfernt") : L.T("HPC Copy&Sync wurde größtenteils entfernt"));
                Para(opt.KeepSettings
                    ? L.T("Einstellungen, Profile und Protokolle sind noch vorhanden – bei einer Neuinstallation geht es nahtlos weiter. Berichte und kopierte Dateien bleiben unberührt.")
                    : L.T("Auch Einstellungen, Profile und Protokolle wurden gelöscht. Berichte und kopierte Dateien bleiben unberührt."));
            }
            else
            {
                Heading(existing == null || Result != 0 ? (Result == 0 ? L.T("Installation abgeschlossen") : L.T("Installation fehlgeschlagen"))
                        : SameVersion ? L.F("HPC Copy&Sync {0} wurde erneut installiert", SetupEngine.Version) : L.F("HPC Copy&Sync wurde auf {0} aktualisiert", SetupEngine.Version));
                if (Result != 0) Para(L.T("HPC Copy&Sync wurde nicht vollständig installiert. Bitte die Meldung unten prüfen und das Setup erneut starten."));
                else Para(L.F("HPC Copy&Sync {0} ist installiert in {1}.", SetupEngine.Version, opt.Folder));
                var done = new List<string>();
                if (Result != 0) opt.StartMenu = opt.Desktop = opt.ShellMenu = false;
                bool Failed(string prefix) => notes.Any(n => n.StartsWith(prefix, StringComparison.Ordinal));
                if (opt.StartMenu && !Failed(L.T("Startmenü-Verknüpfung nicht angelegt: "))) done.Add(L.T("Startmenü"));
                if (opt.Desktop && !Failed(L.T("Desktop-Verknüpfung nicht angelegt: "))) done.Add(L.T("Desktop"));
                if (opt.ShellMenu && !Failed(L.T("Kontextmenü: "))) done.Add(L.T("Explorer-Kontextmenü"));
                if (done.Count > 0) Line(L.T("Eingerichtet: ") + string.Join(" · ", done), Theme.Muted, Theme.Regular(9.5f));
                if (opt.RetargetTasks && SetupEngine.TasksRetargeted > 0)
                    Line(L.F(SetupEngine.TasksRetargeted == 1 ? "{0} geplante Aufgabe startet jetzt die installierte Version." : "{0} geplante Aufgaben starten jetzt die installierte Version.", SetupEngine.TasksRetargeted), Theme.Muted, Theme.Regular(9.5f));
            }
            if (notes.Count > 0)
            {
                Y += Px(4);
                InfoBox(string.Join("\n", notes), Theme.Warning);
            }
            if (!uninstall && Result == 0)
            {
                Y += Px(6);
                tLaunch = Toggle(L.T("HPC Copy&Sync jetzt starten"), null, true, v => { if (segLaunch != null) segLaunch.Enabled = v; });
                segLaunch = new Segmented(9.25f, "Normal", "Als Administrator", "Immer als Administrator") { BackColor = Color.White };
                segLaunch.Location = new Point(CX + Px(54), Y + Px(2));
                content.Controls.Add(segLaunch);
                Y = segLaunch.Bottom + Px(6);
                Line(L.T("„Immer als Administrator“: Windows fragt dann bei jedem Start nach. Später änderbar unter Extras › Einstellungen."), Theme.Muted, Theme.Regular(9f));
            }
            SetButtons(uninstall ? L.T("Schließen") : L.T("Fertig"), false, false);
            bCancel.Visible = false;
        }

        private void PageRemove()
        {
            Heading(L.T("HPC Copy&Sync entfernen"));
            Para(L.F("Version {0} in {1} wird vom Computer entfernt.", ShortVersion(existing.Version), existing.Folder));
            Y += Px(6);
            if (taskCount < 0) taskCount = SetupEngine.CountTasks();
            Toggle(L.T("Einstellungen, Profile und Protokolle behalten"),
                   L.T("Liegen unter %APPDATA%\\HPC CopySync – praktisch bei einer Neuinstallation."), opt.KeepSettings, v => opt.KeepSettings = v);
            if (taskCount > 0)
            {
                opt.RemoveTasks = true;
                Toggle(L.F("Geplante Aufgaben von HPC Copy&Sync löschen ({0})", taskCount), L.T("Sonst starten sie später ins Leere."), true, v => opt.RemoveTasks = v);
            }
            else opt.RemoveTasks = false;
            Y += Px(6);
            InfoBox(L.T("Berichte, Protokolldateien in eigenen Ordnern und natürlich alle kopierten Dateien bleiben unberührt."), Theme.Primary);
            SetButtons(L.T("Entfernen"), false, true, ButtonKind.Danger);
            if (existing.AllUsers && !SetupEngine.IsAdmin()) { bNext.Text = L.T("🛡  Entfernen"); barNote.Text = L.T("Windows fragt gleich nach Administratorrechten."); }
        }

        // -----------------------------------------------------------------
        //  Ablauf
        // -----------------------------------------------------------------
        private void Next()
        {
            if (working) return;
            if (uninstall)
            {
                if (page == 0) StartUninstall();
                else Close();
                return;
            }
            if (page == 0) ShowPage(1);
            else if (page == 1) { if (licenseAccepted) ShowPage(2); }
            else if (page == 2) StartInstall();
            else if (page == 4)
            {
                if (tLaunch != null && tLaunch.Checked) SetupEngine.LaunchApp(Path.Combine(opt.Folder, SetupEngine.ExeName), segLaunch != null ? segLaunch.Selected : 0);
                Close();
            }
        }

        private bool CheckFolder()
        {
            try
            {
                opt.Folder = Path.GetFullPath(opt.Folder.Trim());
                if (opt.Folder.Length < 4) { Info(L.T("Bitte einen Ordner angeben, nicht ein ganzes Laufwerk."), MessageBoxIcon.Warning); return false; }
                return true;
            }
            catch { Info(L.T("Der Zielordner ist ungültig."), MessageBoxIcon.Warning); return false; }
        }

        private bool CloseRunning(string folder)
        {
            if (SetupEngine.Running(folder).Count == 0) return true;
            if (HpcDialog.Show(this, null, L.T("HPC Copy&Sync ist noch geöffnet und wird jetzt geschlossen.\n\nLäuft gerade ein Kopiervorgang, fragt das Programm vorher nach."),
                               MessageBoxIcon.Information, MessageBoxButtons.OKCancel, MessageBoxDefaultButton.Button1) != DialogResult.OK) return false;
            Cursor = Cursors.WaitCursor;
            bool closed = SetupEngine.AskToClose(folder);
            Cursor = Cursors.Default;
            if (!closed) Info(L.T("HPC Copy&Sync läuft noch. Bitte das Programm schließen und es dann erneut versuchen."), MessageBoxIcon.Warning);
            return closed;
        }

        private void StartInstall()
        {
            if (!CheckFolder()) return;
            if (opt.AllUsers && !SetupEngine.IsAdmin())
            {
                if (SetupProgram.Elevate(SetupProgram.InstallArgs(opt) + " /weiter")) { working = false; Result = 0; handedOver = true; Hide(); Close(); }
                else Info(L.T("Ohne Administratorrechte geht nur „Nur für mich“. Bitte diese Option wählen oder die Anfrage von Windows bestätigen."), MessageBoxIcon.Warning);
                return;
            }
            if (!CloseRunning(opt.Folder)) return;
            if (existing != null && !SetupEngine.SameFolder(existing.Folder, opt.Folder) && !CloseRunning(existing.Folder)) return;
            ShowPage(3);
            RunInstall();
        }

        private async void RunInstall()
        {
            if (!CheckFolder()) { ShowPage(2); return; }
            working = true;
            var prog = new Progress<(string text, double v)>(x => { AddStep(x.text); bar.Value = x.v; });
            IProgress<(string, double)> ip = prog;
            try
            {
                notes = await Task.Run(() => SetupEngine.Install(opt, (t, v) => ip.Report((t, v))));
                await Task.Delay(400);
                Result = 0;
            }
            catch (Exception ex)
            {
                notes = new List<string> { L.T("Die Installation ist fehlgeschlagen: ") + ex.Message };
                Result = 1;
            }
            working = false;
            ShowPage(4);
        }

        private async void StartUninstall()
        {
            if (existing.AllUsers && !SetupEngine.IsAdmin())
            {
                if (SetupProgram.Elevate(SetupProgram.UninstallArgs(existing, opt) + " /weiter", SetupProgram.TrustedUninstaller(existing))) { Result = 0; handedOver = true; Hide(); Close(); }
                else Info(L.T("Zum Entfernen werden Administratorrechte benötigt."), MessageBoxIcon.Warning);
                return;
            }
            if (!CloseRunning(existing.Folder)) return;
            ShowPage(1);
            working = true;
            var prog = new Progress<(string text, double v)>(x => { AddStep(x.text); bar.Value = x.v; });
            IProgress<(string, double)> ip = prog;
            try
            {
                notes = await Task.Run(() => SetupEngine.Uninstall(existing, opt, (t, v) => ip.Report((t, v))));
                await Task.Delay(400);
                Result = 0;
            }
            catch (Exception ex) { notes = new List<string> { L.T("Fehler beim Entfernen: ") + ex.Message }; Result = 1; }
            working = false;
            ShowPage(2);
        }

        /// <summary>Entfernen direkt starten (nach dem Neustart mit Administratorrechten).</summary>
        public void AutoUninstall() => Shown += (s, e) => BeginInvoke(new Action(StartUninstall));
    }
}
