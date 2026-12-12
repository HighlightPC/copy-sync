using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Eigenes Dashboard (2.1): Bausteine ein- und ausblenden, verschieben,
    //  Spaltenbreite und Höhe der Fortschrittskachel ziehen, Fortschritt in der Kopfleiste.
    // =========================================================================
    public partial class MainForm
    {
        private readonly Dictionary<string, ToolStripMenuItem> miTiles = new Dictionary<string, ToolStripMenuItem>();
        private ToolStripMenuItem miHeaderProgress, miColumns3;

        private void BuildViewMenu(ToolStripMenuItem mView)
        {
            var mTiles = new ToolStripMenuItem(L.T("&Bausteine"));
            mView.DropDownItems.Add(mTiles);
            foreach (var t in TileLayout.Hideable)
            {
                string id = t.id;
                var mi = AddMenu(mTiles.DropDownItems, t.name, () => ToggleTile(id));
                mi.ToolTipText = L.T(t.desc);
                miTiles[id] = mi;
            }
            mTiles.DropDownItems.Add(new ToolStripSeparator());
            miHeaderProgress = AddMenu(mTiles.DropDownItems, "Fortschritt in der &Kopfleiste", ToggleHeaderProgress);
            miColumns3 = AddMenu(mView.DropDownItems, "&Drei Spalten", () => SetColumnCount(tiles.Columns == 3 ? 2 : 3));
            AddMenu(mView.DropDownItems, "Anordnung &zurücksetzen", ResetDashboard);
            mView.DropDownItems.Add(new ToolStripSeparator());
            AddMenu(mView.DropDownItems, "Ansicht &anpassen …", () => ShowSettings(SettingsDialog.Page.Dashboard));
            mView.DropDownOpening += (s, e) => UpdateViewMenu();

            // rechts in der Menüleiste: „Ansicht anpassen“
            if (mView.Owner is MenuStrip bar)
            {
                var edit = new ToolStripMenuItem("✎  " + L.T("Ansicht anpassen")) { Alignment = ToolStripItemAlignment.Right, Font = Theme.SemiBold(9.5f) };
                edit.Click += (s, e) => ShowSettings(SettingsDialog.Page.Dashboard);
                bar.Items.Add(edit);
            }
            UpdateViewMenu();
        }

        private void UpdateViewMenu()
        {
            if (miHeaderProgress == null) return;
            foreach (var kv in miTiles) kv.Value.Checked = !tiles.IsHidden(kv.Key);
            miHeaderProgress.Checked = prefs.HeaderProgress;
            if (miColumns3 != null) miColumns3.Checked = tiles.Columns == 3;
        }

        private void ToggleTile(string id)
        {
            if (tiles.Locked)
            {
                SetStatus("Die Kacheln sind fixiert – erst unter Ansicht › Kacheln fixieren lösen.", Theme.Warning);
                return;
            }
            tiles.SetHidden(id, !tiles.IsHidden(id));
            prefs.HiddenTiles = tiles.HiddenIds;
            SavePrefs();
            UpdateViewMenu();
        }

        private void ToggleHeaderProgress()
        {
            prefs.HeaderProgress = !prefs.HeaderProgress;
            SavePrefs();
            ApplyDashboardPrefs();
        }

        /// <summary>Nach den Einstellungen: Bausteine, Kopfleiste und Höhe übernehmen.</summary>
        private void ApplyDashboardPrefs()
        {
            if (tiles.HiddenIds != prefs.HiddenTiles) tiles.SetHiddenAll(prefs.HiddenTiles);
            runPanel.PlotHeight = prefs.ProgressPlot;
            // beide Fortschrittsanzeigen dürfen aus sein – die Statuszeile unten meldet weiter, was läuft
            if (headerProgress != null) { headerProgress.Visible = prefs.HeaderProgress; headerHost.Invalidate(); }
            UpdateViewMenu();
        }

        /// <summary>Vorschau aus dem Einstellungsfenster: zeigt sofort, was die Schalter bewirken (ohne zu speichern).</summary>
        private void PreviewDashboard(string hiddenIds, bool header)
        {
            if (tiles.HiddenIds != hiddenIds) tiles.SetHiddenAll(hiddenIds);
            if (headerProgress != null && headerProgress.Visible != header) { headerProgress.Visible = header; headerHost.Invalidate(); }
        }

        /// <summary>Spaltengrenze gap an die Bildschirm-Position x setzen (Ziehen am Rand einer Kachel).</summary>
        private void SetSplitAt(int gap, int screenX)
        {
            if (rootTable == null) return;
            int x = rootTable.PointToClient(new Point(screenX, 0)).X;
            MoveGap(gap, x);
        }

        // ---------------------------------------------------------------------
        //  Spaltenbreiten: zwei Spalten -> prefs.ColumnSplit, drei Spalten -> prefs.ColumnWidths ("34,30,36")
        // ---------------------------------------------------------------------
        /// <summary>Kleinste Breite einer Spalte in Prozent.</summary>
        private int MinColumnPct => tiles.Columns == 3 ? 18 : 28;

        private int[] ColumnPercents()
        {
            if (tiles.Columns == 2) return new[] { prefs.ColumnSplit, 100 - prefs.ColumnSplit };
            return AppPrefs.ParseWidths(prefs.ColumnWidths, 3) ?? AppPrefs.DefaultWidths3.ToArray();
        }

        private void SaveColumnPercents()
        {
            if (rootTable == null) return;
            var w = rootTable.ColumnStyles.Cast<ColumnStyle>().Select(c => (int)Math.Round(c.Width)).ToArray();
            if (tiles.Columns == 2) prefs.ColumnSplit = w[0];
            else { w[2] = 100 - w[0] - w[1]; prefs.ColumnWidths = string.Join(",", w); }
            SavePrefs();
        }

        /// <summary>Grenze zwischen Spalte gap und gap+1 auf x (Koordinaten der Tabelle) legen.</summary>
        private void MoveGap(int gap, int x)
        {
            int inner = rootTable.ClientSize.Width - rootTable.Padding.Horizontal;
            if (inner <= 0 || gap < 0 || gap >= rootTable.ColumnCount - 1) return;
            var st = rootTable.ColumnStyles;
            float before = 0;
            for (int i = 0; i < gap; i++) before += st[i].Width;
            float pair = st[gap].Width + st[gap + 1].Width;
            float pct = (float)Math.Round((x - rootTable.Padding.Left) * 100.0 / inner) - before;
            int min = MinColumnPct;
            pct = Math.Max(min, Math.Min(pair - min, pct));
            if (Math.Abs(st[gap].Width - pct) < 0.5f) return;
            rootTable.SuspendLayout();
            st[gap].Width = pct;
            st[gap + 1].Width = pair - pct;
            rootTable.ResumeLayout(true);
        }

        /// <summary>Spaltenbreiten in Prozent setzen (Zurücksetzen).</summary>
        private void SetColumnPercents(int[] w)
        {
            if (rootTable == null || w.Length != rootTable.ColumnCount) return;
            rootTable.SuspendLayout();
            for (int i = 0; i < w.Length; i++) rootTable.ColumnStyles[i].Width = w[i];
            rootTable.ResumeLayout(true);
        }

        /// <summary>Zwei oder drei Spalten: neue Anordnung übernehmen und das Fenster neu aufbauen.</summary>
        private void SetColumnCount(int n)
        {
            if (n == tiles.Columns) return;
            int old = prefs.Columns;
            prefs.Columns = n;
            SavePrefs();
            if (!RebuildUi()) { prefs.Columns = old; SavePrefs(); return; }
        }

        private void ResetDashboard()
        {
            tiles.Reset();
            prefs.HiddenTiles = tiles.HiddenIds;
            prefs.HeaderProgress = true;
            prefs.ColumnSplit = 54;
            prefs.ColumnWidths = "";
            prefs.ProgressPlot = RunPanel.PlotNormal;
            tiles.ResetHeights();
            tileHeights.Clear();
            prefs.TileHeights = "";
            SetColumnPercents(ColumnPercents());
            SavePrefs();
            ApplyDashboardPrefs();
        }

        // ---------------------------------------------------------------------
        //  Fortschritt in der Kopfleiste
        // ---------------------------------------------------------------------
        private void InitHeaderProgress()
        {
            headerProgress = new HeaderProgress(runPanel)
            {
                Visible = prefs.HeaderProgress,
                CanPause = () => btnPause.Enabled && btnPause.Visible,
                CanStop = () => btnStop.Enabled && btnStop.Visible,
            };
            headerProgress.PauseClick += TogglePause;
            headerProgress.StopClick += StopRun;
            tip.SetToolTip(headerProgress, L.T("Fortschritt – Pause (F8) und Stoppen (Umschalt+F5)"));
            headerHost.Controls.Add(headerProgress);
            headerHost.Resize += (s, e) => headerProgress.Place(headerHost);
            headerProgress.Place(headerHost);
            btnPause.EnabledChanged += (s, e) => headerProgress.Invalidate();
            btnStop.EnabledChanged += (s, e) => headerProgress.Invalidate();
        }

        // ---------------------------------------------------------------------
        //  Spaltenbreite: an der Lücke zwischen zwei Spalten ziehen
        // ---------------------------------------------------------------------
        private int splitGap = -1;

        private void InitColumnSplit(TableLayoutPanel root)
        {
            Func<Point, int> gapAt = p =>
            {
                if (tiles.Locked || root.ColumnCount < 2) return -1;
                int[] w = root.GetColumnWidths();
                int gx = root.Padding.Left;
                for (int i = 0; i < w.Length - 1; i++)
                {
                    gx += w[i];
                    if (Math.Abs(p.X - gx) <= Px(9)) return i;
                }
                return -1;
            };
            root.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && (splitGap = gapAt(e.Location)) >= 0) root.Capture = true; };
            root.MouseMove += (s, e) =>
            {
                if (splitGap >= 0) MoveGap(splitGap, e.X);
                else root.Cursor = gapAt(e.Location) >= 0 ? Cursors.VSplit : Cursors.Default;
            };
            root.MouseUp += (s, e) =>
            {
                if (splitGap < 0) return;
                splitGap = -1; root.Capture = false;
                SaveColumnPercents();
            };
        }
    }
}
