using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Frei anordenbare Kacheln (neu in 1.7)
    //  Zwei oder drei Spalten (drei ab 2.1); jede Kachel lässt sich an ihrer Titelzeile in eine andere Position
    //  oder Spalte ziehen. Die Kachel „Ausgabe“ füllt den Rest ihrer Spalte und kann
    //  als eigenes Fenster abgekoppelt werden.
    // =========================================================================
    internal sealed class TileLayout
    {
        public const string DefaultOrder = "paths,mode,opt|cmd,actions,run,out";
        /// <summary>Anordnung bei drei Spalten: die Ausgabe bekommt eine eigene Spalte.</summary>
        public const string DefaultOrder3 = "paths,mode,opt|cmd,actions,run|out";
        public const int MaxColumns = 3;
        public const string FillId = "out";
        /// <summary>Ab 2.1 steht der Fortschritt in der Kopfleiste; die Fortschrittskachel lässt sich zuschalten.</summary>
        public const string DefaultHidden = "run";

        /// <summary>Bausteine, die sich ausblenden lassen (die Ausgabe bleibt immer).</summary>
        public static readonly (string id, string name, string desc)[] Hideable =
        {
            ("paths", "Quelle und Ziel", "Ordner wählen, tauschen, Laufwerke"),
            ("mode", "Modus", "Kopieren, Verschieben, Synchronisieren, Abgleichen"),
            ("opt", "Optionen", "Zeitstempel, Tempo, Filter, Sicherheit"),
            ("cmd", "Robocopy-Befehl", "Der fertige Befehl zum Kopieren"),
            ("actions", "Steuerung", "Starten, Testlauf, Vorschau, Pause, Stoppen"),
            ("run", "Fortschrittskachel", "Tempokurve mit Prognose und sechs Messwerten"),
        };

        private readonly Form form;
        private readonly Dictionary<string, Control> tiles = new Dictionary<string, Control>();
        private readonly List<string>[] cols;
        public readonly Panel[] Hosts;
        private readonly TableLayoutPanel[] tables;
        /// <summary>Anzahl der Spalten (2 oder 3) – steht fest, solange das Fenster besteht.</summary>
        public readonly int Columns;
        private readonly Panel marker;
        private string dragId;
        private Point dragStart;
        private bool dragging, updating;

        private readonly HashSet<string> hidden = new HashSet<string>();
        private readonly Dictionary<string, ITileChrome> chrome = new Dictionary<string, ITileChrome>();
        private bool locked;
        public bool Locked
        {
            get => locked;
            set { locked = value; foreach (var c in chrome.Values) c.Editable = !value; }
        }
        public bool Floating { get; private set; }
        public bool MarkerVisible => marker.Visible;
        public event Action Changed;
        public event Action<Point> DetachRequested;
        /// <summary>Ein Baustein wurde über sein ✕ ausgeblendet.</summary>
        public event Action<string> HiddenChanged;

        public TileLayout(Form form, int columns = 2)
        {
            this.form = form;
            Columns = Math.Max(2, Math.Min(MaxColumns, columns));
            cols = new List<string>[Columns];
            Hosts = new Panel[Columns];
            tables = new TableLayoutPanel[Columns];
            for (int i = 0; i < Columns; i++)
            {
                cols[i] = new List<string>();
                Hosts[i] = new Panel
                {
                    Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface,
                    Margin = new Padding(i == 0 ? 0 : Theme.Px(7), 0, i == Columns - 1 ? 0 : Theme.Px(7), 0), Padding = new Padding(0, 0, Theme.Px(2), 0)
                };
                tables[i] = new TableLayoutPanel { ColumnCount = 1, BackColor = Theme.Surface, Margin = new Padding(0) };
                tables[i].ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                Hosts[i].Controls.Add(tables[i]);
                Theme.DarkScroll(Hosts[i]);
                int col = i;
                Hosts[i].Resize += (s, e) => UpdateMin(col);
            }
            marker = new Panel { BackColor = Theme.Primary, Visible = false, Height = Theme.Px(4) };
            form.Controls.Add(marker);
        }

        /// <summary>Kachel anmelden. handle: Steuerelement, an dessen oberem Rand (zone Pixel) gezogen wird.</summary>
        public void Add(string id, Control tile, Control handle, int zone)
        {
            tiles[id] = tile;
            if (handle is ITileChrome tc && id != FillId)
            {
                chrome[id] = tc;
                tc.Editable = !locked;
                tc.HideRequested += () => { SetHidden(id, true); HiddenChanged?.Invoke(id); };
            }
            if (id != FillId) tile.SizeChanged += (s, e) => { for (int i = 0; i < Columns; i++) if (cols[i].Contains(id)) UpdateMin(i); };
            handle.MouseDown += (s, e) =>
            {
                if (Locked || e.Button != MouseButtons.Left || e.Y > zone || sizeId != null) return;
                dragId = id; dragStart = Cursor.Position; dragging = false;
            };
            handle.MouseMove += (s, e) =>
            {
                if (dragId == id && (e.Button & MouseButtons.Left) != 0)
                {
                    var p = Cursor.Position;
                    if (!dragging && Math.Abs(p.X - dragStart.X) + Math.Abs(p.Y - dragStart.Y) > Theme.Px(8)) dragging = true;
                    if (dragging) { handle.Cursor = Cursors.SizeAll; ShowMarker(p, id); }
                }
                else if (sizeId == null) handle.Cursor = !Locked && e.Y <= zone ? Cursors.SizeAll : Cursors.Default;
            };
            handle.MouseLeave += (s, e) => { if (dragId == null) handle.Cursor = Cursors.Default; };
            handle.MouseUp += (s, e) =>
            {
                if (dragId != id) return;
                dragId = null;
                handle.Cursor = Cursors.Default;
                if (!dragging) return;
                dragging = false;
                HideMarker();
                var p = Cursor.Position;
                if (Target(p, id, out int col, out int index, out _)) Move(id, col, index);
                else if (id == FillId && !form.Bounds.Contains(p)) DetachRequested?.Invoke(p);
            };
        }

        // ---------------------------------------------------------------------
        //  Größe ziehen: Unterkante = Höhe der Kachel, seitlicher Rand zur Nachbarspalte = Breite der Spalte,
        //  Ecke = beides. Doppelklick auf die Unterkante stellt die automatische Höhe wieder her.
        // ---------------------------------------------------------------------
        private sealed class Sizer { public Control Surface; public Func<int> Get; public Action<int> Set; public Action Reset; public bool Vertical; }
        private readonly Dictionary<string, Sizer> sizers = new Dictionary<string, Sizer>();
        private string sizeId;
        private bool sizeV;
        private int sizeGap = -1;
        private int sizeStartY, sizeStartH;
        /// <summary>Am seitlichen Rand wird gezogen: Grenze (0 = zwischen Spalte 1 und 2) und Bildschirm-X der Maus.</summary>
        public event Action<int, int> SplitDrag;
        public event Action SplitDragEnd;
        /// <summary>Die Höhe einer Kachel wurde gezogen oder zurückgesetzt (zum Speichern).</summary>
        public event Action<string> HeightChanged;

        private int ColumnOf(string id) { for (int i = 0; i < Columns; i++) if (cols[i].Contains(id)) return i; return 0; }
        private static int Edge => Theme.Px(9);

        /// <summary>Welche Kanten liegen unter dem Punkt (in Koordinaten der Kachel)? gap: Spaltengrenze am seitlichen Rand, sonst -1.</summary>
        public void HitEdges(string id, Point p, out bool bottom, out int gap)
        {
            bottom = false; gap = -1;
            if (Locked || !sizers.TryGetValue(id, out var z)) return;
            var s = z.Surface;
            bottom = z.Vertical && id != FillId && p.Y >= s.Height - Edge;
            // oben rechts sitzen ⠿ und ✕, oben wird verschoben: die Seitenkante beginnt darunter
            if (p.Y <= Theme.Px(44) && !bottom) return;
            int col = ColumnOf(id);
            if (col < Columns - 1 && p.X >= s.Width - Edge) gap = col;          // rechter Rand: Grenze zur rechten Nachbarspalte
            else if (col > 0 && p.X <= Edge) gap = col - 1;                     // linker Rand: Grenze zur linken Nachbarspalte
        }

        /// <summary>Kachel in der Größe ziehbar machen. get/set: Höhe in Pixeln; reset: wieder automatisch.
        /// vertical = false: die Höhe folgt immer dem Inhalt, nur die Spaltenbreite lässt sich ziehen.</summary>
        public void EnableResize(string id, Control surface, Func<int> get, Action<int> set, Action reset, bool vertical = true)
        {
            sizers[id] = new Sizer { Surface = surface, Get = get, Set = set, Reset = reset, Vertical = vertical };
            surface.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                HitEdges(id, e.Location, out bool b, out int gap);
                if (!b && gap < 0) return;
                BeginSize(id, b, gap, Cursor.Position);
            };
            surface.MouseMove += (s, e) =>
            {
                if (sizeId == id) { DragSize(Cursor.Position); surface.Cursor = SizeCursor(id, sizeV, sizeGap); return; }
                if (dragId != null) return;
                HitEdges(id, e.Location, out bool b, out int gap);
                if (b || gap >= 0) surface.Cursor = SizeCursor(id, b, gap);
            };
            surface.MouseUp += (s, e) => { if (sizeId == id) EndSize(); };
            surface.MouseDoubleClick += (s, e) =>
            {
                HitEdges(id, e.Location, out bool b, out _);
                if (b) ResetHeight(id);
            };
        }

        private Cursor SizeCursor(string id, bool b, int gap) =>
            b && gap >= 0 ? (gap == ColumnOf(id) ? Cursors.SizeNWSE : Cursors.SizeNESW) : b ? Cursors.SizeNS : Cursors.SizeWE;

        // Die drei Schritte sind öffentlich, damit sie sich ohne Maus prüfen lassen.
        /// <summary>gap: Spaltengrenze, die mitgezogen wird (-1 = keine).</summary>
        public void BeginSize(string id, bool vertical, int gap, Point screen)
        {
            if (Locked || !sizers.TryGetValue(id, out var z)) return;
            dragId = null; dragging = false;          // nicht gleichzeitig verschieben
            sizeId = id; sizeV = vertical && z.Vertical && id != FillId; sizeGap = gap >= 0 && gap < Columns - 1 ? gap : -1;
            sizeStartY = screen.Y; sizeStartH = z.Get();
        }

        /// <summary>Wie oben; horizontal = die Grenze auf der Innenseite der Kachel (für die Prüfwerkzeuge).</summary>
        public void BeginSize(string id, bool vertical, bool horizontal, Point screen)
        {
            int col = ColumnOf(id);
            BeginSize(id, vertical, horizontal ? (col < Columns - 1 ? col : col - 1) : -1, screen);
        }

        public void DragSize(Point screen)
        {
            if (sizeId == null) return;
            if (sizeV) sizers[sizeId].Set(Math.Max(Theme.Px(40), sizeStartH + screen.Y - sizeStartY));
            if (sizeGap >= 0) SplitDrag?.Invoke(sizeGap, screen.X);
        }

        public void EndSize()
        {
            if (sizeId == null) return;
            string id = sizeId; bool v = sizeV, h = sizeGap >= 0;
            sizeId = null; sizeGap = -1;
            if (v) HeightChanged?.Invoke(id);
            if (h) SplitDragEnd?.Invoke();
        }

        public void ResetHeight(string id)
        {
            if (Locked || !sizers.TryGetValue(id, out var z) || z.Reset == null) return;
            z.Reset();
            HeightChanged?.Invoke(id);
        }

        /// <summary>Alle Kacheln zurück auf ihre automatische Höhe.</summary>
        public void ResetHeights() { foreach (var z in sizers.Values) z.Reset?.Invoke(); }

        // ---------------------------------------------------------------------
        //  Reihenfolge speichern und laden:  "paths,mode,opt|cmd,run,out"
        // ---------------------------------------------------------------------
        public string Serialize() => string.Join("|", cols.Select(c => string.Join(",", c)));

        public void Load(string order, string hiddenIds = null)
        {
            if (!TryParse(order)) TryParse(Columns == 3 ? DefaultOrder3 : DefaultOrder);
            SetHiddenIds(hiddenIds);
            Apply();
        }

        public bool IsHidden(string id) => hidden.Contains(id);
        public string HiddenIds => string.Join(",", Hideable.Select(h => h.id).Where(hidden.Contains));

        private void SetHiddenIds(string ids)
        {
            hidden.Clear();
            foreach (var id in (ids ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()))
                if (tiles.ContainsKey(id) && id != FillId) hidden.Add(id);
        }

        /// <summary>Alle ausgeblendeten Bausteine auf einmal setzen (aus den Einstellungen).</summary>
        public void SetHiddenAll(string ids) { SetHiddenIds(ids); Apply(); }

        public void SetHidden(string id, bool hide)
        {
            if (id == FillId || !tiles.ContainsKey(id) || hidden.Contains(id) == hide) return;
            if (hide) hidden.Add(id); else hidden.Remove(id);
            Apply();
        }

        private bool TryParse(string order)
        {
            var parts = (order ?? "").Split('|');
            if (parts.Length < 2 || parts.Length > MaxColumns) return false;
            var lists = Fit(parts.Select(p => p.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList()).ToList(), Columns).ToArray();
            // ältere Anordnungen kennen „actions“ noch nicht: Steuerung vor den Fortschritt setzen
            if (tiles.ContainsKey("actions") && !lists.Any(l => l.Contains("actions")))
            {
                var host = lists.FirstOrDefault(l => l.Contains("run")) ?? lists[1];
                int at = host.IndexOf("run");
                host.Insert(at < 0 ? host.Count : at, "actions");
            }
            var all = lists.SelectMany(x => x).ToList();
            if (all.Count != tiles.Count || all.Distinct().Count() != all.Count || all.Any(id => !tiles.ContainsKey(id))) return false;
            for (int i = 0; i < Columns; i++) { cols[i].Clear(); cols[i].AddRange(lists[i]); }
            return true;
        }

        /// <summary>Gespeicherte Anordnung auf die gewünschte Spaltenzahl bringen, ohne die Reihenfolge zu verlieren.</summary>
        internal static List<List<string>> Fit(List<List<string>> lists, int columns)
        {
            lists = lists.Select(l => l.ToList()).ToList();
            // weniger Spalten: die überzähligen hängen an die letzte bleibende an (die Ausgabe bleibt unten)
            while (lists.Count > columns)
            {
                var extra = lists[lists.Count - 1];
                lists.RemoveAt(lists.Count - 1);
                var host = lists[lists.Count - 1];
                int at = host.IndexOf(FillId);
                foreach (var id in extra.Where(x => x != FillId)) host.Insert(at < 0 ? host.Count : at++, id);
                if (extra.Contains(FillId)) host.Add(FillId);
            }
            // mehr Spalten: die Ausgabe bekommt die neue Spalte rechts; wo sie schon allein steht, die unteren Kacheln der längsten Spalte
            while (lists.Count < columns)
            {
                var fresh = new List<string>();
                var withOut = lists.FirstOrDefault(l => l.Contains(FillId));
                if (withOut != null && withOut.Count > 1) { withOut.Remove(FillId); fresh.Add(FillId); }
                else
                {
                    var longest = lists.OrderByDescending(l => l.Count(x => x != FillId)).First();
                    int keep = (longest.Count(x => x != FillId) + 1) / 2;
                    var move = longest.Where(x => x != FillId).Skip(keep).ToList();
                    foreach (var id in move) longest.Remove(id);
                    fresh.AddRange(move);
                }
                lists.Add(fresh);
            }
            return lists;
        }

        public void SetFloating(bool on)
        {
            if (Floating == on) return;
            Floating = on;
            Apply();
        }

        private List<string> Visible(int col, string except = null) =>
            cols[col].Where(id => id != except && !hidden.Contains(id) && !(Floating && id == FillId)).ToList();

        public void Apply()
        {
            form.SuspendLayout();
            for (int i = 0; i < Columns; i++)
            {
                var t = tables[i];
                var ids = Visible(i);
                bool fill = ids.Contains(FillId);
                t.SuspendLayout();
                t.Controls.Clear();
                t.RowStyles.Clear();
                t.RowCount = Math.Max(1, ids.Count);
                for (int r = 0; r < ids.Count; r++)
                {
                    t.RowStyles.Add(ids[r] == FillId ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
                    t.Controls.Add(tiles[ids[r]], 0, r);
                }
                if (fill) { t.AutoSize = false; t.Dock = DockStyle.Fill; }
                else { t.Dock = DockStyle.Top; t.AutoSizeMode = AutoSizeMode.GrowAndShrink; t.AutoSize = true; }
                t.ResumeLayout(true);
                UpdateMin(i);
            }
            form.ResumeLayout(true);
        }

        /// <summary>Spalte mit der Ausgabe: rollen, sobald die Ausgabe sonst zu klein würde.</summary>
        private void UpdateMin(int col)
        {
            if (updating) return;
            updating = true;
            try
            {
                var ids = Visible(col);
                var want = Size.Empty;
                if (ids.Contains(FillId))
                {
                    int others = ids.Where(id => id != FillId).Sum(id => tiles[id].Height + tiles[id].Margin.Vertical);
                    int need = others + Theme.Px(230);
                    if (need > Hosts[col].ClientSize.Height) want = new Size(0, need);
                }
                if (Hosts[col].AutoScrollMinSize != want) Hosts[col].AutoScrollMinSize = want;
            }
            finally { updating = false; }
        }

        // ---------------------------------------------------------------------
        //  Ziehen und Ablegen
        // ---------------------------------------------------------------------
        private bool Target(Point screen, string id, out int col, out int index, out Rectangle mark)
        {
            col = index = 0; mark = Rectangle.Empty;
            for (int i = 0; i < Columns; i++)
            {
                var hr = Hosts[i].RectangleToScreen(Hosts[i].ClientRectangle);
                if (!hr.Contains(screen)) continue;
                var ids = Visible(i, id);
                int idx = 0, y = hr.Top + Theme.Px(2);
                foreach (string other in ids)
                {
                    var r = tiles[other].RectangleToScreen(tiles[other].ClientRectangle);
                    if (screen.Y > r.Top + r.Height / 2) { idx++; y = r.Bottom + Theme.Px(4); }
                    else { if (idx == 0) y = r.Top - Theme.Px(6); break; }
                }
                y = Math.Max(hr.Top, Math.Min(hr.Bottom - Theme.Px(4), y));
                col = i; index = idx;
                mark = new Rectangle(hr.Left + Theme.Px(4), y, hr.Width - Theme.Px(12), Theme.Px(4));
                return true;
            }
            return false;
        }

        public bool CanDrop(Point screen) => !Locked && Target(screen, FillId, out _, out _, out _);

        public void ShowMarker(Point screen, string id)
        {
            if (Locked || !Target(screen, id, out _, out _, out Rectangle r)) { HideMarker(); return; }
            marker.Bounds = form.RectangleToClient(r);
            marker.Visible = true;
            marker.BringToFront();
        }

        public void HideMarker() => marker.Visible = false;

        /// <summary>Kachel an die Stelle unter dem Mauszeiger setzen (für das abgekoppelte Fenster).</summary>
        public bool MoveTo(string id, Point screen)
        {
            if (!Target(screen, id, out int col, out int index, out _)) return false;
            Place(id, col, index);
            return true;
        }

        private void Move(string id, int col, int index)
        {
            string before = Serialize();
            Place(id, col, index);
            if (Serialize() == before) return;
            Apply();
            Changed?.Invoke();
        }

        private void Place(string id, int col, int index)
        {
            var visible = Visible(col, id);
            foreach (var c in cols) c.Remove(id);
            if (index >= visible.Count) cols[col].Add(id);
            else cols[col].Insert(cols[col].IndexOf(visible[index]), id);
        }

        public void Reset()
        {
            TryParse(Columns == 3 ? DefaultOrder3 : DefaultOrder);
            SetHiddenIds(DefaultHidden);
            Apply();
            Changed?.Invoke();
        }
    }

    // =========================================================================
    //  Abgekoppelte Ausgabe als eigenes Fenster
    // =========================================================================
    internal sealed class OutputWindow : Form
    {
        public readonly Panel Body, Bar;
        public readonly FlatButton DockButton;

        public OutputWindow(string title)
        {
            Text = title;
            Font = Theme.Regular(9.75f);
            BackColor = Theme.Card;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(Theme.Px(420), Theme.Px(260));
            Size = new Size(Theme.Px(760), Theme.Px(520));
            ShowInTaskbar = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception dx) { Diag.Ignored(dx); }
            Body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Padding = new Padding(Theme.Px(12), 0, Theme.Px(12), Theme.Px(12)) };
            Bar = new Panel { Dock = DockStyle.Top, Height = Theme.Px(50), BackColor = Theme.Card };
            DockButton = new FlatButton("Andocken", ButtonKind.Secondary, 104, 30) { Location = new Point(Theme.Px(12), Theme.Px(10)) };
            Bar.Controls.Add(DockButton);
            Controls.Add(Body);
            Controls.Add(Bar);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.TintTitleBar(Handle);
        }
    }
}
