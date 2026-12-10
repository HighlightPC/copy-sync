using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Vorschau der Änderungen (neu in 2.0): neu / geändert / wird gelöscht – Ordner lassen sich vor dem Start abwählen
    // =========================================================================
    internal sealed class PreviewDialog : HpcForm
    {
        /// <summary>Abgewählte Ordner (oberste Ebene, relativ) – sie bleiben in diesem Lauf unberührt.</summary>
        public List<string> SkippedDirs { get; } = new List<string>();

        private readonly List<ChangeItem> all;
        private List<ChangeItem> shown = new List<ChangeItem>();
        private readonly HashSet<string> off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly bool twoWay;
        private readonly ListView dirs, list;
        private readonly Segmented seg;
        private readonly Label sum;
        private readonly FlatButton start;
        private bool filling;
        private const string RootKey = "";

        public PreviewDialog(Settings s, List<ChangeItem> items, string note)
            : base("Vorschau der Änderungen", $"„{Robo.ModeName(s.Mode)}“ von {Robo.NormalizePath(s.Source)} nach {Robo.NormalizePath(s.Destination)} – noch wurde nichts verändert. " +
                   "Ordner ohne Haken bleiben in diesem Lauf unberührt.", 980)
        {
            twoWay = s.TwoWay;
            all = items.OrderBy(i => i.Rel, StringComparer.OrdinalIgnoreCase).ToList();

            seg = new Segmented(9.25f, "Alle", "Neu", "Geändert", "Wird gelöscht");
            seg.Location = new Point(Pad, Y);
            Controls.Add(seg);
            Y = seg.Bottom + Px(8);

            dirs = NewList(("Ordner", 190), ("Änderungen", 84));
            dirs.CheckBoxes = true;
            list = NewList(("Aktion", 150), ("Datei", 362), ("Größe", 86));
            list.VirtualMode = true;
            list.Columns[2].TextAlign = HorizontalAlignment.Right;
            var host = new Panel { BackColor = Theme.BorderStrong, Padding = new Padding(1) };
            host.SetBounds(Pad, Y, W - 2 * Pad, Px(330));
            var left = new Panel { Dock = DockStyle.Left, Width = Px(296), BackColor = Theme.Card, Padding = new Padding(0, 0, 1, 0) };
            dirs.Dock = DockStyle.Fill;
            left.Controls.Add(dirs);
            var sep = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Theme.BorderStrong };
            list.Dock = DockStyle.Fill;
            host.Controls.Add(list);
            host.Controls.Add(sep);
            host.Controls.Add(left);
            Controls.Add(host);
            Y = host.Bottom + Px(10);

            sum = AddText(" ", Theme.Heading, Theme.SemiBold(9.5f));
            if (!string.IsNullOrEmpty(note)) AddText(note, Theme.Muted, Theme.Regular(9f));
            if (s.Versioning) AddText($"Versionierung: Was gelöscht oder überschrieben wird, kommt vorher nach „{s.VersionDir}“.", Theme.Muted, Theme.Regular(9f));
            else if (all.Any(i => i.Kind == ChangeKind.Delete))
                AddText("Gelöschte Dateien sind endgültig weg – mit „Versionen aufheben“ (Optionen › Sicherheit) blieben sie erhalten.", Theme.Warning, Theme.Regular(9f));

            var close = AddButton("Schließen", ButtonKind.Secondary, 110, DialogResult.Cancel);
            start = AddButton("Jetzt starten", ButtonKind.Primary, 150);
            start.Click += (o, e) =>
            {
                SkippedDirs.Clear();
                SkippedDirs.AddRange(off.Where(d => d != RootKey));
                DialogResult = DialogResult.OK;
            };
            CancelButton = close;
            Finish();

            // Ordner der obersten Ebene mit Anzahl der Änderungen
            filling = true;
            foreach (var g in all.GroupBy(i => i.TopDir, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            {
                var it = new ListViewItem(g.Key.Length == 0 ? L.T("(Dateien im Hauptordner)") : g.Key) { Tag = g.Key, Checked = true };
                it.SubItems.Add(g.Count().ToString("N0"));
                dirs.Items.Add(it);
            }
            filling = false;
            dirs.ItemCheck += (o, e) =>
            {
                // Dateien direkt im Hauptordner lassen sich nicht abwählen – dafür gibt es die Filter
                if (!filling && (string)dirs.Items[e.Index].Tag == RootKey && e.NewValue != CheckState.Checked) e.NewValue = CheckState.Checked;
            };
            dirs.ItemChecked += (o, e) =>
            {
                if (filling) return;
                string key = (string)e.Item.Tag;
                if (e.Item.Checked) off.Remove(key); else off.Add(key);
                Refill();
            };
            dirs.SelectedIndexChanged += (o, e) => Refill();
            seg.SelectedChanged += (o, e) => Refill();
            list.RetrieveVirtualItem += (o, e) => e.Item = Row(shown[e.ItemIndex]);
            Refill();
        }

        private string ActionText(ChangeItem i)
        {
            if (!twoWay)
                return i.Kind == ChangeKind.New ? "neu" : i.Kind == ChangeKind.Changed ? "geändert" : i.IsDir ? "Ordner wird im Ziel gelöscht" : "wird im Ziel gelöscht";
            if (i.Kind == ChangeKind.Delete) return i.Back ? "in der Quelle löschen" : "im Ziel löschen";
            string what = i.Kind == ChangeKind.New ? "neu" : "geändert";
            return i.Back ? "← " + L.T(what) + " " + L.T("in die Quelle") : "→ " + L.T(what) + " " + L.T("ins Ziel");
        }

        private ListViewItem Row(ChangeItem i)
        {
            var it = new ListViewItem(L.T(ActionText(i))) { UseItemStyleForSubItems = false };
            it.ForeColor = i.Kind == ChangeKind.Delete ? Theme.Error : i.Kind == ChangeKind.Changed ? Theme.Warning : Theme.Success;
            it.SubItems.Add(i.Rel + (i.IsDir ? Robo.Sep.ToString() : ""));
            it.SubItems.Add(i.IsDir ? "" : Fmt.Bytes(i.Size)).ForeColor = Theme.Muted;
            foreach (ListViewItem.ListViewSubItem si in it.SubItems) si.Font = list.Font;
            return it;
        }

        private void Refill()
        {
            string only = dirs.SelectedItems.Count > 0 ? (string)dirs.SelectedItems[0].Tag : null;
            var active = all.Where(i => !off.Contains(i.TopDir)).ToList();
            int kind = seg.Selected - 1;
            shown = active.Where(i => (kind < 0 || (int)i.Kind == kind) && (only == null || string.Equals(i.TopDir, only, StringComparison.OrdinalIgnoreCase))).ToList();
            list.VirtualListSize = 0;
            list.VirtualListSize = shown.Count;
            list.Invalidate();

            string Part(ChangeKind k, string one, string many)
            {
                var x = active.Where(i => i.Kind == k && !i.IsDir).ToList();
                return $"{x.Count:N0} {(x.Count == 1 ? one : many)} ({Fmt.Bytes(x.Sum(i => i.Size))})";
            }
            int del = active.Count(i => i.Kind == ChangeKind.Delete);
            sum.Text = L.T(Part(ChangeKind.New, "neue Datei", "neue Dateien") + "  ·  " + Part(ChangeKind.Changed, "geänderte Datei", "geänderte Dateien") + "  ·  " +
                           (twoWay ? Part(ChangeKind.Delete, "Datei wird gelöscht", "Dateien werden gelöscht") : Part(ChangeKind.Delete, "Datei wird im Ziel gelöscht", "Dateien werden im Ziel gelöscht"))) +
                       (off.Count > 0 ? "  ·  " + L.T($"{off.Count:N0} Ordner abgewählt") : "");
            sum.ForeColor = del > 0 ? Theme.Error : Theme.Heading;
            start.Enabled = active.Count > 0;
        }
    }
}
