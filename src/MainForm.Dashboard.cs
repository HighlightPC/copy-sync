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
        private ToolStripMenuItem miHeaderProgress;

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

        /// <summary>Spaltengrenze an die Bildschirm-Position x setzen (Ziehen am Rand einer Kachel).</summary>
        private void SetSplitAt(int screenX)
        {
            if (rootTable == null) return;
            int inner = rootTable.ClientSize.Width - rootTable.Padding.Horizontal;
            if (inner <= 0) return;
            int x = rootTable.PointToClient(new Point(screenX, 0)).X;
            SetSplit(Math.Max(28, Math.Min(72, (int)Math.Round((x - rootTable.Padding.Left) * 100.0 / inner))));
        }

        private void ResetDashboard()
        {
            tiles.Reset();
            prefs.HiddenTiles = tiles.HiddenIds;
            prefs.HeaderProgress = true;
            prefs.ColumnSplit = 54;
            prefs.ProgressPlot = RunPanel.PlotNormal;
            tiles.ResetHeights();
            tileHeights.Clear();
            prefs.TileHeights = "";
            SetSplit(54);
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
        //  Spaltenbreite: an der Lücke zwischen den Spalten ziehen
        // ---------------------------------------------------------------------
        private bool splitDrag;

        private void InitColumnSplit(TableLayoutPanel root)
        {
            Func<Point, bool> onGap = p =>
            {
                if (tiles.Locked || root.ColumnCount < 2) return false;
                int[] w = root.GetColumnWidths();
                int gx = root.Padding.Left + w[0];
                return Math.Abs(p.X - gx) <= Px(9);
            };
            root.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && onGap(e.Location)) { splitDrag = true; root.Capture = true; } };
            root.MouseMove += (s, e) =>
            {
                if (splitDrag)
                {
                    int inner = root.ClientSize.Width - root.Padding.Horizontal;
                    if (inner <= 0) return;
                    int pct = (int)Math.Round((e.X - root.Padding.Left) * 100.0 / inner);
                    SetSplit(Math.Max(28, Math.Min(72, pct)));
                }
                else root.Cursor = onGap(e.Location) ? Cursors.VSplit : Cursors.Default;
            };
            root.MouseUp += (s, e) =>
            {
                if (!splitDrag) return;
                splitDrag = false; root.Capture = false;
                prefs.ColumnSplit = (int)Math.Round(root.ColumnStyles[0].Width);
                SavePrefs();
            };
        }

        private void SetSplit(int pct)
        {
            if (rootTable == null || Math.Abs(rootTable.ColumnStyles[0].Width - pct) < 0.5f) return;
            rootTable.SuspendLayout();
            rootTable.ColumnStyles[0].Width = pct;
            rootTable.ColumnStyles[1].Width = 100 - pct;
            rootTable.ResumeLayout(true);
        }
    }
}
