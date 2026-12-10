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

        // Per Rechtsklick ausgeschlossen – gilt dauerhaft (landet im Filter des Hauptfensters)
        private readonly HashSet<string> exFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // relative Dateipfade
        private readonly HashSet<string> exTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // Endungen mit Punkt
        private readonly HashSet<string> exDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);    // relative Ordnerpfade
        private readonly Settings settings;
        private readonly string srcRoot, dstRoot;

        /// <summary>Neue Einträge für „Dateien ausschließen“ (genaue Pfade in Quelle und Ziel bzw. *.endung).</summary>
        public List<string> FilterFiles()
        {
            var r = new List<string>();
            foreach (var f in exFiles) { r.Add(Robo.JoinRel(srcRoot, f)); r.Add(Robo.JoinRel(dstRoot, f)); }
            r.AddRange(exTypes.Select(t => "*" + t));
            return r;
        }

        /// <summary>Neue Einträge für „Ordner ausschließen“ (genaue Pfade in Quelle und Ziel).</summary>
        public List<string> FilterDirs(bool withUnchecked = false)
        {
            var r = new List<string>();
            foreach (var d in exDirs.Concat(withUnchecked ? off.Where(d => d != RootKey && !exDirs.Contains(d)) : Enumerable.Empty<string>()))
            { r.Add(Robo.JoinRel(srcRoot, d)); r.Add(Robo.JoinRel(dstRoot, d)); }
            return r;
        }

        public static string AppendList(string list, IEnumerable<string> add)
        {
            foreach (var a in add)
            {
                if ((";" + (list ?? "") + ";").Replace(" ", "").IndexOf(";" + a.Replace(" ", "") + ";", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                list = string.IsNullOrWhiteSpace(list) ? a : list.TrimEnd(';', ' ') + "; " + a;
            }
            return list ?? "";
        }

        /// <summary>Einstellungen so, wie die Vorschau sie zeigt: mit Ausschlüssen, auf Wunsch auch mit den abgewählten Ordnern.</summary>
        public Settings BuildSettings(bool withUnchecked)
        {
            var x = settings.Clone();
            x.ExcludeFiles = AppendList(x.ExcludeFiles, FilterFiles());
            x.ExcludeDirs = AppendList(x.ExcludeDirs, FilterDirs(withUnchecked));
            return x;
        }

        /// <summary>Über Dateityp oder Ordner ausgeschlossen – solche Zeilen verschwinden aus der Liste.</summary>
        private bool Hidden(ChangeItem i)
        {
            if (!i.IsDir && exTypes.Count > 0 && exTypes.Contains(System.IO.Path.GetExtension(i.Rel))) return true;
            foreach (var d in exDirs)
                if (i.Rel.Length > d.Length && i.Rel[d.Length] == Robo.Sep && i.Rel.StartsWith(d, StringComparison.OrdinalIgnoreCase) || string.Equals(i.Rel, d, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string DirOf(ChangeItem i)
        {
            if (i.IsDir) return i.Rel;
            int p = i.Rel.LastIndexOf(Robo.Sep);
            return p > 0 ? i.Rel.Substring(0, p) : "";
        }

        public PreviewDialog(Settings s, List<ChangeItem> items, string note, Func<Settings, bool> saveProfile = null, Func<Settings, bool> addQueue = null)
            : base("Vorschau der Änderungen", $"„{Robo.ModeName(s.Mode)}“ von {Robo.NormalizePath(s.Source)} nach {Robo.NormalizePath(s.Destination)} – noch wurde nichts verändert. " +
                   "Ordner ohne Haken bleiben in diesem Lauf unberührt. Dateien ohne Haken werden dauerhaft ausgeschlossen (Optionen › Filter).", 980)
        {
            twoWay = s.TwoWay;
            settings = s; srcRoot = Robo.NormalizePath(s.Source); dstRoot = Robo.NormalizePath(s.Destination);
            all = items.OrderBy(i => i.Rel, StringComparer.OrdinalIgnoreCase).ToList();

            seg = new Segmented(9.25f, "Alle", "Neu", "Geändert", "Wird gelöscht");
            seg.Location = new Point(Pad, Y);
            Controls.Add(seg);
            var bNone = new FlatButton("Alle abwählen", ButtonKind.Ghost, 110, 30);
            var bAll = new FlatButton("Alle markieren", ButtonKind.Ghost, 110, 30);
            bNone.Location = new Point(W - Pad - bNone.PreferredSize.Width, seg.Top);
            bAll.Location = new Point(bNone.Left - bAll.PreferredSize.Width - Px(4), seg.Top);
            Controls.Add(bAll); Controls.Add(bNone);
            bAll.Click += (o, e) => { foreach (var i in shown) if (!i.IsDir) exFiles.Remove(i.Rel); Summary(); list.Invalidate(); };
            bNone.Click += (o, e) => { foreach (var i in shown) if (!i.IsDir) exFiles.Add(i.Rel); Summary(); list.Invalidate(); };
            Y = seg.Bottom + Px(8);

            dirs = NewList(("Ordner", 190), ("Änderungen", 84));
            dirs.CheckBoxes = true;
            list = NewList(("Aktion", 150), ("Datei", 362), ("Größe", 86));
            list.VirtualMode = true;
            list.MultiSelect = true;
            list.CheckBoxes = true;
            list.MouseDown += (o, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                var hit = list.HitTest(e.Location);
                if (hit.Item == null || hit.Location != ListViewHitTestLocations.StateImage) return;
                Toggle(new[] { hit.Item.Index });
            };
            list.KeyDown += (o, e) =>
            {
                if (e.KeyCode == Keys.Space) { Toggle(list.SelectedIndices.Cast<int>().ToList()); e.Handled = e.SuppressKeyPress = true; }
                else if (e.Control && e.KeyCode == Keys.A) { for (int x = 0; x < shown.Count && x < 20000; x++) list.SelectedIndices.Add(x); e.Handled = e.SuppressKeyPress = true; }
            };
            BuildMenu();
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
            if (addQueue != null)
            {
                var bq = AddButton("In Warteschlange …", ButtonKind.Secondary, 150);
                bq.Click += (o, e) => addQueue(BuildSettings(true));
                tip.SetToolTip(bq, "Speichert diesen Auftrag mit allen Ausschlüssen als Profil und hängt ihn an die Warteschlange an.");
            }
            if (saveProfile != null)
            {
                var bp = AddButton("Als Profil speichern …", ButtonKind.Secondary, 170);
                bp.Click += (o, e) => saveProfile(BuildSettings(true));
                tip.SetToolTip(bp, "Speichert diesen Auftrag mit allen Ausschlüssen und abgewählten Ordnern als Profil.");
            }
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

        private readonly ToolTip tip = new ToolTip();

        /// <summary>Haken einer oder mehrerer Zeilen umschalten (Ordner-Zeilen: Ordner ausschließen).</summary>
        private void Toggle(IList<int> rows)
        {
            var items = rows.Where(x => x >= 0 && x < shown.Count).Select(x => shown[x]).ToList();
            if (items.Count == 0) return;
            bool hideAny = false;
            bool check = items.Where(i => !i.IsDir).All(i => exFiles.Contains(i.Rel));     // alle ohne Haken → Haken setzen, sonst entfernen
            foreach (var i in items)
            {
                if (i.IsDir) { exDirs.Add(i.Rel); hideAny = true; }
                else if (check) exFiles.Remove(i.Rel); else exFiles.Add(i.Rel);
            }
            if (hideAny) Refill(); else { Summary(); list.Invalidate(); }
        }

        private void BuildMenu()
        {
            var menu = new ContextMenuStrip();
            var miFile = new ToolStripMenuItem(L.T("Diese Datei ausschließen"));
            var miType = new ToolStripMenuItem(L.T("Alle Dateien dieses Typs ausschließen"));
            var miDir = new ToolStripMenuItem(L.T("Diesen Ordner ausschließen"));
            var miUndo = new ToolStripMenuItem(L.T("Ausschlüsse zurücknehmen"));
            menu.Items.AddRange(new ToolStripItem[] { miFile, miType, miDir, new ToolStripSeparator(), miUndo });
            List<ChangeItem> Sel() => list.SelectedIndices.Cast<int>().Where(x => x >= 0 && x < shown.Count).Select(x => shown[x]).ToList();
            menu.Opening += (o, e) =>
            {
                var sel = Sel();
                var files = sel.Where(i => !i.IsDir).ToList();
                var types = files.Select(i => System.IO.Path.GetExtension(i.Rel)).Where(x => x.Length > 1).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var ds = sel.Select(DirOf).Where(d => d.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                miFile.Enabled = files.Count > 0;
                miFile.Text = files.Count > 1 ? L.T($"{files.Count:N0} Dateien ausschließen") : L.T("Diese Datei ausschließen");
                miType.Enabled = types.Count > 0;
                miType.Text = types.Count == 1 ? L.T("Alle Dateien dieses Typs ausschließen") + "  (*" + types[0] + ")" : L.T("Alle Dateien dieser Typen ausschließen");
                miDir.Enabled = ds.Count > 0;
                miDir.Text = ds.Count == 1 ? L.T("Diesen Ordner ausschließen") + "  (" + ds[0] + ")" : L.T("Diese Ordner ausschließen");
                miUndo.Enabled = exFiles.Count + exTypes.Count + exDirs.Count > 0;
            };
            miFile.Click += (o, e) => { foreach (var i in Sel().Where(i => !i.IsDir)) exFiles.Add(i.Rel); Refill(); };
            miType.Click += (o, e) => { foreach (var i in Sel().Where(i => !i.IsDir)) { string x = System.IO.Path.GetExtension(i.Rel); if (x.Length > 1) exTypes.Add(x); } Refill(); };
            miDir.Click += (o, e) => { foreach (var d in Sel().Select(DirOf).Where(d => d.Length > 0)) exDirs.Add(d); Refill(); };
            miUndo.Click += (o, e) => { exFiles.Clear(); exTypes.Clear(); exDirs.Clear(); Refill(); };
            list.ContextMenuStrip = menu;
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
            bool on = !exFiles.Contains(i.Rel);
            var it = new ListViewItem(L.T(ActionText(i))) { UseItemStyleForSubItems = false };
            it.StateImageIndex = on ? 1 : 0;   // nicht „Checked = false“: im virtuellen Modus bliebe das Kästchen sonst unsichtbar
            it.ForeColor = !on ? Theme.Disabled : i.Kind == ChangeKind.Delete ? Theme.Error : i.Kind == ChangeKind.Changed ? Theme.Warning : Theme.Success;
            it.SubItems.Add(i.Rel + (i.IsDir ? Robo.Sep.ToString() : "")).ForeColor = on ? Theme.Text : Theme.Disabled;
            it.SubItems.Add(i.IsDir ? "" : Fmt.Bytes(i.Size)).ForeColor = Theme.Muted;
            foreach (ListViewItem.ListViewSubItem si in it.SubItems) si.Font = list.Font;
            return it;
        }

        private void Refill()
        {
            string only = dirs.SelectedItems.Count > 0 ? (string)dirs.SelectedItems[0].Tag : null;
            list.SelectedIndices.Clear();
            int kind = seg.Selected - 1;
            shown = all.Where(i => !off.Contains(i.TopDir) && !Hidden(i)).Where(i => (kind < 0 || (int)i.Kind == kind) && (only == null || string.Equals(i.TopDir, only, StringComparison.OrdinalIgnoreCase))).ToList();
            list.VirtualListSize = 0;
            list.VirtualListSize = shown.Count;
            list.Invalidate();
            Summary();
        }

        /// <summary>Summenzeile, Zahlen in der Ordnerliste und Startknopf – ohne die Liste neu aufzubauen.</summary>
        private void Summary()
        {
            var live = all.Where(i => !Hidden(i) && !exFiles.Contains(i.Rel)).ToList();
            var active = live.Where(i => !off.Contains(i.TopDir)).ToList();
            int exCount = all.Count(i => !i.IsDir && (Hidden(i) || exFiles.Contains(i.Rel)));
            var perDir = live.GroupBy(i => i.TopDir, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
            foreach (ListViewItem d in dirs.Items)
            {
                string n = (perDir.TryGetValue((string)d.Tag, out int c) ? c : 0).ToString("N0");
                if (d.SubItems[1].Text != n) d.SubItems[1].Text = n;
            }

            string Part(ChangeKind k, string one, string many)
            {
                var x = active.Where(i => i.Kind == k && !i.IsDir).ToList();
                return $"{x.Count:N0} {(x.Count == 1 ? one : many)} ({Fmt.Bytes(x.Sum(i => i.Size))})";
            }
            int del = active.Count(i => i.Kind == ChangeKind.Delete);
            sum.Text = L.T(Part(ChangeKind.New, "neue Datei", "neue Dateien") + "  ·  " + Part(ChangeKind.Changed, "geänderte Datei", "geänderte Dateien") + "  ·  " +
                           (twoWay ? Part(ChangeKind.Delete, "Datei wird gelöscht", "Dateien werden gelöscht") : Part(ChangeKind.Delete, "Datei wird im Ziel gelöscht", "Dateien werden im Ziel gelöscht"))) +
                       (off.Count > 0 ? "  ·  " + L.T($"{off.Count:N0} Ordner abgewählt") : "") +
                       (exCount > 0 ? "  ·  " + L.T($"{exCount:N0} ausgeschlossen") : "");
            sum.ForeColor = del > 0 ? Theme.Error : Theme.Heading;
            start.Enabled = active.Count > 0;
        }
    }
}
