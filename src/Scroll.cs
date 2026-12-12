using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Schlanke Scrollbalken (neu in 1.8)
    //  Die Rollbalken von Windows lassen sich nicht umgestalten. Deshalb wird das scrollende
    //  Element etwas breiter gemacht als sein sichtbarer Rahmen – der Windows-Balken liegt
    //  dann außerhalb – und ein eigener, schmaler Balken darübergelegt.
    //  Abschaltbar unter Extras › Einstellungen („Schlanke Scrollbalken“).
    // =========================================================================
    internal sealed class SlimScroll : Control
    {
        public readonly bool Vertical;
        public bool OnDark;
        private int total, page, value;
        private bool hover, drag;
        private int grab;

        /// <summary>Der Benutzer hat den Balken bewegt – neuer Wert (0 … Gesamt − Seite).</summary>
        public event Action<int> UserScroll;

        public static int Thickness => Theme.Px(12);

        public SlimScroll(bool vertical)
        {
            Vertical = vertical;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            if (vertical) Width = Thickness; else Height = Thickness;
        }

        public bool Needed => page > 0 && total > page;
        public int Value => value;
        private int Max => Math.Max(0, total - page);
        private int Length => Vertical ? Height : Width;
        private int ThumbLength => Needed ? Math.Max(Theme.Px(28), (int)((long)Length * page / total)) : 0;

        public void Set(int newTotal, int newPage, int newValue)
        {
            newValue = Math.Max(0, Math.Min(newValue, Math.Max(0, newTotal - newPage)));
            if (newTotal == total && newPage == page && newValue == value) return;
            total = newTotal; page = newPage; value = newValue;
            Invalidate();
        }

        private Rectangle Thumb()
        {
            if (!Needed) return Rectangle.Empty;
            int len = Math.Min(ThumbLength, Length), range = Length - len;
            int pos = Max == 0 ? 0 : (int)((long)range * value / Max);
            int thick = hover || drag ? Theme.Px(8) : Theme.Px(5), edge = Theme.Px(2);
            return Vertical ? new Rectangle(Width - thick - edge, pos, thick, len) : new Rectangle(pos, Height - thick - edge, len, thick);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            var t = Thumb();
            if (t.IsEmpty || !Enabled) return;
            Theme.Smooth(g);
            Color c = OnDark ? Color.FromArgb(drag ? 235 : hover ? 175 : 105, Theme.Mint)
                             : drag ? Theme.Primary : hover ? Theme.Muted : Theme.BorderStrong;
            var r = new RectangleF(t.X, t.Y, t.Width, t.Height);
            if (Vertical) r.Inflate(0, -Theme.Px(2)); else r.Inflate(-Theme.Px(2), 0);
            Theme.FillRound(g, c, Color.Empty, r, Math.Min(r.Width, r.Height) / 2f, 0);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Needed) return;
            var t = Thumb();
            int p = Vertical ? e.Y : e.X, start = Vertical ? t.Y : t.X, len = Vertical ? t.Height : t.Width;
            if (p >= start && p < start + len) { drag = true; grab = p - start; Capture = true; Invalidate(); }
            else Raise(value + (p < start ? -page : page));        // Klick neben den Griff: eine Seite weiter
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!drag) return;
            int range = Length - ThumbLength;
            if (range <= 0) return;
            int pos = (Vertical ? e.Y : e.X) - grab;
            Raise((int)((long)Max * Math.Max(0, Math.Min(range, pos)) / range));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!drag) return;
            drag = false; Capture = false; Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Needed) Raise(value - Math.Sign(e.Delta) * Math.Max(1, page / 4));
        }

        private void Raise(int v)
        {
            v = Math.Max(0, Math.Min(Max, v));
            if (v == value) return;
            value = v;
            Invalidate();
            UserScroll?.Invoke(v);
        }
    }

    /// <summary>Rahmen um eine scrollende Fläche (Panel mit AutoScroll): blendet deren Windows-Balken aus und zeigt den schlanken.</summary>
    internal sealed class SlimHost : Panel
    {
        private readonly Panel inner;
        private readonly SlimScroll bar = new SlimScroll(true);
        private readonly Padding basePad;
        private readonly int native = SystemInformation.VerticalScrollBarWidth;
        private int flips;
        private bool pinned;
        private DateTime lastFlip = DateTime.MinValue;

        public SlimHost(Panel inner)
        {
            this.inner = inner;
            Dock = inner.Dock; Margin = inner.Margin; BackColor = inner.BackColor;
            basePad = inner.Padding;
            inner.Dock = DockStyle.None; inner.Margin = Padding.Empty;
            bar.BackColor = BackColor; bar.Visible = false;
            Controls.Add(bar);
            Controls.Add(inner);
            bar.UserScroll += v => { inner.AutoScrollPosition = new Point(0, v); Sync(); };
            Application.Idle += OnIdle;
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); pinned = false; flips = 0; Arrange(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Arrange(); }

        private void Arrange()
        {
            inner.Bounds = new Rectangle(0, 0, Width + native, Height);
            bar.Bounds = new Rectangle(Width - bar.Width, 0, bar.Width, Height);
            Sync();
        }

        private void OnIdle(object sender, EventArgs e) { if (IsHandleCreated && Visible) Sync(); }

        private void Sync()
        {
            if (inner.IsDisposed) return;
            int total = inner.DisplayRectangle.Height, page = inner.ClientSize.Height;
            bool need = inner.VerticalScroll.Visible && total > page;
            // Ohne Balken bleibt der Platz des Windows-Balkens leer, mit Balken nur ein schmaler Streifen für den eigenen
            int slim = SlimScroll.Thickness - Theme.Px(2);
            int right = basePad.Right + (need ? slim : pinned ? native + slim : native);
            if (inner.Padding.Right != right)
            {
                // Grenzfall: mit Balken passt der Inhalt gerade nicht, ohne gerade schon – dann beim Balken bleiben
                var now = DateTime.UtcNow;
                flips = (now - lastFlip).TotalMilliseconds < 400 ? flips + 1 : 0;
                lastFlip = now;
                if (flips > 3) { pinned = true; right = basePad.Right + (need ? slim : native + slim); }
                inner.Padding = new Padding(basePad.Left, basePad.Top, right, basePad.Bottom);
            }
            if (need) bar.Set(total, page, -inner.DisplayRectangle.Y);
            if (bar.Visible != need) { bar.Visible = need; if (need) bar.BringToFront(); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Application.Idle -= OnIdle;
            base.Dispose(disposing);
        }
    }

    /// <summary>Rahmen um ein Textfeld (Ausgabe, Befehlsvorschau): Windows-Balken ausblenden, schlanke Balken zeigen.</summary>
    internal sealed class SlimBox : Panel
    {
        private readonly TextBoxBase box;
        private readonly SlimScroll v = new SlimScroll(true), h = new SlimScroll(false);
        private readonly int nativeW = SystemInformation.VerticalScrollBarWidth, nativeH = SystemInformation.HorizontalScrollBarHeight;
        private static readonly bool Windows = Environment.OSVersion.Platform == PlatformID.Win32NT;
        private bool lastH, lastWrap;

        [StructLayout(LayoutKind.Sequential)]
        private struct ScrollInfo { public int cbSize, fMask, nMin, nMax, nPage, nPos, nTrackPos; }
        [DllImport("user32.dll")] private static extern bool GetScrollInfo(IntPtr hwnd, int bar, ref ScrollInfo si);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
        private const int EM_GETLINECOUNT = 0xBA, EM_GETFIRSTVISIBLELINE = 0xCE, EM_LINESCROLL = 0xB6, WM_HSCROLL = 0x114;

        public SlimBox(TextBoxBase box, bool onDark)
        {
            this.box = box;
            Dock = DockStyle.Fill; BackColor = box.BackColor;
            box.Dock = DockStyle.None;
            v.OnDark = h.OnDark = onDark;
            v.BackColor = h.BackColor = BackColor;
            h.Visible = false;
            Controls.Add(v);
            Controls.Add(h);
            Controls.Add(box);
            v.UserScroll += ScrollV;
            h.UserScroll += ScrollH;
            box.BackColorChanged += (s, e) => { BackColor = v.BackColor = h.BackColor = box.BackColor; };
            Force();
            Application.Idle += OnIdle;
        }

        /// <summary>Waagerechter Balken nur bei der Ausgabe ohne Zeilenumbruch.</summary>
        private bool WantsH => box is RichTextBox r && !r.WordWrap;

        /// <summary>Die Windows-Balken dauerhaft einschalten: sie liegen ohnehin außerhalb, und die Textbreite ändert sich dann nie.</summary>
        private void Force()
        {
            lastWrap = box.WordWrap;
            if (!Windows || !(box is RichTextBox r)) return;
            var want = r.WordWrap ? RichTextBoxScrollBars.ForcedVertical : RichTextBoxScrollBars.ForcedBoth;
            if (r.ScrollBars != want) r.ScrollBars = want;
        }

        protected override void OnBackColorChanged(EventArgs e) { base.OnBackColorChanged(e); if (box != null && box.BackColor != BackColor) box.BackColor = BackColor; }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Arrange(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Arrange(); }

        private void Arrange()
        {
            int t = SlimScroll.Thickness;
            bool wh = WantsH;
            lastH = wh;
            box.Bounds = new Rectangle(Point.Empty, BoxSize());
            v.Bounds = new Rectangle(Width - t, 0, t, Height);
            h.Bounds = new Rectangle(0, Height - t, Math.Max(0, Width - t), t);
            if (h.Visible != wh) h.Visible = wh;
            v.BringToFront();
            if (wh) h.BringToFront();
            Sync();
        }

        /// <summary>Größe des Textfelds: die Windows-Balken liegen unter den eigenen Streifen bzw. außerhalb des Rahmens.</summary>
        private Size BoxSize()
        {
            int t = SlimScroll.Thickness;
            bool nv = true, nh = lastH;
            if (!Windows)
            {
                // Mono blendet seine Balken nur bei Bedarf ein – nur dann Platz dafür zugeben
                nv = MonoV?.GetValue(box) is ScrollBar a && a.Visible;
                nh = lastH && MonoH?.GetValue(box) is ScrollBar b && b.Visible;
            }
            return new Size(Math.Max(10, Width - t + (nv ? nativeW : 0)), Math.Max(10, lastH ? Height - t + (nh ? nativeH : 0) : Height));
        }

        private void OnIdle(object sender, EventArgs e)
        {
            if (!IsHandleCreated || !Visible || box.IsDisposed) return;
            if (box.WordWrap != lastWrap) Force();
            if (WantsH != lastH) Arrange(); else Sync();
        }

        // --- Stand lesen ---------------------------------------------------------
        private static readonly FieldInfo MonoV = typeof(TextBoxBase).GetField("vscroll", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo MonoH = typeof(TextBoxBase).GetField("hscroll", BindingFlags.Instance | BindingFlags.NonPublic);

        private void Sync()
        {
            if (!box.IsHandleCreated) return;
            try
            {
                if (Windows)
                {
                    int lines = (int)SendMessage(box.Handle, EM_GETLINECOUNT, IntPtr.Zero, IntPtr.Zero);
                    int first = (int)SendMessage(box.Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
                    int visible = Math.Max(1, box.ClientSize.Height / Math.Max(1, box.Font.Height));
                    v.Set(lines, visible, first);
                    if (h.Visible)
                    {
                        var si = new ScrollInfo { cbSize = Marshal.SizeOf(typeof(ScrollInfo)), fMask = 0x17 };      // SIF_ALL
                        if (GetScrollInfo(box.Handle, 0, ref si)) h.Set(si.nMax - si.nMin + 1, si.nPage, si.nPos - si.nMin);
                        else h.Set(0, 0, 0);
                    }
                }
                else
                {
                    var size = BoxSize();
                    if (box.Size != size) box.Size = size;
                    Read(MonoV?.GetValue(box) as ScrollBar, v);
                    if (h.Visible) Read(MonoH?.GetValue(box) as ScrollBar, h);
                }
            }
            catch (Exception dx) { Diag.Ignored(dx); }
        }

        private static void Read(ScrollBar sb, SlimScroll target)
        {
            if (sb == null || !sb.Visible || !sb.Enabled) { target.Set(0, 0, 0); return; }
            target.Set(sb.Maximum - sb.Minimum + 1, sb.LargeChange, sb.Value - sb.Minimum);
        }

        // --- bewegen -------------------------------------------------------------
        private void ScrollV(int value)
        {
            try
            {
                if (Windows)
                {
                    int first = (int)SendMessage(box.Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
                    if (value != first) SendMessage(box.Handle, EM_LINESCROLL, IntPtr.Zero, new IntPtr(value - first));
                }
                else Write(MonoV?.GetValue(box) as ScrollBar, value);
            }
            catch (Exception dx) { Diag.Ignored(dx); }
        }

        private void ScrollH(int value)
        {
            try
            {
                if (Windows) SendMessage(box.Handle, WM_HSCROLL, new IntPtr(4 | (Math.Min(value, 0xFFFF) << 16)), IntPtr.Zero);     // SB_THUMBPOSITION
                else Write(MonoH?.GetValue(box) as ScrollBar, value);
            }
            catch (Exception dx) { Diag.Ignored(dx); }
        }

        private static void Write(ScrollBar sb, int value)
        {
            if (sb == null) return;
            sb.Value = Math.Max(sb.Minimum, Math.Min(sb.Maximum - sb.LargeChange + 1, sb.Minimum + value));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Application.Idle -= OnIdle;
            base.Dispose(disposing);
        }
    }
}
