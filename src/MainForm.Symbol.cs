using System;
using System.Drawing;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Fortschritt außerhalb des Fensters (ab 2.1): Prozent-Kachel als Symbol in Taskleiste
    //  oder Infobereich, Fortschrittsbalken auf der Taskleisten-Schaltfläche, Verhalten von
    //  Minimieren und Schließen.
    // =========================================================================
    public partial class MainForm
    {
        private Icon appIcon;                       // das normale Programmsymbol
        private readonly Timer symTimer = new Timer { Interval = 125 };
        private readonly IconSlot taskSlot = new IconSlot(), traySlot = new IconSlot();
        private NotifyIcon tray;
        private bool symShown;                      // Taskleisten-Symbol ist gerade die Kachel
        private bool exitRequested;                 // „Beenden“ aus dem Infobereich
        private readonly RateMeter rateMeter = new RateMeter();
        private double peakRate, symRate;
        private double symPct = -1;                 // Fortschritt für Symbol und Taskleiste (-1 = unbestimmt)
        private string runColorMode = "Copy";

        private Icon AppIcon => appIcon ?? Icon;

        private void InitSymbol()
        {
            appIcon = Icon;
            symTimer.Tick += (s, e) => UpdateSymbol();
            Resize += (s, e) =>
            {
                if (WindowState == FormWindowState.Minimized && prefs.MinimizeTo == "Tray" && Visible) HideToTray();
                UpdateSymbol();
            };
        }

        /// <summary>Zeit seit dem letzten Bild – für die Equalizer-Balken.</summary>
        private static float Wob(int i, double t, double amp) =>
            (float)(amp * (0.5 + 0.5 * Math.Sin(t * 9 + i * 1.9)) * (0.65 + 0.35 * Math.Sin(t * 3.3 + i * 2.7)));

        private bool WindowAway => WindowState == FormWindowState.Minimized || !Visible;

        /// <summary>Symbol und Taskleisten-Balken nachführen (Timer, Größenänderung, Laufende).</summary>
        /// <summary>Fortschrittsbalken auf der Taskleisten-Schaltfläche: immer, solange ein Vorgang läuft.</summary>
        private void UpdateTaskbarBar()
        {
            if (!busy) TaskbarProgress.Set(this, TaskbarProgress.None);
            else if (symPct < 0) TaskbarProgress.Set(this, TaskbarProgress.Indeterminate);
            else TaskbarProgress.Set(this, paused ? TaskbarProgress.Paused : TaskbarProgress.Normal, symPct);
        }

        private void UpdateSymbol()
        {
            UpdateTaskbarBar();

            bool want = busy && prefs.ProgressSymbol && WindowAway;
            symTimer.Enabled = want;
            if (!want)
            {
                if (symShown) { Icon = AppIcon; symShown = false; }
                if (tray != null) { tray.Icon = AppIcon; tray.Text = AppName; }
                return;
            }

            double t = Environment.TickCount / 1000.0;
            bool motion = prefs.SymbolMotion && SystemInformation.UIEffectsEnabled;
            double amp = paused || !motion ? 0 : Math.Min(1, symRate / Math.Max(1, peakRate));
            var eq = new float[5];
            for (int i = 0; i < 5; i++) eq[i] = motion ? Wob(i, t, amp) : 0;
            Color accent = prefs.SymbolModeColors ? ModeColors.For(runColorMode) : Theme.Primary;
            if (Visible)
                using (var bmp = ProgressTile.Draw(32, symPct, accent, paused, false, eq)) { Icon = taskSlot.Set(bmp); symShown = true; }
            if (tray != null && tray.Visible)
            {
                using (var bmp = ProgressTile.Draw(SystemInformation.SmallIconSize.Width >= 20 ? 24 : 16, symPct, accent, paused, false, eq))
                    tray.Icon = traySlot.Set(bmp);
                string tip = symPct >= 0 ? $"{AppName} – {Math.Floor(symPct):0} %" + (paused ? " · " + L.T("Angehalten") : symRate > 0 ? $" · {Fmt.Bytes((long)symRate)}/s" : "") : AppName;
                tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            }
        }

        // ---------------------------------------------------------------------
        //  Infobereich
        // ---------------------------------------------------------------------
        private void EnsureTray()
        {
            if (tray != null) return;
            var menu = new ContextMenuStrip();
            menu.Items.Add(L.T("Öffnen"), null, (s, e) => ShowFromTray());
            menu.Items.Add(L.T("Beenden"), null, (s, e) => { ShowFromTray(); exitRequested = true; Close(); });
            tray = new NotifyIcon { Icon = AppIcon, Text = AppName, ContextMenuStrip = menu };
            tray.DoubleClick += (s, e) => ShowFromTray();
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
        }

        private void HideToTray()
        {
            EnsureTray();
            tray.Visible = true;
            Hide();
            UpdateSymbol();
        }

        private void ShowFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            if (tray != null) tray.Visible = false;
            UpdateSymbol();
        }

        // ---------------------------------------------------------------------
        //  Klick auf das X: beenden, in den Infobereich oder nachfragen
        // ---------------------------------------------------------------------
        protected override void WndProc(ref Message m)
        {
            const int WM_SYSCOMMAND = 0x0112, SC_CLOSE = 0xF060;
            if (m.Msg == WM_SYSCOMMAND && ((int)m.WParam & 0xFFF0) == SC_CLOSE && !exitRequested && !cliMode && CloseToTray())
                return;
            base.WndProc(ref m);
        }

        /// <summary>true = das Fenster ging in den Infobereich, das Programm läuft weiter.</summary>
        private bool CloseToTray()
        {
            string action = prefs.CloseAction;
            if (action == "Ask")
            {
                var (choice, remember) = CloseDialog.Ask(this);
                if (choice == DialogResult.Cancel) return true;          // nichts tun
                action = choice == DialogResult.Yes ? "Exit" : "Tray";
                if (remember) { prefs.CloseAction = action; SavePrefs(); }
            }
            if (action != "Tray") return false;
            HideToTray();
            return true;
        }

        private void DisposeSymbol()
        {
            symTimer.Stop();
            TaskbarProgress.Set(this, TaskbarProgress.None);
            if (symShown) { Icon = AppIcon; symShown = false; }
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            taskSlot.Dispose(); traySlot.Dispose();
        }
    }

    /// <summary>Rückfrage beim Klick auf das X: „Beenden“ oder „In den Infobereich“, mit „Nicht mehr fragen“.</summary>
    internal sealed class CloseDialog : HpcForm
    {
        private readonly CheckBox remember;

        private CloseDialog()
            : base("Programm schließen?", "Soll HPC Copy&Sync beendet werden oder im Infobereich neben der Uhr weiterlaufen – z. B. für einen laufenden Vorgang oder die Ordnerüberwachung?", 520)
        {
            remember = new CheckBox { Text = L.T("Nicht mehr fragen (änderbar unter Extras › Einstellungen)"), AutoSize = true, BackColor = Theme.Card, ForeColor = Theme.Text, Location = new Point(Pad, Y) };
            Controls.Add(remember);
            Y = remember.Bottom + Px(8);
            var exit = AddButton("Beenden", ButtonKind.Secondary, 110, DialogResult.Yes);
            var toTray = AddButton("In den Infobereich", ButtonKind.Primary, 160, DialogResult.No);
            var cancel = AddButton("Abbrechen", ButtonKind.Secondary, 110, DialogResult.Cancel);
            AcceptButton = toTray; CancelButton = cancel;
            Finish();
        }

        public static (DialogResult choice, bool remember) Ask(IWin32Window owner)
        {
            using var d = new CloseDialog();
            var r = d.ShowDialog(owner);
            return (r, r != DialogResult.Cancel && d.remember.Checked);
        }
    }
}
