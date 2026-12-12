using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace RobocopyUI
{
    // Oberfläche im HPC-Design. Die Ablauf-Logik steht in MainForm.Logic.cs.
    public sealed partial class MainForm : Form
    {
        private const string AppName = "HPC Copy&Sync";
        private static readonly string AppVer = "2.0.1";
        private static readonly string CfgDir = AppPaths.Data;
        private static readonly string OldCfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RobocopyUI");
        private static readonly string CfgFile = Path.Combine(CfgDir, "letzte-einstellungen.json");
        private static readonly string LogDir = Path.Combine(CfgDir, "Protokolle");
        private static readonly string TaskProfileDir = Path.Combine(CfgDir, "Aufgaben");
        private static readonly string ProfileDir = Path.Combine(CfgDir, "Profile");
        private static readonly string QueuePath = Path.Combine(CfgDir, "warteschlange.json");

        private static readonly (string Key, string Text)[] CopyFlagItems =
        {
            ("DAT", "Daten, Attribute und Zeitstempel (Standard)"),
            ("DATS", "wie Standard + NTFS-Berechtigungen"),
            ("DATSOU", "Alles: + Besitzer und Überwachung (Adminrechte nötig)"),
        };
        private static readonly (string Key, string Text)[] SubdirItems =
        {
            ("E", "Alle Unterordner, auch leere (/E)"),
            ("S", "Nur Unterordner mit Inhalt (/S)"),
            ("None", "Keine Unterordner (nur oberste Ebene)"),
        };
        private static readonly (string Key, string Text)[] VerifyItems =
        {
            ("Off", "Aus – nicht prüfen"),
            ("Quick", "Schnell: vorhanden, Größe und Zeitstempel (empfohlen)"),
            ("Content", "Gründlich: zusätzlich Inhalt Byte für Byte vergleichen"),
        };
        private static readonly (string Key, string Text)[] AfterRunItems =
        {
            ("None", "Nichts tun"),
            ("Notify", "Benachrichtigen (Meldung im Infobereich + Ton)"),
            ("Shutdown", "Computer herunterfahren (2 Minuten Vorwarnung)"),
        };
        private static readonly (string Key, string Text)[] ReportItems =
        {
            ("", "Kein automatischer Bericht"),
            ("Pdf", "Nach jedem Lauf als PDF speichern"),
            ("Html", "Nach jedem Lauf als HTML speichern"),
        };

        // Steuerelemente
        private TextBox tbSource, tbDest, tbFilter, tbExclFiles, tbExclDirs, tbLog, tbExtra, tbCommand, tbRhFrom, tbRhTo, tbVersionDir;
        private RichTextBox tbOutput;
        private readonly OutputClassifier classifier = new OutputClassifier();
        private RadioButton rbCopy, rbMove, rbMirror, rbTwoWay;
        private ToggleSwitch chkGuard, chkTwoWayDel, chkShadow;
        private NumericUpDown numGuard;
        private HpcCombo cbCopyFlags, cbSubdirs, cbVerify, cbAfterRun, cbReport;
        private string reportDir = "";
        private FlatButton btnReportDir;
        private CheckBox chkDirTimes, chkFixDirTimes, chkFFT, chkDST, chkZ, chkXO, chkXJ, chkLogAppend, chkNP, chkSummary,
                         chkCompress, chkRunHours, chkPreScan, chkVersions, chkBackup, chkUnbuffered;
        private Segmented segSpeed;
        private HpcCombo cbPriority;
        private Label lblSpeed;
        private NumericUpDown numRate;

        private static readonly (string Key, string Text)[] PriorityItems =
        {
            ("Normal", "Normal"), ("Low", "Niedrig – PC bleibt flüssig"), ("Idle", "Leerlauf – nur wenn nichts los ist"),
        };
        /// <summary>Tempo-Voreinstellungen: Threads und Priorität. Alles andere gilt als „Eigene“.</summary>
        private static readonly (string Name, int Threads, string Priority, string Hint)[] SpeedPresets =
        {
            ("Schonend", 2, "Low", "nebenher weiterarbeiten"), ("Ausgewogen", 8, "Normal", "empfohlen"),
            ("Schnell", 16, "Normal", "für NAS und SSD"), ("Maximal", 32, "Normal", "schnelles Netz, viele kleine Dateien"),
        };
        private NumericUpDown numThreads, numRetries, numWait, numIpg, numMaxAge, numMinAge, numMaxSize, numMinSize, numVersionDays;
        private ToolStripMenuItem miFailures, miShellMenu, miReport, miAdmin;
        private FlatButton btnTest, btnStart, btnStop, btnPause, btnPreview;
        private RunPanel runPanel;
        private Panel runHost;
        private HeaderPanel headerHost;
        private HeaderProgress headerProgress;
        private TableLayoutPanel rootTable;
        private ToolStripMenuItem miPause;
        private StatusBar statusBar;
        private Control[] lockable;
        private ToolStripItem[] idleOnly, busyOnly;
        private readonly ToolTip tip = new ToolTip { AutoPopDelay = 20000 };
        private readonly Dictionary<string, int> tileHeights = new Dictionary<string, int>();   // von Hand gezogene Kachelhöhen (Pixel bei 100 %)

        // Zustand
        private bool loading, busy, closeWhenDone;

        // Ausgabe mit Filter
        private readonly List<(LineKind kind, string text)> outLines = new List<(LineKind, string)>();
        private int outDropped;                         // so viele Zeilen wurden bei sehr langen Läufen vorn verworfen (für Protokoll-Positionen)
        private const int OutBoxTail = 30_000;          // Ansicht „Alle“: nach einem Neuaufbau nur die letzten Zeilen ins Feld (sonst friert das Fenster ein)
        private int problemCount;
        private bool placeholderShown, hasErrors;
        private int outView, lastView;                  // Ausgabe: 0 = Übersicht, 1 = Alle, 2 = nur Fehler und Warnungen
        private bool problemsOnly => outView == 2;
        private readonly AppPrefs prefs = AppPrefs.Current;
        private Card cardOut;
        private CodePanel console;
        private TileLayout tiles;
        private OutputWindow outWin;
        private bool closingAll;
        private ToolStripMenuItem miFloat, miDark, miLock;
        /// <summary>Fenster nach dem Schließen neu aufbauen (Design oder Sprache geändert).</summary>
        public bool RestartUi { get; private set; }
        private bool rebuilt;                           // dieses Fenster ist ein Neuaufbau – Startprüfungen nicht wiederholen
        private static List<string> carryOutput;        // Ausgabe und Fensterlage über den Neuaufbau retten
        private static Rectangle carryBounds;
        private static FormWindowState carryState;
        private Segmented outFilter;
        private Action placeFilter;
        private ToolStripMenuItem miProblemsOnly;

        // Befehlszeile / Warteschlange
        private readonly CliOptions cli;
        private bool cliMode, queueRunning;
        private string jobLabel;
        private volatile bool stopRequested;
        private System.Diagnostics.Process proc;
        private DateTime opStart;
        private readonly ConcurrentQueue<string> outQueue = new ConcurrentQueue<string>();
        private readonly Timer timer = new Timer { Interval = 150 };

        private static int Px(double v) => Theme.Px(v);

        public MainForm(CliOptions options = null)
        {
            cli = options ?? new CliOptions();
            if (cli.Minimized) WindowState = FormWindowState.Minimized;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Scale = g.DpiX / 96f * Theme.FontZoom;   // FontZoom: nur Bildschirmprüfung
            Font = Theme.Regular(9.75f);
            Text = AppName + " – Kopieren mit Original-Zeitstempeln";
            BackColor = Theme.Surface;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception dx) { Diag.Ignored(dx); }
            InitSymbol();
            var wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(Px(1320), wa.Width - 20), Math.Min(Px(920), wa.Height - 20));
            MinimumSize = new Size(Math.Min(Px(1000), wa.Width), Math.Min(Px(640), wa.Height));
            StartPosition = FormStartPosition.CenterScreen;
            if (!carryBounds.IsEmpty)
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = carryBounds;
                if (carryState == FormWindowState.Maximized) WindowState = FormWindowState.Maximized;
                carryBounds = Rectangle.Empty;
            }

            SuspendLayout();
            BuildUi();
            ResumeLayout(true);
            L.Apply(this, tip);
            if (ShowsAdmin) Text += "  [" + L.T("Administrator") + "]";

            timer.Tick += (s, e) => FlushOutput();
            timer.Start();

            MigrateOldSettings();
            var initial = new Settings();
            if (File.Exists(CfgFile)) { try { initial = Settings.Load(CfgFile); } catch (Exception dx) { Diag.Ignored(dx); } }
            ApplySettings(initial);
            SyncShellMenu();
            SetBusy(false);
            SetStatus("Bereit.");
            if (carryOutput != null) { rebuilt = true; foreach (string l in carryOutput) Log(l); carryOutput = null; }
            else
            {
                Log($"{AppName} {AppVer} – bereit.");
                Log("Tipp: Erst einen Testlauf (F6) machen, dann starten (F5). Hilfe mit Bildern: F1");
            }
            ShowIdlePanel();
        }

        /// <summary>Kachel „Ablauf“ im Ruhezustand – beim Start und nach einer Vorschau ohne Lauf.</summary>
        private void ShowIdlePanel() =>
            runPanel.SetIdle("Bereit", "Hier erscheinen Fortschritt, Restzeit, Ergebnis und Prüfung. Ordner behalten ihr Original-Datum.",
                "Quelle und Ziel wählen", SyncMode ? "Vorschau" : "Testlauf  (F6)", "Starten  (F5)");

        private bool SyncMode => rbMirror != null && (rbMirror.Checked || rbTwoWay.Checked);

        /// <summary>Beim Synchronisieren und Abgleichen wird die Vorschau hervorgehoben und als Schritt 2 genannt.</summary>
        private void UpdatePreviewHint()
        {
            if (btnPreview == null || runPanel == null) return;
            btnPreview.Emphasis = SyncMode;
            if (runPanel.IsIdle && !busy) ShowIdlePanel();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.TintTitleBar(Handle);
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        /// <summary>Kennzeichnung in Titel, Kopf und Statusleiste (HPC_DEMO_ADMIN nur für Bildschirmfotos).</summary>
        private static bool ShowsAdmin => Robo.IsAdmin() || Environment.GetEnvironmentVariable("HPC_DEMO_ADMIN") == "1";

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // dunkle Scrollbalken für Konsole und Befehlsvorschau (Windows 10 1809+)
            try { SetWindowTheme(tbOutput.Handle, "DarkMode_Explorer", null); SetWindowTheme(tbCommand.Handle, "DarkMode_Explorer", null); } catch (Exception dx) { Diag.Ignored(dx); }
        }

        // =====================================================================
        //  Bausteine
        // =====================================================================
        private static Label NewLabel(string text) => new Label
        {
            Text = text, AutoSize = true, Anchor = AnchorStyles.Left, UseMnemonic = false,
            ForeColor = Theme.Text, Margin = new Padding(Px(2), Px(3), Px(10), Px(3))
        };

        private static Label NewInfo(string text)
        {
            var l = new Label
            {
                Text = text, AutoSize = true, Anchor = AnchorStyles.Left, UseMnemonic = false, ForeColor = Theme.Muted,
                Font = Theme.Regular(8.75f), MaximumSize = new Size(Px(660), 0), Margin = new Padding(Px(2), Px(8), Px(2), Px(2))
            };
            // in schmalen Kacheln auf die vorhandene Breite umbrechen – sonst fehlt die letzte Zeile
            EventHandler fit = (s, e) =>
            {
                if (l.Parent == null || l.Parent.ClientSize.Width < Px(60)) return;
                int w = Math.Max(Px(120), Math.Min(Px(660), l.Parent.ClientSize.Width - l.Left - l.Margin.Right - l.Parent.Padding.Right));
                if (l.MaximumSize.Width != w) l.MaximumSize = new Size(w, 0);
            };
            l.ParentChanged += (s, e) => { if (l.Parent != null) { l.Parent.SizeChanged += fit; fit(s, e); } };
            l.LocationChanged += fit;
            return l;
        }

        private static TextBox NewText() => new TextBox();

        /// <summary>Einstellungen und Profile der Vorversion (RobocopyUI) einmalig übernehmen.</summary>
        private static void MigrateOldSettings()
        {
            try
            {
                if (AppPaths.Portable || Directory.Exists(CfgDir) || !Directory.Exists(OldCfgDir)) return;
                Directory.CreateDirectory(CfgDir);
                foreach (var f in Directory.GetFiles(OldCfgDir, "*.json"))
                    File.Copy(f, Path.Combine(CfgDir, Path.GetFileName(f)), false);
            }
            catch (Exception dx) { Diag.Ignored(dx); }
        }

        private static NumericUpDown NewNum(int min, int max, int value) => new NumericUpDown
        {
            Minimum = min, Maximum = max, Value = value, Width = Px(80),
            Font = Theme.Regular(10f), ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle,
            Anchor = AnchorStyles.Left, Margin = new Padding(Px(3), Px(8), Px(3), Px(6))
        };

        private static HpcCombo NewCombo((string Key, string Text)[] items)
        {
            var c = new HpcCombo(30) { Width = Px(390), Anchor = AnchorStyles.Left, Margin = new Padding(Px(3), Px(4), Px(3), Px(4)) };
            foreach (var i in items) c.Items.Add(i.Text);
            c.SelectedIndex = 0;
            return c;
        }

        private static TableLayoutPanel NewGrid(int cols, int stretchCol = -1)
        {
            var t = new TableLayoutPanel
            {
                ColumnCount = cols, RowCount = 0, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top, BackColor = Theme.Card, Margin = new Padding(0)
            };
            for (int i = 0; i < cols; i++)
                t.ColumnStyles.Add(i == stretchCol ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.AutoSize));
            return t;
        }

        private static void AddRow(TableLayoutPanel grid, params Control[] controls)
        {
            int r = grid.RowCount;
            grid.RowCount = r + 1;
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            for (int col = 0; col < controls.Length; col++)
                if (controls[col] != null) grid.Controls.Add(controls[col], col, r);
            var last = controls[controls.Length - 1];
            if (last != null && controls.Length < grid.ColumnCount)
                grid.SetColumnSpan(last, grid.ColumnCount - controls.Length + 1);
        }

        private static FlowLayoutPanel NewFlow(params Control[] controls)
        {
            var f = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                Margin = new Padding(0), Anchor = AnchorStyles.Left, BackColor = Theme.Card
            };
            foreach (var c in controls)
            {
                if (c is Label) c.Margin = new Padding(Px(4), Px(10), Px(6), Px(3));
                f.Controls.Add(c);
            }
            return f;
        }

        private static Card NewCard(string title, Control content, bool fill = false)
        {
            var card = new Card(title, fill);
            content.Dock = fill ? DockStyle.Fill : DockStyle.Top;
            card.Controls.Add(content);
            return card;
        }

        private int optPage;

        /// <summary>Hilfe-Punkt („?“) hinter den Titel einer Kachel setzen.</summary>
        private void AddHelp(Card card, string topic) => AddHelp(card, () => topic);

        private void AddHelp(Card card, Func<string> topic)
        {
            if (!prefs.HelpDots) return;
            var dot = new HelpDot(topic) { Location = new Point(card.TitleRight + Px(7), Px(13)) };
            card.Controls.Add(dot);
            tip.SetToolTip(dot, "Kurze Erklärung anzeigen");
        }

        /// <summary>Die bebilderte Hilfe im Browser öffnen (F1), optional an einer Sprungmarke.</summary>
        private void OpenHelp(string anchor)
        {
            HelpPopup.CloseCurrent();
            if (HelpCenter.Open(this, anchor)) SetStatus("Hilfe im Browser geöffnet.");
        }

        private ToolStripMenuItem AddMenu(ToolStripItemCollection parent, string text, Action action, Keys keys = Keys.None)
        {
            var mi = new ToolStripMenuItem(text);
            if (action != null) mi.Click += (s, e) => action();
            if (keys != Keys.None) mi.ShortcutKeys = keys;
            parent.Add(mi);
            return mi;
        }

        private static void EnableFolderDrop(TextBox tb)
        {
            tb.AllowDrop = true;
            tb.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            tb.DragDrop += (s, e) =>
            {
                if (e.Data.GetData(DataFormats.FileDrop) is string[] items && items.Length > 0)
                {
                    string p = items[0];
                    if (File.Exists(p)) p = Path.GetDirectoryName(p);
                    tb.Text = p;
                }
            };
        }

        private static Image LoadLogo()
        {
            try
            {
                var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("hpc-logo-white.png");
                return s == null ? null : Image.FromStream(s);
            }
            catch (Exception dx) { Diag.Ignored(dx); return null; }
        }

        // =====================================================================
        //  Aufbau
        // =====================================================================
        private void BuildUi()
        {
            // --- Kopf + Menü ---------------------------------------------------------
            var header = new HeaderPanel(LoadLogo(), "Copy&Sync", "Kopieren · Verschieben · Synchronisieren");
            header.Badge = "v" + AppVer;
            if (ShowsAdmin) header.Badge2 = L.T("Administrator");
            header.ThemeClick += (s, e) => ToggleDark();
            headerHost = header;

            // --- Quelle und Ziel --------------------------------------------------------
            tbSource = NewText();
            tbDest = NewText();
            EnableFolderDrop(tbSource);
            EnableFolderDrop(tbDest);
            tip.SetToolTip(tbSource, "Ordner, der kopiert/verschoben werden soll");
            tip.SetToolTip(tbDest, "Zielordner, z. B. Z:\\Backup\\Fotos oder \\\\NAS\\Daten\\Fotos – wird bei Bedarf angelegt");
            var gPaths = NewGrid(5, 1);
            var btnSrc = new FlatButton("Durchsuchen …", ButtonKind.Secondary, 110) { Tag = "src" };
            var btnSrcOpen = new FlatButton("Öffnen", ButtonKind.Ghost, 70);
            var btnDst = new FlatButton("Durchsuchen …", ButtonKind.Secondary, 110);
            var btnDstOpen = new FlatButton("Öffnen", ButtonKind.Ghost, 70);
            AddRow(gPaths, NewLabel("Quelle"), new FieldBox(tbSource), null, btnSrc, btnSrcOpen);
            AddRow(gPaths, NewLabel("Ziel"), new FieldBox(tbDest), null, btnDst, btnDstOpen);
            // Tausch-Knopf zwischen den beiden Feldern (neu in 1.8)
            var btnSwap = new SwapButton();
            btnSwap.Click += (s, e) => { SwapPaths(); SetStatus("Quelle und Ziel getauscht."); };
            tip.SetToolTip(btnSwap, "Quelle und Ziel tauschen");
            gPaths.Controls.Add(btnSwap, 2, 0);
            gPaths.SetRowSpan(btnSwap, 2);
            AddRow(gPaths, null, NewInfo("Netzlaufwerk als Laufwerksbuchstabe (Z:\\Ordner) oder UNC-Pfad (\\\\Server\\Freigabe\\Ordner). Ordner lassen sich auch per Drag & Drop in die Felder ziehen."));
            btnSrc.Click += (s, e) => BrowseFolder(tbSource, "Quellordner auswählen");
            btnSrcOpen.Click += (s, e) => OpenInExplorer(tbSource.Text);
            btnDst.Click += (s, e) => BrowseFolder(tbDest, "Zielordner auswählen (z. B. auf dem Netzlaufwerk)");
            btnDstOpen.Click += (s, e) => OpenInExplorer(tbDest.Text);
            var cardPaths = NewCard("Quelle und Ziel", gPaths);
            AddHelp(cardPaths, "paths");

            // --- Modus ---------------------------------------------------------------------
            rbCopy = new ModeTile("Kopieren", "Neue und geänderte Dateien ins Ziel kopieren. Im Ziel wird nichts gelöscht.", 0);
            rbMove = new ModeTile("Verschieben", "Ins Ziel kopieren und danach in der Quelle löschen – nicht umkehrbar.", 1);
            rbMirror = new ModeTile("Synchronisieren", "Ziel wird exakte Kopie der Quelle (/MIR). Überzähliges im Ziel wird gelöscht.", 2);
            rbTwoWay = new ModeTile("Abgleichen", "Beide Ordner auf denselben Stand bringen – in beide Richtungen, die neuere Datei gewinnt.", 3);
            var gMode = new TableLayoutPanel { ColumnCount = 4, RowCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Card, Margin = new Padding(0) };
            for (int i = 0; i < 4; i++) gMode.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            gMode.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            gMode.Controls.Add(rbCopy, 0, 0);
            gMode.Controls.Add(rbMove, 1, 0);
            gMode.Controls.Add(rbMirror, 2, 0);
            gMode.Controls.Add(rbTwoWay, 3, 0);
            var cardMode = NewCard("Modus", gMode);
            // schmale Spalte: zwei Reihen mit je zwei Kacheln, damit kein Titel abgeschnitten wird
            var modeTiles = new[] { (ModeTile)rbCopy, (ModeTile)rbMove, (ModeTile)rbMirror, (ModeTile)rbTwoWay };
            int modeNeed = modeTiles.Max(t => t.TitleWidth + t.Margin.Horizontal);
            // die Erklärung steht nicht mehr in der Kachel, sondern erscheint beim Überfahren mit der Maus
            foreach (var t in modeTiles) tip.SetToolTip(t, t.Text + ": " + t.Description);
            void fitModes()
            {
                int cols = gMode.Width >= 4 * modeNeed || gMode.Width < Px(80) ? 4 : 2;
                if (gMode.ColumnCount == cols) return;
                gMode.SuspendLayout();
                gMode.ColumnStyles.Clear(); gMode.RowStyles.Clear();
                gMode.ColumnCount = cols; gMode.RowCount = 4 / cols;
                for (int i = 0; i < cols; i++) gMode.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));
                for (int i = 0; i < 4 / cols; i++) gMode.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                for (int i = 0; i < 4; i++) gMode.SetCellPosition(modeTiles[i], new TableLayoutPanelCellPosition(i % cols, i / cols));
                gMode.ResumeLayout();
            }
            gMode.SizeChanged += (s, e) => fitModes();
            AddHelp(cardMode, "mode");

            // --- Optionen (Navigation + Seiten) ----------------------------------------------
            // Seite 1: Zeitstempel
            cbCopyFlags = NewCombo(CopyFlagItems);
            tip.SetToolTip(cbCopyFlags, "Bei allen drei Varianten bleiben die Zeitstempel der Dateien erhalten.");
            chkDirTimes = new ToggleSwitch("Ordner-Zeitstempel übernehmen (/DCOPY:DAT)", "Ohne diese Option erhalten Ordner im Ziel das aktuelle Datum.");
            chkFixDirTimes = new ToggleSwitch("Ordner-Zeitstempel am Ende nochmals setzen (empfohlen)", "Windows ändert das Ordnerdatum, sobald darin Dateien angelegt oder gelöscht werden.");
            chkFFT = new ToggleSwitch("2-Sekunden-Toleranz (/FFT)", "Für NAS mit Linux/Samba oder FAT/exFAT – verhindert unnötiges Neukopieren.");
            chkDST = new ToggleSwitch("Sommerzeit-Abweichung ignorieren (/DST)", "Ein Zeitunterschied von genau 1 Stunde gilt als gleich.");
            var p1 = NewGrid(2, 1);
            AddRow(p1, NewLabel("Kopierumfang"), cbCopyFlags);
            AddRow(p1, chkDirTimes);
            AddRow(p1, chkFixDirTimes);
            AddRow(p1, chkFFT);
            AddRow(p1, chkDST);
            AddRow(p1, NewInfo("Dateien behalten immer ihre Original-Zeitstempel („Erstellt“ und „Geändert“) – dafür sorgt das T in /COPY:DAT."));

            // Seite 2: Kopieren
            cbSubdirs = NewCombo(SubdirItems);
            numRetries = NewNum(0, 9999, 3);
            numWait = NewNum(0, 3600, 5);
            chkZ = new ToggleSwitch("Abgebrochene Dateien fortsetzen (/Z)", "Neustartbarer Modus bei instabilem Netzwerk – etwas langsamer.");
            chkXO = new ToggleSwitch("Neuere Dateien im Ziel nicht überschreiben (/XO)", "Ältere Dateien aus der Quelle werden übersprungen.");
            chkXJ = new ToggleSwitch("Verknüpfungspunkte überspringen (/XJ)", "Verhindert Endlosschleifen, z. B. in Benutzerprofilen.");
            chkBackup = new ToggleSwitch("Sicherungsmodus (/B) – auch ohne Leserechte kopieren",
                                         "Umgeht „Zugriff verweigert“ per Sicherungsrecht – nur als Administrator (siehe Menü Datei).");
            chkShadow = new ToggleSwitch("Geöffnete Dateien über eine Schattenkopie lesen (VSS)",
                                         "Auch für Dateien, die gerade benutzt werden – lokale Quelle, nur als Administrator.");
            var p2 = NewGrid(2, 1);
            AddRow(p2, NewLabel("Unterordner"), cbSubdirs);
            AddRow(p2, NewLabel("Bei Fehlern"), NewFlow(numRetries, NewLabel("Wiederholungen (/R)"), numWait, NewLabel("Sek. Wartezeit (/W)")));
            AddRow(p2, chkZ);
            AddRow(p2, chkXO);
            AddRow(p2, chkXJ);
            AddRow(p2, chkBackup);
            AddRow(p2, chkShadow);

            // Seite 3: Tempo (bis 1.5 „Netzwerk“)
            segSpeed = new Segmented(9.25f, SpeedPresets.Select(x => x.Name).Concat(new[] { "Eigene" }).ToArray())
            { Anchor = AnchorStyles.Left, Margin = new Padding(Px(3), Px(4), Px(4), Px(4)) };
            tip.SetToolTip(segSpeed, "Schonend: 2 Threads, niedrige Priorität – nebenher weiterarbeiten\nAusgewogen: 8 Threads – empfohlen\n" +
                                     "Schnell: 16 Threads – für NAS und SSD\nMaximal: 32 Threads – schnelles Netz, viele kleine Dateien");
            lblSpeed = NewLabel("");
            lblSpeed.ForeColor = Theme.Muted;
            numThreads = NewNum(0, 128, 8);
            cbPriority = NewCombo(PriorityItems);
            cbPriority.Width = Px(236);
            tip.SetToolTip(cbPriority, "Priorität des robocopy-Prozesses. Mit niedriger Priorität haben andere Programme Vorrang –\nideal, wenn während des Kopierens weitergearbeitet wird.");
            numRate = NewNum(0, 100000, 0);
            tip.SetToolTip(numRate, "Schont die Leitung, z. B. während der Arbeitszeit. robocopy kopiert dann mit einem Thread.\nAb Windows 11 / Server 2022 über /IoRate, sonst angenähert über /IPG.");
            numIpg = NewNum(0, 60000, 0);
            numIpg.Increment = 10;
            numIpg.Width = Px(64);
            chkUnbuffered = new ToggleSwitch("Große Dateien ungepuffert kopieren (/J)", "Schneller bei sehr großen Dateien (ISO, VHDX, Video) – bei vielen kleinen eher langsamer.");
            chkCompress = new ToggleSwitch("SMB-Komprimierung (/COMPRESS)", "Schneller über WLAN oder 1-Gbit-LAN zum NAS – ab Windows 10 / Server 2019.");
            chkRunHours = new ToggleSwitch("Nur im Zeitfenster (/RH)");
            tip.SetToolTip(chkRunHours, "Außerhalb des Zeitfensters wartet robocopy, bis es wieder beginnt – z. B. nur nachts kopieren.");
            tbRhFrom = NewText();
            tbRhTo = NewText();
            var p3n = NewGrid(2, 1);
            AddRow(p3n, NewLabel("Tempo"), NewFlow(segSpeed, lblSpeed));
            AddRow(p3n, NewLabel("Threads (/MT)"), NewFlow(numThreads, NewLabel("gleichzeitig"), NewLabel("   Priorität"), cbPriority));
            AddRow(p3n, NewLabel("Tempolimit"), NewFlow(numRate, NewLabel("MB/s  (0 = aus)"), NewLabel("   oder Pause"), numIpg, NewLabel("ms (/IPG)")));
            AddRow(p3n, chkUnbuffered);
            AddRow(p3n, chkCompress);
            AddRow(p3n, NewLabel("Kopierzeiten"), NewFlow(chkRunHours, NewLabel(" von"), new FieldBox(tbRhFrom, 66), NewLabel("bis"), new FieldBox(tbRhTo, 66), NewLabel("Uhr")));

            // Seite 4: Filter
            tbFilter = NewText();
            tbExclFiles = NewText();
            tbExclDirs = NewText();
            numMaxAge = NewNum(0, 36500, 0);
            numMinAge = NewNum(0, 36500, 0);
            numMaxSize = NewNum(0, 10_000_000, 0);
            numMinSize = NewNum(0, 10_000_000, 0);
            var p3 = NewGrid(3, 1);
            FlatButton Pick(string tipText, Action a)
            {
                var b = new FlatButton("Auswählen …", ButtonKind.Secondary, 104, 34);
                b.Click += (o, e) => a();
                tip.SetToolTip(b, tipText);
                return b;
            }
            AddRow(p3, NewLabel("Nur diese Dateien"), new FieldBox(tbFilter), Pick("Dateien in der Quelle anklicken – nur sie werden kopiert.", () => PickFilterFiles(false)));
            AddRow(p3, NewLabel("Dateien ausschließen"), new FieldBox(tbExclFiles), Pick("Dateien anklicken, die nicht kopiert werden sollen.", () => PickFilterFiles(true)));
            AddRow(p3, NewLabel("Ordner ausschließen"), new FieldBox(tbExclDirs), Pick("Ordner wählen, der nicht kopiert werden soll.", PickExcludeDir));
            AddRow(p3, NewLabel("Dateialter"), NewFlow(NewLabel("nur jünger als"), numMaxAge, NewLabel("Tage    nur älter als"), numMinAge, NewLabel("Tage")));
            AddRow(p3, NewLabel("Dateigröße"), NewFlow(NewLabel("nur bis"), numMaxSize, NewLabel("MB    nur ab"), numMinSize, NewLabel("MB")));
            AddRow(p3, null, NewInfo("Mehrere Einträge mit Semikolon trennen, z. B.  *.tmp; ~$*; Thumbs.db  –  Platzhalter * und ? sind erlaubt. Ordner als Name (z. B. Temp) oder kompletter Pfad. Alter und Größe: 0 = aus."));

            // Seite 5: Sicherheit – Prüfung, Versionen und Abschluss
            cbVerify = NewCombo(VerifyItems);
            cbAfterRun = NewCombo(AfterRunItems);
            chkPreScan = new ToggleSwitch("Fortschritt vorab berechnen", "Zählt vor dem Start, was zu tun ist – zeigt dann Prozent und Restzeit.");
            chkVersions = new ToggleSwitch("Versionen aufheben statt löschen oder überschreiben",
                                           "Was im Ziel gelöscht (Synchronisieren) oder überschrieben würde, kommt vorher in einen Versionsordner.");
            tbVersionDir = NewText();
            numVersionDays = NewNum(0, 36500, 30);
            tip.SetToolTip(tbVersionDir, "Ordnername im Ziel (Standard „_Versionen“) oder ein kompletter Pfad");
            chkGuard = new ToggleSwitch("Löschbremse");
            tip.SetToolTip(chkGuard, "Stoppt vor dem Löschen, wenn die Quelle leer ist oder auffällig viele Dateien wegfielen –\nzum Beispiel, weil ein Laufwerk nicht eingehängt ist. Im Fenster wird nachgefragt, eine Aufgabe bricht ab.");
            numGuard = NewNum(1, 100, 50);
            numGuard.Width = Px(64);
            chkTwoWayDel = new ToggleSwitch("Abgleichen: Löschungen auf die andere Seite übertragen",
                                            "Der Stand wird nach jedem Abgleich gemerkt. Ohne diese Option wird nie gelöscht.");
            var p5 = NewGrid(2, 1);
            AddRow(p5, NewLabel("Nach dem Kopieren"), cbVerify);
            AddRow(p5, NewFlow(chkGuard, NewLabel(" stoppt ab"), numGuard, NewLabel("% Löschungen oder leerer Quelle")));
            AddRow(p5, chkTwoWayDel);
            AddRow(p5, chkVersions);
            AddRow(p5, NewLabel("Versionsordner"), NewFlow(new FieldBox(tbVersionDir, 150), NewLabel("aufheben"), numVersionDays, NewLabel("Tage  (0 = für immer)")));
            AddRow(p5, chkPreScan);
            AddRow(p5, NewLabel("Wenn fertig"), cbAfterRun);
            AddRow(p5, NewInfo("Versionen liegen im Ziel unter _Versionen\\Datum_Uhrzeit, mit Original-Zeitstempeln. „Gründlich“ prüft Byte für Byte – über das Netzwerk dauert das so lange wie das Kopieren."));

            // Seite 6: Protokoll
            tbLog = NewText();
            tbExtra = NewText();
            chkLogAppend = new ToggleSwitch("An bestehendes Protokoll anhängen", "Statt die Protokolldatei bei jedem Lauf zu überschreiben.");
            chkNP = new ToggleSwitch("Prozentanzeige ausblenden (/NP)", "Empfohlen – hält die Ausgabe übersichtlich.");
            chkSummary = new ToggleSwitch("Nur Zusammenfassung (/NFL /NDL)", "Keine Liste der Dateien – für sehr viele Dateien. Ohne Liste keine Prüfung möglich.");
            var btnLog = new FlatButton("Durchsuchen …", ButtonKind.Secondary, 110);
            btnLog.Click += (s, e) => BrowseLogFile();
            cbReport = NewCombo(ReportItems);
            btnReportDir = new FlatButton("Ordner …", ButtonKind.Secondary, 110);
            btnReportDir.Click += (s, e) => BrowseReportDir();
            var p4 = NewGrid(3, 1);
            AddRow(p4, NewLabel("Protokolldatei"), new FieldBox(tbLog), btnLog);
            AddRow(p4, NewLabel("Bericht"), cbReport, btnReportDir);
            AddRow(p4, chkLogAppend);
            AddRow(p4, chkNP);
            AddRow(p4, chkSummary);
            AddRow(p4, NewLabel("Weitere Parameter"), new FieldBox(tbExtra));
            AddRow(p4, null, NewInfo("Werden unverändert an robocopy übergeben, z. B. /XA:H (versteckte Dateien auslassen)"));

            var pages = new Control[] { p1, p2, p3n, p3, p5, p4 };
            // Höhe = die gerade gezeigte Seite (AutoSize): nichts abgeschnitten, kein Leerraum unter kurzen Seiten.
            // Zieht der Nutzer die Kachel an der Unterkante flacher, gilt seine Höhe und die Seite rollt – höher als der Inhalt wird sie nie.
            tileHeights.Clear();
            foreach (var part in (prefs.TileHeights ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split(':');
                if (kv.Length == 2 && int.TryParse(kv[1], out int hv) && hv > 0) tileHeights[kv[0].Trim()] = hv;
            }
            var pageHost = new Panel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Card, Margin = new Padding(0, Px(10), 0, 0) };
            foreach (var p in pages) { p.Visible = false; pageHost.Controls.Add(p); }
            int optHeight = tileHeights.TryGetValue("opt", out int oh) ? Px(oh) : 0;
            int fitW = -1;
            Card cardOpt = null;
            Action fitPage = () =>
            {
                // so hoch ist die gezeigte Seite wirklich (Unterkante des letzten Elements, nicht die Wunschgröße des Rasters)
                int natural = TileFit.Extent(pages[optPage]);
                if (optHeight > 0 && optHeight < natural)
                {
                    if (pageHost.AutoSize) pageHost.AutoSize = false;
                    pageHost.MaximumSize = Size.Empty;
                    pageHost.AutoScroll = true;
                    if (pageHost.Height != optHeight) pageHost.Height = optHeight;
                }
                else
                {
                    pageHost.AutoScroll = false;
                    if (!pageHost.AutoSize) pageHost.AutoSize = true;
                }
                cardOpt?.RequestFit();
            };
            // schmale Spalte: Schalter- und Hinweistexte brechen um, Zeilen mit mehreren Feldern laufen in die nächste Zeile,
            // nichts ragt rechts hinaus (Auswahlfelder passt das Raster selbst an)
            Action fitOptions = () =>
            {
                int W = pageHost.ClientSize.Width - Px(4);
                if (W < Px(120)) return;
                int offset(Control c) { int x = 0; for (var k = c; k != null && k != pageHost; k = k.Parent) x += k.Left; return Math.Max(0, x); }
                void walk(Control parent)
                {
                    foreach (Control c in parent.Controls)
                    {
                        int room = Math.Max(Px(120), W - offset(c) - c.Margin.Right);
                        if (c is ToggleSwitch t) t.MaxWidth = room;
                        else if (c is Segmented sg) sg.MaxWidth = room;
                        else if (c is FlowLayoutPanel f)
                        {
                            if (!f.WrapContents) f.WrapContents = true;
                            if (f.MaximumSize.Width != room) f.MaximumSize = new Size(room, 0);
                            walk(f);
                        }
                        else if (c is TableLayoutPanel) walk(c);
                    }
                }
                pageHost.SuspendLayout();
                for (int pass = 0; pass < 2; pass++) foreach (var p in pages) walk(p);   // zweiter Durchgang: Spalten haben sich gesetzt
                pageHost.ResumeLayout(true);
            };
            Load += (s, e) => { fitOptions(); fitPage(); };
            pageHost.Resize += (s, e) => { if (pageHost.ClientSize.Width != fitW) { fitW = pageHost.ClientSize.Width; fitOptions(); fitPage(); } };
            var nav = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Theme.Card, Margin = new Padding(0), Dock = DockStyle.Top };
            string[] navNames = { "Zeitstempel", "Kopieren", "Tempo", "Filter", "Sicherheit", "Protokoll" };
            for (int i = 0; i < navNames.Length; i++)
            {
                var pill = new NavPill(navNames[i]);
                var page = pages[i];
                int pageIndex = i;
                pill.CheckedChanged += (s, e) => { if (((RadioButton)s).Checked) { optPage = pageIndex; foreach (var p in pages) p.Visible = p == page; fitPage(); } };
                nav.Controls.Add(pill);
                if (i == 0) pill.Checked = true;
            }
            var sep = new Panel { Height = 1, Dock = DockStyle.Top, BackColor = Theme.Border, Margin = new Padding(0, Px(10), 0, 0) };
            var gOpt = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Card, Margin = new Padding(0) };
            gOpt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++) gOpt.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            gOpt.Controls.Add(nav, 0, 0);
            gOpt.Controls.Add(sep, 0, 1);
            gOpt.Controls.Add(pageHost, 0, 2);
            cardOpt = NewCard("Optionen", gOpt);
            AddHelp(cardOpt, () => "opt" + optPage);       // erklärt die gerade gezeigte Seite

            // --- Befehlsvorschau ----------------------------------------------------------------
            tbCommand = new TextBox
            {
                Multiline = true, AutoSize = false, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None, ForeColor = Theme.Mint, Font = new Font("Consolas", 9.5f)
            };
            var code = new CodePanel(prefs.SlimScroll ? (Control)new SlimBox(tbCommand, true) : tbCommand, Theme.Dark) { Height = Px(64), Dock = DockStyle.Fill, Margin = new Padding(0, 0, Px(8), 0) };
            var btnCopyCmd = new FlatButton("Kopieren", ButtonKind.Secondary, 96);
            btnCopyCmd.Anchor = AnchorStyles.Top;
            btnCopyCmd.Click += (s, e) => CopyCommand();
            var gCmd = NewGrid(2, 0);
            AddRow(gCmd, code, btnCopyCmd);
            var cardCmd = NewCard("Robocopy-Befehl", gCmd);
            AddHelp(cardCmd, "cmd");

            // --- Aktionen -------------------------------------------------------------------------
            btnStart = new FlatButton("▶  Starten", ButtonKind.Primary, 104, 44);
            btnTest = new FlatButton("Testlauf", ButtonKind.Secondary, 80, 44);
            btnPreview = new FlatButton("Vorschau", ButtonKind.Secondary, 84, 44);
            btnPause = new FlatButton("❚❚  Pause", ButtonKind.Secondary, 92, 44);
            btnStop = new FlatButton("■  Stoppen", ButtonKind.Danger, 88, 44);
            btnPreview.Click += (s, e) => ShowPreview();
            tip.SetToolTip(btnPreview, "Vorschau (Umschalt+F6): Liste in einem eigenen Fenster – was neu ist, sich ändert oder gelöscht würde. Verändert nichts.");
            btnStart.Click += (s, e) => StartRun(false);
            btnTest.Click += (s, e) => StartRun(true);
            btnPause.Click += (s, e) => TogglePause();
            btnStop.Click += (s, e) => StopRun();
            tip.SetToolTip(btnStart, "Starten (F5): führt den gewählten Modus jetzt wirklich aus – kopiert, verschiebt oder synchronisiert von Quelle nach Ziel.");
            tip.SetToolTip(btnTest, "Testlauf (F6): spielt den Lauf nur durch und zeigt in der Ausgabe, was kopiert oder gelöscht würde. Verändert nichts (/L).");
            tip.SetToolTip(btnPause, "Kopieren anhalten und später fortsetzen (F8)");
            tip.SetToolTip(btnStop, "Stoppen (Umschalt+F5)");
            var actions = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Theme.Card, Margin = new Padding(0) };
            actions.Controls.AddRange(new Control[] { btnStart, btnTest, btnPreview, btnPause, btnStop });
            runPanel = new RunPanel { Dock = DockStyle.Fill };

            // --- Ausgabe ---------------------------------------------------------------------------
            tbOutput = new RichTextBox
            {
                ReadOnly = true, ScrollBars = RichTextBoxScrollBars.Both, WordWrap = prefs.WrapOutput, HideSelection = false, DetectUrls = false,
                BorderStyle = BorderStyle.None, ForeColor = Theme.ConsoleText, BackColor = Theme.DarkDeep, Font = new Font("Consolas", 9.5f),
                ShortcutsEnabled = true
            };
            Theme.DarkScroll(tbOutput);
            console = new CodePanel(prefs.SlimScroll ? (Control)new SlimBox(tbOutput, true) : tbOutput, Theme.DarkDeep);
            cardOut = NewCard("Ausgabe", console, true);
            AddHelp(cardOut, "out");
            outFilter = new Segmented(8.75f, "Übersicht", "Alle", "Nur Fehler & Warnungen");
            outView = lastView = prefs.OutputView == "Alle" ? 1 : 0;
            outFilter.Selected = outView;
            outFilter.SelectedChanged += (s, e) => SetOutView(outFilter.Selected);
            outFilter.ReserveCount(2, "999");
            cardOut.Controls.Add(outFilter);
            // „Leeren“ neben dem Filter: leert nur die Anzeige – Protokolldateien und Berichte bleiben erhalten
            var btnClearOut = new FlatButton("Leeren", ButtonKind.Ghost, 72, 30);
            btnClearOut.Click += (s, e) => { ClearOutput(); SetStatus("Ausgabe geleert – Protokolldateien und Berichte bleiben erhalten."); };
            tip.SetToolTip(btnClearOut, "Ausgabe leeren: leert nur die Anzeige in diesem Fenster. Protokolldateien und Berichte bleiben erhalten.");
            cardOut.Controls.Add(btnClearOut);
            var outMenu = new ContextMenuStrip();
            outMenu.Items.Add(L.T("Ausgabe leeren"), null, (s, e) => btnClearOut.PerformClick());
            tbOutput.ContextMenuStrip = outMenu;
            placeFilter = () =>
            {
                var host = outFilter.Parent;
                if (host == null) return;
                if (btnClearOut.Parent != host) host.Controls.Add(btnClearOut);
                int gapC = Px(8);
                if (host != cardOut)
                {
                    outFilter.Location = new Point(host.ClientSize.Width - outFilter.Width - Px(14), Px(10));
                    btnClearOut.Location = new Point(outFilter.Left - gapC - btnClearOut.Width, Px(10));
                    return;
                }
                // rechts neben dem Titel, links von ⠿ und ✕; reicht der Platz nicht, in eine eigene Zeile unter den Titel
                int right = cardOut.ClientSize.Width - Px(14) - (cardOut.Editable ? Px(50) : 0);
                int left = cardOut.TitleRight + Px(40);
                bool below = right - outFilter.Width - gapC - btnClearOut.Width < left;
                int padTop = below ? Px(42) + outFilter.Height + Px(6) : Px(42);
                if (cardOut.Padding.Top != padTop) cardOut.Padding = new Padding(cardOut.Padding.Left, padTop, cardOut.Padding.Right, cardOut.Padding.Bottom);
                outFilter.Location = below ? new Point(Px(16), Px(40)) : new Point(right - outFilter.Width, Px(8));
                btnClearOut.Location = below ? new Point(right - btnClearOut.Width, Px(8)) : new Point(outFilter.Left - gapC - btnClearOut.Width, Px(8));
            };
            cardOut.Resize += (s, e) => placeFilter();
            cardOut.EditableChanged += () => placeFilter();
            outFilter.Resize += (s, e) => placeFilter();
            tip.SetToolTip(outFilter, "Ausgabe filtern – auch mit F9");

            // --- Spalten ------------------------------------------------------------------------------
            // Kacheln: frei anordenbar (an der Titelzeile ziehen); Start-Leiste und Status wandern gemeinsam
            // Steuerung und Fortschritt sind eigene Bausteine (ab 2.1): einzeln verschieben, ausblenden, Fortschritt in der Höhe ziehen
            var cardActions = NewCard(null, actions);
            runPanel.PlotHeight = prefs.ProgressPlot;
            runHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, Px(12)), Height = runPanel.WantedHeight };
            runPanel.Margin = new Padding(0);
            runHost.Controls.Add(runPanel);
            runPanel.WantedHeightChanged += () => runHost.Height = runPanel.WantedHeight;
            tiles = new TileLayout(this, prefs.Columns) { Locked = prefs.LockLayout };
            tiles.Add("paths", cardPaths, cardPaths, Px(40));
            tiles.Add("mode", cardMode, cardMode, Px(40));
            tiles.Add("opt", cardOpt, cardOpt, Px(40));
            tiles.Add("cmd", cardCmd, cardCmd, Px(40));
            tiles.Add("actions", cardActions, cardActions, Px(400));
            tiles.Add("run", runHost, runPanel, Px(32));
            tiles.Add("out", cardOut, cardOut, Px(40));
            // Größe ziehen: Unterkante = Höhe, Rand zur Nachbarspalte = Breite der Spalte, Ecke = beides.
            // Quelle/Ziel, Modus und Steuerung sind immer genau so hoch wie ihr Inhalt (kein Leerraum) – dort nur die Breite.
            int logical(int px) => (int)Math.Round(px / Theme.Scale);
            void plain(string id, Card card)
            {
                tileHeights.Remove(id);
                card.BottomGrip = false;
                tiles.EnableResize(id, card, () => card.Height, v => { }, null, false);
            }
            plain("paths", cardPaths);
            plain("mode", cardMode);
            plain("actions", cardActions);
            tiles.EnableResize("opt", cardOpt, () => pageHost.Height,
                v =>
                {
                    // flacher ziehen: die Seite rollt; bis zum Inhalt oder darüber: wieder automatisch, ohne Leerraum
                    if (v >= TileFit.Extent(pages[optPage])) { optHeight = 0; tileHeights.Remove("opt"); }
                    else { optHeight = Math.Max(Px(60), v); tileHeights["opt"] = logical(optHeight); }
                    fitPage();
                },
                () => { optHeight = 0; tileHeights.Remove("opt"); fitPage(); });
            Action<int> setCmd = v => { v = Math.Max(Px(40), v); code.MinimumSize = new Size(0, v); code.Height = v; };
            if (tileHeights.TryGetValue("cmd", out int ch)) setCmd(Px(ch));
            tiles.EnableResize("cmd", cardCmd, () => code.Height,
                v => { setCmd(v); tileHeights["cmd"] = logical(Math.Max(Px(40), v)); },
                () => { code.MinimumSize = Size.Empty; code.Height = Px(64); tileHeights.Remove("cmd"); });
            tiles.EnableResize("run", runPanel, () => runHost.Height,
                v => runPanel.PlotHeight = logical(v) - 206,
                () => runPanel.PlotHeight = RunPanel.PlotNormal);
            tiles.EnableResize("out", cardOut, () => cardOut.Height, v => { }, null);   // füllt den Rest der Spalte: nur die Breite
            tiles.HeightChanged += id =>
            {
                prefs.ProgressPlot = runPanel.PlotHeight;
                prefs.TileHeights = string.Join(",", tileHeights.Select(kv => kv.Key + ":" + kv.Value));
                SavePrefs();
            };
            tiles.SplitDrag += (gap, x) => SetSplitAt(gap, x);
            tiles.SplitDragEnd += SaveColumnPercents;
            tiles.Changed += () => { prefs.Layout = tiles.Serialize(); SavePrefs(); };
            tiles.DetachRequested += p => DetachOutput(p);
            tiles.HiddenChanged += id =>
            {
                prefs.HiddenTiles = tiles.HiddenIds; SavePrefs(); UpdateViewMenu();
                SetStatus(string.Format(L.T("„{0}“ ausgeblendet – zurückholen unter Ansicht › Bausteine."), L.T(TileLayout.Hideable.First(h => h.id == id).name)));
            };
            tiles.Load(prefs.Layout, prefs.HiddenTiles);

            var root = rootTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = tiles.Columns, RowCount = 1, BackColor = Theme.Surface, Padding = new Padding(Px(14), Px(14), Px(14), Px(4)) };
            foreach (int w in ColumnPercents()) root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, w));
            InitColumnSplit(root);
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int i = 0; i < tiles.Columns; i++)
                root.Controls.Add(prefs.SlimScroll ? new SlimHost(tiles.Hosts[i]) : tiles.Hosts[i], i, 0);

            // --- Statusleiste ------------------------------------------------------------------------
            statusBar = new StatusBar($"Highlight PC  ·  Copy&Sync {AppVer}" + (AppPaths.Portable ? "  ·  Portable" : "")
                + (ShowsAdmin ? "  ·  " + L.T("Administrator") : ""));

            // --- Menü -------------------------------------------------------------------------------------
            var menu = new MenuStrip { Renderer = new HpcMenuRenderer(), BackColor = Theme.Card, Font = Theme.Regular(9.75f), Padding = new Padding(Px(10), Px(3), 0, Px(3)) };
            var mFile = new ToolStripMenuItem("&Datei");
            menu.Items.Add(mFile);
            var miLoad = AddMenu(mFile.DropDownItems, "Profil &laden …", OpenProfile, Keys.Control | Keys.O);
            AddMenu(mFile.DropDownItems, "Profil &speichern unter …", SaveProfile, Keys.Control | Keys.S);
            mFile.DropDownItems.Add(new ToolStripSeparator());
            var miPaste = AddMenu(mFile.DropDownItems, "Robocopy-Befehl &einfügen …", PasteCommand, Keys.Control | Keys.Shift | Keys.V);
            AddMenu(mFile.DropDownItems, "Als PowerShell-Skript e&xportieren …", ExportScript, Keys.Control | Keys.E);
            mFile.DropDownItems.Add(new ToolStripSeparator());
            miReport = AddMenu(mFile.DropDownItems, "&Bericht erstellen (PDF/HTML) …", ShowReportDialog, Keys.Control | Keys.B);
            miReport.Enabled = false;
            mFile.DropDownItems.Add(new ToolStripSeparator());
            miAdmin = AddMenu(mFile.DropDownItems, "Als &Administrator neu starten", () => RestartAsAdmin(null));
            if (Robo.IsAdmin()) { miAdmin.Text = L.T("Läuft als Administrator"); miAdmin.Enabled = false; }
            var miReset = AddMenu(mFile.DropDownItems, "Einstellungen &zurücksetzen", ResetSettings);
            mFile.DropDownItems.Add(new ToolStripSeparator());
            var miExit = AddMenu(mFile.DropDownItems, "&Beenden", Close);
            miExit.ShortcutKeyDisplayString = "Alt+F4";

            var mRun = new ToolStripMenuItem("&Ausführen");
            menu.Items.Add(mRun);
            var miTest = AddMenu(mRun.DropDownItems, "&Testlauf (nur anzeigen, nichts ändern)", () => StartRun(true), Keys.F6);
            var miStart = AddMenu(mRun.DropDownItems, "&Starten", () => StartRun(false), Keys.F5);
            var miPreview = AddMenu(mRun.DropDownItems, "&Vorschau der Änderungen …", ShowPreview, Keys.Shift | Keys.F6);
            miPause = AddMenu(mRun.DropDownItems, "&Pause / Fortsetzen", TogglePause, Keys.F8);
            var miStop = AddMenu(mRun.DropDownItems, "St&oppen", StopRun, Keys.Shift | Keys.F5);
            mRun.DropDownItems.Add(new ToolStripSeparator());
            var miQueue = AddMenu(mRun.DropDownItems, "&Warteschlange …", ShowQueue, Keys.Control | Keys.W);
            var miPlan = AddMenu(mRun.DropDownItems, "Aufgabe &planen …", () => PlanAndShow(null, false), Keys.Control | Keys.P);
            AddMenu(mRun.DropDownItems, "&Geplante Aufgaben …", ShowTasks, Keys.Control | Keys.G);
            miWatch = AddMenu(mRun.DropDownItems, "Ordner ü&berwachen – bei Änderungen starten", ToggleWatch);

            var mExtra = new ToolStripMenuItem("&Extras");
            menu.Items.Add(mExtra);
            var miCompare = AddMenu(mExtra.DropDownItems, "&Zeitstempel vergleichen (Quelle ↔ Ziel)", CompareTimestamps, Keys.F7);
            miFailures = AddMenu(mExtra.DropDownItems, "Fehler&liste …", () => ShowFailures(), Keys.Control | Keys.L);
            miFailures.Enabled = false;
            var miLogin = AddMenu(mExtra.DropDownItems, "Mit Netzwerkfreigabe &verbinden …", ConnectShareManually);
            AddMenu(mExtra.DropDownItems, "Anmelde&profile für Netzlaufwerke …", ShowNetProfiles);
            if (Robo.IsAdmin() || NetShare.TestMode)
                AddMenu(mExtra.DropDownItems, "&Netzlaufwerke einbinden", () => { _ = ConnectNetDrives(null, true); });
            AddMenu(mExtra.DropDownItems, "&Cloud-Status der Zielordner bereinigen …", RepairCloudState);
            mExtra.DropDownItems.Add(new ToolStripSeparator());
            var miSwap = AddMenu(mExtra.DropDownItems, "Quelle und Ziel &tauschen", SwapPaths);
            AddMenu(mExtra.DropDownItems, "Robocopy-&Befehl kopieren", CopyCommand);
            mExtra.DropDownItems.Add(new ToolStripSeparator());
            AddMenu(mExtra.DropDownItems, "Ausgabe &speichern …", SaveOutput);
            miProblemsOnly = AddMenu(mExtra.DropDownItems, "Nur &Fehler und Warnungen anzeigen", () => outFilter.Selected = problemsOnly ? lastView : 2, Keys.F9);
            AddMenu(mExtra.DropDownItems, "Ausgabe &leeren", ClearOutput);
            AddMenu(mExtra.DropDownItems, "&Protokolle öffnen", OpenLogFolder);
            AddMenu(mExtra.DropDownItems, "&Berichte öffnen", OpenReportFolder);
            mExtra.DropDownItems.Add(new ToolStripSeparator());
            miShellMenu = AddMenu(mExtra.DropDownItems, "Im Explorer-&Kontextmenü anzeigen", ToggleShellMenu);
            AddMenu(mExtra.DropDownItems, "&Einstellungen …", ShowSettings, Keys.Control | Keys.Oemcomma).ShortcutKeyDisplayString = L.T("Strg+,");

            var mView = new ToolStripMenuItem("&Ansicht");
            menu.Items.Add(mView);
            miFloat = AddMenu(mView.DropDownItems, "Ausgabe als eigenes &Fenster", ToggleFloat, Keys.F11);
            mView.DropDownItems.Add(new ToolStripSeparator());
            miDark = AddMenu(mView.DropDownItems, "&Dunkelmodus", ToggleDark, Keys.Control | Keys.D);
            miDark.Checked = Theme.IsDark;
            miLock = AddMenu(mView.DropDownItems, "Kacheln &fixieren", ToggleLock);
            miLock.Checked = prefs.LockLayout;
            BuildViewMenu(mView);

            var mHelp = new ToolStripMenuItem("&Hilfe");
            menu.Items.Add(mHelp);
            AddMenu(mHelp.DropDownItems, "&Hilfe öffnen", () => OpenHelp(null), Keys.F1);
            AddMenu(mHelp.DropDownItems, "&Erste Schritte", () => OpenHelp("erste-schritte"));
            mHelp.DropDownItems.Add(new ToolStripSeparator());
            AddMenu(mHelp.DropDownItems, "&Zeitstempel und Netzlaufwerke – Hinweise", ShowTimestampHelp);
            AddMenu(mHelp.DropDownItems, "Robocopy-&Exitcodes", ShowExitCodeHelp);
            AddMenu(mHelp.DropDownItems, "&Befehlszeile und Aufgabenplanung", ShowCliHelp);
            mHelp.DropDownItems.Add(new ToolStripSeparator());
            AddMenu(mHelp.DropDownItems, "Nach neuer &Version suchen", () => { _ = CheckForUpdate(true); });
            AddMenu(mHelp.DropDownItems, "&Diagnoseprotokoll öffnen", OpenDiagnostics);
            AddMenu(mHelp.DropDownItems, "&Über …", ShowAbout);

            HpcMenuRenderer.Style(menu);

            // Andock-Reihenfolge: Fill zuerst, dann Ränder (zuletzt hinzugefügt = ganz außen)
            Controls.Add(root);
            Controls.Add(statusBar);
            Controls.Add(menu);
            Controls.Add(header);
            InitHeaderProgress();
            MainMenuStrip = menu;

            lockable = new Control[] { cardPaths, cardMode, cardOpt };
            idleOnly = new ToolStripItem[] { miTest, miStart, miPreview, miCompare, miLoad, miReset, miSwap, miPaste, miQueue, miPlan, miLogin, miAdmin };
            busyOnly = new ToolStripItem[] { miStop };

            // --- Ereignisse ----------------------------------------------------------------------------
            foreach (var t in new[] { tbSource, tbDest, tbFilter, tbExclFiles, tbExclDirs, tbLog, tbExtra, tbRhFrom, tbRhTo, tbVersionDir })
                t.TextChanged += (s, e) => UpdatePreview();
            foreach (var c in new[] { chkDirTimes, chkFixDirTimes, chkFFT, chkDST, chkZ, chkXO, chkXJ, chkLogAppend, chkNP, chkSummary, chkCompress, chkRunHours, chkPreScan, chkVersions, chkBackup, chkUnbuffered, chkGuard, chkTwoWayDel, chkShadow })
                c.CheckedChanged += (s, e) => UpdatePreview();
            foreach (var r in new[] { rbCopy, rbMove, rbMirror, rbTwoWay })
                r.CheckedChanged += (s, e) => UpdatePreview();
            foreach (var n in new[] { numThreads, numRetries, numWait, numIpg, numRate, numMaxAge, numMinAge, numMaxSize, numMinSize, numVersionDays, numGuard })
                n.ValueChanged += (s, e) => UpdatePreview();
            cbPriority.SelectedIndexChanged += (s, e) => UpdatePreview();
            segSpeed.SelectedChanged += (s, e) =>
            {
                if (loading || syncingSpeed || segSpeed.Selected >= SpeedPresets.Length) return;
                var preset = SpeedPresets[segSpeed.Selected];
                syncingSpeed = true;
                try { numThreads.Value = preset.Threads; cbPriority.SelectedIndex = IndexOf(PriorityItems, preset.Priority); }
                finally { syncingSpeed = false; }
                UpdatePreview();
            };
            cbCopyFlags.SelectedIndexChanged += (s, e) => UpdatePreview();
            cbSubdirs.SelectedIndexChanged += (s, e) => UpdatePreview();
            cbVerify.SelectedIndexChanged += (s, e) => UpdatePreview();
            cbAfterRun.SelectedIndexChanged += (s, e) => UpdatePreview();
            cbReport.SelectedIndexChanged += (s, e) => UpdatePreview();
        }

        // =====================================================================
        //  Anzeige-Zustand
        // =====================================================================
        private void UpdatePreview()
        {
            if (loading) return;
            try
            {
                var s = ReadUi();
                if (s.Source.Length == 0) s.Source = "<Quelle>";
                if (s.Destination.Length == 0) s.Destination = "<Ziel>";
                tbCommand.Text = "robocopy " + Robo.FormatArgs(Robo.BuildArgs(s, false)) + (s.TwoWay ? L.T("     ↔  danach in Gegenrichtung") : "");
            }
            catch (Exception ex) { tbCommand.Text = L.T("(Befehl kann nicht erzeugt werden: " + ex.Message + ")"); }
            cbSubdirs.Enabled = !rbMirror.Checked && !rbTwoWay.Checked;
            UpdatePreviewHint();
            chkXO.Enabled = !rbTwoWay.Checked;
            chkTwoWayDel.Enabled = rbTwoWay.Checked;
            chkShadow.Enabled = !rbMove.Checked && !rbTwoWay.Checked;
            numGuard.Enabled = chkGuard.Checked;
            chkFixDirTimes.Enabled = chkDirTimes.Checked;
            tbVersionDir.Enabled = numVersionDays.Enabled = chkVersions.Checked;
            chkLogAppend.Enabled = tbLog.Text.Trim().Length > 0;
            numThreads.Enabled = numIpg.Value == 0 && numRate.Value == 0;
            numIpg.Enabled = numRate.Value == 0;
            tbRhFrom.Parent.Enabled = tbRhTo.Parent.Enabled = chkRunHours.Checked;
            SyncSpeed();
            cbVerify.Enabled = !rbMove.Checked && !chkSummary.Checked;
            chkPreScan.Enabled = !chkSummary.Checked;
        }

        private bool syncingSpeed;

        /// <summary>Zeigt, welche Tempo-Voreinstellung zu Threads und Priorität passt, und was sie bedeutet.</summary>
        private void SyncSpeed()
        {
            if (segSpeed == null || syncingSpeed) return;
            string prio = PriorityItems[Math.Max(0, cbPriority.SelectedIndex)].Key;
            int threads = (int)numThreads.Value;
            int idx = Array.FindIndex(SpeedPresets, x => x.Threads == threads && x.Priority == prio);
            syncingSpeed = true;
            try { segSpeed.Selected = idx >= 0 ? idx : SpeedPresets.Length; }
            finally { syncingSpeed = false; }
            bool limit = numRate.Value > 0 || numIpg.Value > 0;
            lblSpeed.Text = limit ? L.T("1 Thread") : "";
        }

        private static bool IsProblem(LineKind k) => k == LineKind.Error || k == LineKind.Warn;

        /// <summary>Im Filter „Nur Fehler &amp; Warnungen“ sichtbar: Probleme und die Kopfzeile jedes Laufs (zur Orientierung).</summary>
        private bool ShowsLine(LineKind k, string text)
        {
            if (outView == 1 || IsProblem(k) || k == LineKind.Header) return true;
            if (outView == 2) return false;
            // Übersicht: eigene Meldungen (>>> …, Tipps, Folgezeilen) – ohne die Zeilen von robocopy
            return k == LineKind.Info || (k == LineKind.Ok && text.TrimStart().StartsWith(">>>"));
        }

        private void FlushOutput()
        {
            if (busy) UpdateRunPanel();
            if (outQueue.IsEmpty) return;
            var add = new List<(LineKind kind, string text)>();
            int n = 0;
            LineKind prev = outLines.Count > 0 ? outLines[outLines.Count - 1].kind : LineKind.Normal;
            while (n < 5000 && outQueue.TryDequeue(out string line))
            {
                var k = classifier.Classify(line);
                if (line.Trim().Length == 0) k = prev;          // Leerzeilen gehören zum Block davor
                prev = k;
                add.Add((k, line));
                if (IsProblem(k)) problemCount++;
                if (k == LineKind.Error) hasErrors = true;
                n++;
            }
            outLines.AddRange(add);
            UpdateFilterCount();

            if (outLines.Count > 250_000)                       // sehr lange Läufe: ältere Hälfte verwerfen
            {
                outLines.RemoveRange(0, 125_000);
                outDropped += 125_000 - 1;
                outLines.Insert(0, (LineKind.Dim, "[… ältere Ausgabe wurde gekürzt – vollständig im Protokoll bzw. in der robocopy-Logdatei …]"));
                problemCount = outLines.Count(l => IsProblem(l.kind));
                hasErrors = outLines.Any(l => l.kind == LineKind.Error);
                RebuildOutput();
                return;
            }
            if (problemsOnly && placeholderShown && add.Any(l => IsProblem(l.kind))) { RebuildOutput(); return; }
            AppendOutput(outView != 1 ? Filtered(add) : add);
        }

        private IEnumerable<(LineKind kind, string text)> Filtered(IEnumerable<(LineKind kind, string text)> lines)
        {
            foreach (var l in lines)
            {
                if (!ShowsLine(l.kind, l.text) || l.text.Trim().Length == 0) continue;
                if (l.kind == LineKind.Header) yield return (LineKind.Normal, "");   // Abstand vor jedem Lauf
                yield return l;
            }
        }

        private void AppendOutput(IEnumerable<(LineKind kind, string text)> lines)
        {
            // Zeilen gleicher Farbe zusammenfassen – ein Einfügen je Farbblock
            var runs = new List<(LineKind kind, string text)>();
            var sb = new StringBuilder();
            LineKind cur = LineKind.Normal;
            foreach (var (k, text) in lines)
            {
                var kk = text.Trim().Length == 0 ? cur : k;
                if (kk != cur && sb.Length > 0) { runs.Add((cur, sb.ToString())); sb.Clear(); }
                cur = kk;
                sb.Append(Shown(kk, text)).Append('\n');
            }
            if (sb.Length > 0) runs.Add((cur, sb.ToString()));
            if (runs.Count == 0) return;

            // umbrochene Zeilen eingerückt fortsetzen (unter dem Text nach „>>> “)
            int hang = tbOutput.WordWrap ? TextRenderer.MeasureText("0000", tbOutput.Font, Size.Empty, TextFormatFlags.NoPadding).Width : 0;
            SetRedraw(tbOutput, false);
            try
            {
                foreach (var r in runs)
                {
                    tbOutput.Select(tbOutput.TextLength, 0);
                    if (hang > 0) try { tbOutput.SelectionHangingIndent = hang; } catch { hang = 0; }
                    tbOutput.SelectionColor = Theme.ConsoleColor(r.kind);
                    tbOutput.SelectedText = r.text;
                }
            }
            finally { SetRedraw(tbOutput, true); }
            tbOutput.Select(tbOutput.TextLength, 0);
            tbOutput.ScrollToCaret();
        }

        private void RebuildOutput()
        {
            SetRedraw(tbOutput, false);
            try { tbOutput.Clear(); } finally { SetRedraw(tbOutput, true); }
            placeholderShown = false;
            if (outView == 1)
            {
                if (outLines.Count <= OutBoxTail) { AppendOutput(outLines); return; }
                AppendOutput(new[] { (LineKind.Dim, "[… ältere Zeilen sind hier ausgeblendet – „Ausgabe speichern“ enthält sie …]") }
                             .Concat(outLines.Skip(outLines.Count - OutBoxTail)));
                return;
            }
            if (problemsOnly && problemCount == 0)
            {
                placeholderShown = true;
                AppendOutput(new[] { (LineKind.Ok, "Keine Fehler oder Warnungen – alles in Ordnung."),
                                     (LineKind.Dim, "„Alle“ (F9) zeigt die vollständige Ausgabe.") });
                return;
            }
            AppendOutput(Filtered(outLines).SkipWhile(l => l.text.Length == 0));
        }

        private void SetOutView(int view)
        {
            FlushOutput();
            outView = view;
            if (view != 2) lastView = view;
            if (outFilter.Selected != view) outFilter.Selected = view;
            if (miProblemsOnly != null) miProblemsOnly.Checked = view == 2;
            RebuildOutput();
        }

        private void ShowSettings() => ShowSettings(SettingsDialog.Page.General);

        private void ShowSettings(SettingsDialog.Page page)
        {
            using var dlg = new SettingsDialog(prefs, page);
            // Bausteine sofort ein- und ausblenden, noch während das Fenster offen ist; „Abbrechen“ stellt den alten Stand wieder her
            dlg.DashboardChanged += () => PreviewDashboard(dlg.HiddenTilesNow, dlg.HeaderProgressNow);
            if (dlg.ShowDialog(this) != DialogResult.OK) { ApplyDashboardPrefs(); return; }
            dlg.Apply();
            SavePrefs();
            if (tbOutput.WordWrap != prefs.WrapOutput) { tbOutput.WordWrap = prefs.WrapOutput; RebuildOutput(); }
            tiles.Locked = prefs.LockLayout; miLock.Checked = prefs.LockLayout;
            ApplyDashboardPrefs();
            if (dlg.ResetLayout) ResetDashboard();
            SetStatus("Einstellungen gespeichert.", Theme.Success);
            // Sprache, Design, Hell/Dunkel: Fenster neu aufbauen
            if (prefs.Language != L.Code || prefs.Design != Theme.Design || prefs.Dark != Theme.IsDark || dlg.NeedsRebuild) RebuildUi();
        }

        /// <summary>Text einer Ausgabezeile in der gewählten Sprache (die Einstufung bleibt am deutschen Original).</summary>
        private static string Shown(LineKind k, string text) =>
            L.Active && (k == LineKind.Info || k == LineKind.Ok || k == LineKind.Warn || k == LineKind.Error || k == LineKind.Header) ? L.T(text) : text;

        private void SavePrefs()
        {
            try { prefs.Save(); }
            catch (Exception ex) { Msg("Die Einstellungen konnten nicht gespeichert werden:\n" + ex.Message, MessageBoxIcon.Warning); }
        }

        // =====================================================================
        //  Ansicht: Design, Anordnung, abgekoppelte Ausgabe (neu in 1.7)
        // =====================================================================
        /// <summary>Fenster mit denselben Einstellungen und derselben Ausgabe neu aufbauen.</summary>
        private bool RebuildUi()
        {
            if (busy || queueRunning)
            {
                Msg("Das geht erst, wenn der laufende Vorgang beendet ist.", MessageBoxIcon.Information);
                return false;
            }
            FlushOutput();
            carryOutput = outLines.Select(l => l.text).ToList();
            carryState = WindowState;
            carryBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            RestartUi = true;
            Close();
            return true;
        }

        private void ToggleDark()
        {
            prefs.Dark = !Theme.IsDark;
            SavePrefs();
            if (!RebuildUi()) { prefs.Dark = Theme.IsDark; SavePrefs(); }
        }

        private void ToggleLock()
        {
            prefs.LockLayout = tiles.Locked = !tiles.Locked;
            miLock.Checked = tiles.Locked;
            SavePrefs();
            SetStatus(tiles.Locked ? "Kacheln fixiert." : "Kacheln lassen sich an der Titelzeile verschieben.");
        }

        private void ToggleFloat()
        {
            if (outWin == null) DetachOutput(null); else DockOutput(null, false);
        }

        private static Rectangle ParseBounds(string s)
        {
            var p = (s ?? "").Split(',');
            return p.Length == 4 && p.All(x => int.TryParse(x, out _))
                ? new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3])) : Rectangle.Empty;
        }

        private void RememberFloat()
        {
            if (outWin == null || outWin.WindowState != FormWindowState.Normal) return;
            var b = outWin.Bounds;
            prefs.FloatBounds = $"{b.X},{b.Y},{b.Width},{b.Height}";
        }

        /// <summary>Ausgabe als eigenes Fenster. at: Bildschirmpunkt, an dem die Kachel losgelassen wurde.</summary>
        private void DetachOutput(Point? at)
        {
            if (outWin != null) { outWin.Activate(); return; }
            var w = new OutputWindow(AppName + " – " + L.T("Ausgabe"));
            var b = ParseBounds(prefs.FloatBounds);
            if (at.HasValue) b = new Rectangle(at.Value.X - Px(120), at.Value.Y - Px(16), b.IsEmpty ? w.Width : b.Width, b.IsEmpty ? w.Height : b.Height);
            if (b.IsEmpty || !Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(b)))
                b = new Rectangle(Right - Px(60), Top + Px(60), w.Width, w.Height);
            var area = Screen.FromRectangle(b).WorkingArea;
            b.Width = Math.Min(b.Width, area.Width); b.Height = Math.Min(b.Height, area.Height);
            b.X = Math.Max(area.Left, Math.Min(b.X, area.Right - b.Width));
            b.Y = Math.Max(area.Top, Math.Min(b.Y, area.Bottom - b.Height));
            w.Bounds = b;

            outWin = w;
            tiles.SetFloating(true);
            cardOut.Controls.Remove(console);
            cardOut.Controls.Remove(outFilter);
            w.Body.Controls.Add(console);
            w.Bar.Controls.Add(outFilter);
            w.Bar.Resize += (s, e) => placeFilter();
            w.DockButton.Click += (s, e) => DockOutput(null, false);
            w.KeyPreview = true;
            w.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F11) { e.Handled = true; DockOutput(null, false); }
                else if (e.KeyCode == Keys.F9) { e.Handled = true; outFilter.Selected = problemsOnly ? lastView : 2; }
            };
            w.Move += (s, e) => { if (outWin == w && MouseButtons == MouseButtons.Left) tiles.ShowMarker(Cursor.Position, TileLayout.FillId); };
            w.ResizeEnd += (s, e) =>
            {
                if (outWin != w) return;
                bool drop = tiles.MarkerVisible && tiles.CanDrop(Cursor.Position);
                tiles.HideMarker();
                if (drop) DockOutput(Cursor.Position, false); else { RememberFloat(); SavePrefs(); }
            };
            w.FormClosing += (s, e) => { if (outWin == w && !closingAll) DockOutput(null, true); };
            L.Apply(w);
            w.Show();
            placeFilter();
            miFloat.Checked = true;
            prefs.OutputFloating = true;
            SavePrefs();
            SetStatus("Ausgabe abgekoppelt – zum Andocken das Fenster auf eine Spalte ziehen oder F11.");
        }

        /// <summary>Ausgabe wieder ins Hauptfenster. at: Stelle, an der das Fenster losgelassen wurde (sonst alte Position).</summary>
        private void DockOutput(Point? at, bool fromClosing)
        {
            var w = outWin;
            if (w == null) return;
            RememberFloat();
            outWin = null;
            w.Body.Controls.Remove(console);
            w.Bar.Controls.Remove(outFilter);
            cardOut.Controls.Add(console);
            cardOut.Controls.Add(outFilter);
            if (at.HasValue && tiles.MoveTo(TileLayout.FillId, at.Value)) prefs.Layout = tiles.Serialize();
            tiles.SetFloating(false);
            placeFilter();
            miFloat.Checked = false;
            prefs.OutputFloating = false;
            SavePrefs();
            if (!fromClosing) BeginInvoke((Action)(() => w.Dispose()));
            SetStatus("Ausgabe angedockt.");
        }

        private void UpdateFilterCount()
        {
            if (outFilter == null) return;
            outFilter.SetCount(2, problemCount > 0 ? (problemCount > 999 ? "999+" : problemCount.ToString()) : "",
                               hasErrors ? Theme.Error : Theme.Warning);
            placeFilter?.Invoke();
        }

        private void ClearOutput()
        {
            FlushOutput();
            outLines.Clear();
            problemCount = 0; hasErrors = false;
            UpdateFilterCount();
            RebuildOutput();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        /// <summary>Neuzeichnen während des Einfügens aussetzen (verhindert Flackern bei vielen Farbblöcken).</summary>
        private static void SetRedraw(Control c, bool on)
        {
            if (!ProcessControl.IsWindows) return;
            try { SendMessage(c.Handle, 0x000B /* WM_SETREDRAW */, (IntPtr)(on ? 1 : 0), IntPtr.Zero); if (on) c.Invalidate(); } catch (Exception dx) { Diag.Ignored(dx); }
        }

        private void SetStatus(string text, Color? color = null) => statusBar.Set(text, color ?? Theme.Primary);

        private void SetBusy(bool value)
        {
            busy = value;
            foreach (var c in lockable) c.Enabled = !value;
            foreach (var i in idleOnly) i.Enabled = !value;
            foreach (var i in busyOnly) i.Enabled = value;
            if (Robo.IsAdmin()) miAdmin.Enabled = false;
            UpdateReportUi();
            btnTest.Enabled = btnStart.Enabled = btnPreview.Enabled = !value;
            btnStop.Enabled = value;
            if (value) { opStart = DateTime.Now; pausedTotal = TimeSpan.Zero; }
            if (!value) symPct = -1;
            UpdatePauseUi();
            UpdateSymbol();
            // Fokus nicht auf einem gesperrten Element lassen – sonst kommen Tastenkürzel nicht an
            var ac = ActiveControl;
            while (ac is ContainerControl cc && cc.ActiveControl != null) ac = cc.ActiveControl;
            if (ac == null || !ac.CanFocus || !ac.Enabled)
                (value ? (Control)btnStop : btnStart).Focus();
        }
    }
}
