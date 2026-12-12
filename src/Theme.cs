using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RobocopyUI
{
    /// <summary>HPC-Farben (aus highlight-pc.de) und Zeichenhilfen.</summary>
    internal static class Theme
    {
        private static Color Hex(string h) => ColorTranslator.FromHtml(h);

        public static Color Dark, DarkDeep, Primary, PrimaryHover, PrimaryPressed, Heading, Text, Muted, Border, BorderStrong, Surface, Soft, Mint, ConsoleText, Card;
        public static Color Accent = Hex("#e3262f"), AccentHover = Hex("#c81f27");      // roter Puls im Logo
        public static Color Success, Warning, Error, Disabled, DangerSoft;
        public static Color ModeMove, ModeMoveSoft, ModeSync, ModeSyncSoft;     // Bernstein (Verschieben), Violett (Synchronisieren)
        public static Color ModeTwoWay, ModeTwoWaySoft;                         // Blau, im Design Ozean Petrol (Abgleichen)
        public static bool PopupsRounded;                                       // Windows 11 rundet die Menüs selbst
        public static bool IsDark;
        public static string Design = "HPC";

        // Designs (ab 1.7): je eine helle und eine dunkle Palette.
        // Reihenfolge: Dark, DarkDeep, Primary, Hover, Pressed, Heading, Text, Muted, Border, BorderStrong, Surface, Soft, Mint, ConsoleText, Card
        public static readonly string[] Designs = { "HPC", "Ozean", "Graphit" };
        public static readonly string[] DesignNames = { "HPC Grün", "Ozean (Blau)", "Graphit (Grau)" };
        private static readonly string[][] Palettes =
        {
            new[] { "0b3a31 072a23 3da592 34917f 2b7a68 0b3a31 2c4a40 5b6b75 dce5e0 b9cbc3 f4f8f6 e9f5f1 9fe0d2 d9ede7 ffffff",
                    "0a2f28 08201b 3da592 4ab5a1 2f8f7c e4f2ee c5d6d0 8da19a 2a3a35 40564f 0f1715 1c3831 9fe0d2 d9ede7 18221f" },
            new[] { "0c3152 08223a 2f7fc1 2a70aa 235f91 0c3152 2b4157 5b6876 dbe4ec b7c8d8 f4f7fa e7f0f9 a9d2f3 dbe9f5 ffffff",
                    "0b2a45 081c2f 3b8fd4 4c9ee0 2f78b5 e3eef8 c4d3e0 8a9bab 28384a 3d5269 0e151c 1a3249 a9d2f3 dbe9f5 16202a" },
            new[] { "2d3239 1d2126 54707f 496370 3e5560 262b31 3a4249 646d75 dfe2e5 bcc3c9 f5f6f7 eaeef1 c3d3dc e3e8ec ffffff",
                    "24282e 16191d 6f93a6 80a3b5 5d7f91 e8ebee c9cfd4 8f989f 30363c 485058 101214 24313a c3d3dc e3e8ec 1a1d21" },
        };

        static Theme() { Apply("HPC", false); }

        /// <summary>Design und Hell/Dunkel festlegen – vor dem Aufbau der Fenster aufrufen.</summary>
        public static void Apply(string design, bool dark)
        {
            int d = Math.Max(0, Array.IndexOf(Designs, design ?? "HPC"));
            Design = Designs[d]; IsDark = dark;
            var c = Palettes[d][dark ? 1 : 0].Split(' ').Select(h => Hex("#" + h)).ToArray();
            Dark = c[0]; DarkDeep = c[1]; Primary = c[2]; PrimaryHover = c[3]; PrimaryPressed = c[4]; Heading = c[5]; Text = c[6]; Muted = c[7];
            Border = c[8]; BorderStrong = c[9]; Surface = c[10]; Soft = c[11]; Mint = c[12]; ConsoleText = c[13]; Card = c[14];
            Success = Hex(dark ? "#4ccf87" : "#0a7a3d"); Warning = Hex(dark ? "#f0a83c" : "#c77700"); Error = Hex(dark ? "#ff7a73" : "#b3261e");
            Disabled = Hex(dark ? "#5d6b66" : "#a9b8b2"); DangerSoft = Hex(dark ? "#3a2020" : "#fdf0f0");
            ModeMove = Hex(dark ? "#e79a45" : "#d9822b"); ModeMoveSoft = Hex(dark ? "#35281a" : "#fdf3e6");
            ModeSync = Hex(dark ? "#a48ae8" : "#7a5ac8"); ModeSyncSoft = Hex(dark ? "#2a2440" : "#f2eefb");
            // Abgleichen: Blau, damit es sich klar vom grünen Kopieren abhebt; im blauen Design „Ozean“ stattdessen Petrol.
            if (Design == "Ozean") { ModeTwoWay = Hex(dark ? "#3fb8ad" : "#0e8f86"); ModeTwoWaySoft = Hex(dark ? "#17302e" : "#e6f6f4"); }
            else { ModeTwoWay = Hex(dark ? "#5c9cf0" : "#2563c9"); ModeTwoWaySoft = Hex(dark ? "#1a2a40" : "#e8f0fc"); }
        }

        public static Color ConsoleColor(LineKind k)
        {
            switch (k)
            {
                case LineKind.Dim: return Hex("#7f9c94");
                case LineKind.Header: return Color.White;
                case LineKind.Info: return Hex("#9fe0d2");
                case LineKind.Dir: return Hex("#6fd0bd");
                case LineKind.File: return Hex("#eef7f4");
                case LineKind.Ok: return Hex("#62d98f");
                case LineKind.Warn: return Hex("#ffc061");
                case LineKind.Error: return Hex("#ff7a73");
                case LineKind.Delete: return Hex("#ff9e80");
                default: return ConsoleText;
            }
        }

        public static float Scale = 1f;
        public static int Px(double v) => (int)Math.Round(v * Scale);

        /// <summary>Nur für Bildschirmprüfungen ohne Windows: Schriften wie bei höherer Skalierung vergrößern (sonst immer 1).</summary>
        internal static float FontZoom = 1f;

        public static Font Regular(float size) => new Font("Segoe UI", size * FontZoom, FontStyle.Regular);

        public static Font SemiBold(float size)
        {
            size *= FontZoom;
            try
            {
                var f = new Font("Segoe UI Semibold", size);
                if (f.Name == "Segoe UI Semibold") return f;
                f.Dispose();
            }
            catch { }
            return new Font("Segoe UI", size, FontStyle.Bold);
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void FillRound(Graphics g, Color fill, Color border, RectangleF r, float radius, float borderWidth = 1f)
        {
            using var path = RoundRect(r, radius);
            using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            if (borderWidth > 0 && border != Color.Empty)
                using (var pen = new Pen(border, borderWidth)) g.DrawPath(pen, path);
        }

        public static Color ParentBack(Control c)
        {
            for (var p = c.Parent; p != null; p = p.Parent)
                if (p.BackColor.A == 255) return p.BackColor;
            return Surface;
        }

        // Fensterrahmen unter Windows 11 in HPC-Grün einfärben (Windows 10 ignoriert das)
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        /// <summary>Im Dunkelmodus dunkle Rollbalken (Windows 10 ab 1809); sonst ohne Wirkung.</summary>
        public static void DarkScroll(Control c)
        {
            if (!IsDark || Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            void Set() { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } }
            if (c.IsHandleCreated) Set(); else c.HandleCreated += (s, e) => Set();
        }

        /// <summary>Aufklappmenü mit runden Ecken (Windows 11); ältere Windows-Versionen lehnen das ab und bleiben eckig.</summary>
        public static void RoundPopup(IntPtr hwnd)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            try
            {
                int round = 2;                                                  // DWMWCP_ROUND
                PopupsRounded = DwmSetWindowAttribute(hwnd, 33, ref round, 4) == 0;   // DWMWA_WINDOW_CORNER_PREFERENCE
                if (!PopupsRounded) return;
                int border = BorderStrong.R | (BorderStrong.G << 8) | (BorderStrong.B << 16);
                DwmSetWindowAttribute(hwnd, 34, ref border, 4);                 // DWMWA_BORDER_COLOR
            }
            catch { }
        }

        /// <summary>Textbreite ohne die „&amp;“-Sonderbehandlung von Windows („Copy&amp;Sync“ wurde sonst zu schmal gemessen).</summary>
        public static Size Measure(string text, Font font) =>
            TextRenderer.MeasureText(text ?? "", font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

        public static void TintTitleBar(IntPtr hwnd)
        {
            try
            {
                int caption = Dark.R | (Dark.G << 8) | (Dark.B << 16);
                int text = 0x00FFFFFF;
                DwmSetWindowAttribute(hwnd, 35, ref caption, 4); // DWMWA_CAPTION_COLOR
                DwmSetWindowAttribute(hwnd, 36, ref text, 4);    // DWMWA_TEXT_COLOR
                DwmSetWindowAttribute(hwnd, 34, ref caption, 4); // DWMWA_BORDER_COLOR
            }
            catch { }
        }
    }

    // =========================================================================
    //  Kopfleiste mit Logo
    // =========================================================================
    internal sealed class HeaderPanel : Panel
    {
        private readonly Image logo;
        private readonly string title, subtitle;
        private readonly Font titleFont = Theme.SemiBold(15f), subFont = Theme.Regular(9.5f), badgeFont = Theme.SemiBold(8f);
        public string Badge = "";
        /// <summary>Zweite, auffällige Marke (z. B. „Administrator“).</summary>
        public string Badge2 = "";

        public HeaderPanel(Image logo, string title, string subtitle)
        {
            this.logo = logo; this.title = title; this.subtitle = L.T(subtitle);
            DoubleBuffered = true; ResizeRedraw = true;
            Dock = DockStyle.Top;
            Height = Theme.Px(78);
            BackColor = Theme.Dark;
        }

        /// <summary>Rechtes Ende von Logo, Titel und Marken – mit oder ohne Untertitel (für den Fortschritt rechts daneben).</summary>
        public int ContentRight(bool withSubtitle)
        {
            int x = Theme.Px(22);
            if (logo != null) { int h = Theme.Px(54); x += (int)(logo.Width * (h / (float)logo.Height)) + Theme.Px(22); }
            x += Theme.Px(20);
            int right = x + Theme.Measure(title, titleFont).Width;
            if (!string.IsNullOrEmpty(Badge))
            {
                right += Theme.Px(14) + Theme.Measure(Badge, badgeFont).Width + Theme.Px(12);
                if (!string.IsNullOrEmpty(Badge2)) right += Theme.Px(8) + Theme.Measure(Badge2, badgeFont).Width + Theme.Px(14);
            }
            if (withSubtitle) right = Math.Max(right, x + Theme.Px(1) + Theme.Measure(subtitle, subFont).Width);
            return right;
        }

        /// <summary>Klick auf den Hell/Dunkel-Schalter rechts im Kopf.</summary>
        public event EventHandler ThemeClick;
        private bool hotToggle;
        private Rectangle ToggleRect => new Rectangle(Width - Theme.Px(64), (Height - Theme.Px(3) - Theme.Px(36)) / 2, Theme.Px(36), Theme.Px(36));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hot = ToggleRect.Contains(e.Location);
            if (hot != hotToggle) { hotToggle = hot; Cursor = hot ? Cursors.Hand : Cursors.Default; Invalidate(ToggleRect); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hotToggle) { hotToggle = false; Cursor = Cursors.Default; Invalidate(ToggleRect); } }
        protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); if (e.Button == MouseButtons.Left && ToggleRect.Contains(e.Location)) ThemeClick?.Invoke(this, EventArgs.Empty); }

        /// <summary>Sonne (im Dunkelmodus: wechselt zu Hell) bzw. Mond (im Hellmodus: wechselt zu Dunkel).</summary>
        private void DrawToggle(Graphics g)
        {
            var r = ToggleRect;
            Theme.Smooth(g);
            Theme.FillRound(g, Color.FromArgb(hotToggle ? 70 : 36, Theme.Mint), Color.FromArgb(120, Theme.Mint), r, r.Height / 2f);
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, u = Theme.Px(1);
            using var br = new SolidBrush(Color.White);
            if (Theme.IsDark)
            {
                g.FillEllipse(br, cx - 5 * u, cy - 5 * u, 10 * u, 10 * u);
                using var pen = new Pen(Color.White, 1.6f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4;
                    g.DrawLine(pen, cx + (float)Math.Cos(a) * 7.5f * u, cy + (float)Math.Sin(a) * 7.5f * u, cx + (float)Math.Cos(a) * 10 * u, cy + (float)Math.Sin(a) * 10 * u);
                }
            }
            else
            {
                using var moon = new GraphicsPath();
                moon.AddEllipse(cx - 8 * u, cy - 8 * u, 16 * u, 16 * u);
                using var cut = new GraphicsPath();
                cut.AddEllipse(cx - 3 * u, cy - 11 * u, 15 * u, 15 * u);
                using var reg = new Region(moon);
                reg.Exclude(cut);
                g.FillRegion(br, reg);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var br = new LinearGradientBrush(ClientRectangle, Theme.Dark, Theme.DarkDeep, LinearGradientMode.Horizontal))
                g.FillRectangle(br, ClientRectangle);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            int x = Theme.Px(22);
            if (logo != null)
            {
                int h = Theme.Px(54);
                int w = (int)(logo.Width * (h / (float)logo.Height));
                g.DrawImage(logo, new Rectangle(x, (Height - h) / 2 - Theme.Px(1), w, h));
                x += w + Theme.Px(22);
            }
            using (var pen = new Pen(Color.FromArgb(70, Theme.Mint), 1f))
                g.DrawLine(pen, x, Theme.Px(18), x, Height - Theme.Px(18));
            x += Theme.Px(20);
            var ts = Theme.Measure(title, titleFont);
            int ty = (Height - ts.Height - Theme.Px(18)) / 2;
            TextRenderer.DrawText(g, title, titleFont, new Point(x, ty), Color.White, TextFormatFlags.NoPrefix);
            if (!string.IsNullOrEmpty(Badge))
            {
                var bs = Theme.Measure(Badge, badgeFont);
                var br = new RectangleF(x + ts.Width + Theme.Px(14), ty + (ts.Height - Theme.Px(18)) / 2f + Theme.Px(1), bs.Width + Theme.Px(12), Theme.Px(18));
                Theme.Smooth(g);
                Theme.FillRound(g, Color.FromArgb(40, Theme.Mint), Color.FromArgb(110, Theme.Mint), br, Theme.Px(9));
                TextRenderer.DrawText(g, Badge, badgeFont, Rectangle.Round(br), Theme.Mint,
                    TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                if (!string.IsNullOrEmpty(Badge2))
                {
                    var amber = Color.FromArgb(255, 192, 97);
                    var b2 = Theme.Measure(Badge2, badgeFont);
                    var r2 = new RectangleF(br.Right + Theme.Px(8), br.Y, b2.Width + Theme.Px(14), br.Height);
                    Theme.FillRound(g, Color.FromArgb(50, amber), Color.FromArgb(170, amber), r2, Theme.Px(9));
                    TextRenderer.DrawText(g, Badge2, badgeFont, Rectangle.Round(r2), amber,
                        TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                }
            }
            // rechts kann der Fortschritt sitzen: Untertitel nur ganz oder gar nicht (nie angeschnitten oder überdeckt)
            int subRight = Width - Theme.Px(80);
            foreach (Control c in Controls) if (c.Visible) subRight = Math.Min(subRight, c.Left - Theme.Px(16));
            if (x + Theme.Px(1) + Theme.Measure(subtitle, subFont).Width <= subRight)
                TextRenderer.DrawText(g, subtitle, subFont, new Point(x + Theme.Px(1), ty + ts.Height - Theme.Px(2)), Theme.Mint, TextFormatFlags.NoPrefix);
            using (var accent = new SolidBrush(Theme.Accent))
                g.FillRectangle(accent, 0, Height - Theme.Px(3), Width, Theme.Px(3));
            DrawToggle(g);
        }
    }

    // =========================================================================
    //  Karte (weiß, abgerundet, mit Titel)
    // =========================================================================
    /// <summary>Kachel mit eigenem ✕ zum Ausblenden (sichtbar, solange die Kacheln nicht fixiert sind).</summary>
    internal interface ITileChrome
    {
        bool Editable { get; set; }
        event Action HideRequested;
    }

    /// <summary>
    /// Tatsächliche Höhe eines Inhalts: Unterkante des letzten sichtbaren Elements.
    /// Windows rechnet die Wunschgröße verschachtelter Raster (TableLayoutPanel, FlowLayoutPanel) teils für eine
    /// schmalere Breite oder für die ganze, eigentlich rollende Seite – daraus entstand der Leerraum unter den Kacheln.
    /// Gemessen wird deshalb, wo die Elemente nach dem Anordnen wirklich liegen.
    /// </summary>
    internal static class TileFit
    {
        public static int Extent(Control c, Action<Control> seen = null)
        {
            bool box = c.AutoSize && c.Controls.Count > 0
                       && (c is TableLayoutPanel || c is FlowLayoutPanel || c.GetType() == typeof(Panel))
                       && !(c is ScrollableControl sc && sc.AutoScroll);
            if (!box) return c.Height;
            seen?.Invoke(c);
            bool grid = c is TableLayoutPanel || c is FlowLayoutPanel;   // dort zählen die Außenabstände mit
            int bottom = 0; bool any = false;
            foreach (Control ch in c.Controls)
            {
                if (!ch.Visible) continue;
                any = true;
                bottom = Math.Max(bottom, ch.Top + Extent(ch, seen) + (grid ? ch.Margin.Bottom : 0));
            }
            if (!any) return c.Height;
            int e = bottom + c.Padding.Bottom;
            // zu groß gerechnetes Raster auf seinen Inhalt begrenzen, sonst übermalt es den Rand der Kachel
            if (c.MaximumSize.Height != e) c.MaximumSize = new Size(c.MaximumSize.Width, e);
            return e;
        }
    }

    internal sealed class Card : Panel, ITileChrome
    {
        private readonly string title;
        private readonly Font titleFont = Theme.SemiBold(10.5f), chromeFont = Theme.Regular(9f);
        private bool editable, hotClose;
        private readonly Padding basePad;

        /// <summary>Rechtes Ende des Titels – dahinter sitzt der Hilfe-Punkt.</summary>
        public int TitleRight => Theme.Px(25) + (title == null ? 0 : Theme.Measure(title, titleFont).Width);

        /// <summary>Eigenes Dashboard: ⠿ und ✕ zeigen, solange die Kacheln nicht fixiert sind.</summary>
        public bool Editable
        {
            get => editable;
            set
            {
                if (editable == value) return;
                editable = value;
                // ohne Titel sitzen die Knöpfe rechts neben dem Inhalt
                if (title == null) Padding = value ? new Padding(basePad.Left, basePad.Top, basePad.Right + Theme.Px(22), basePad.Bottom) : basePad;
                Invalidate();
                EditableChanged?.Invoke();
            }
        }
        public event Action EditableChanged;
        public event Action HideRequested;
        /// <summary>Strich an der Unterkante: nur, wo sich die Höhe ziehen lässt.</summary>
        public bool BottomGrip { get; set; } = true;

        public Card(string title, bool fill = false)
        {
            this.title = L.T(title);
            DoubleBuffered = true; ResizeRedraw = true;
            BackColor = Theme.Surface;
            Dock = DockStyle.Fill;
            Padding = basePad = new Padding(Theme.Px(16), title == null ? Theme.Px(14) : Theme.Px(42), Theme.Px(16), Theme.Px(14));
            Margin = new Padding(0, 0, 0, Theme.Px(12));
            if (!fill) { AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; fit = true; }
        }

        // ---- Höhe = Inhalt: kein Leerraum unter dem letzten Element, auf jedem Rechner gleich ----
        private readonly bool fit;
        private bool fitQueued;
        private int fitH;
        private readonly HashSet<Control> watched = new HashSet<Control>();

        /// <summary>Gemessene Höhe (0 = noch nicht gemessen).</summary>
        internal int FittedHeight => fitH;

        /// <summary>Höhe neu messen, sobald die Anordnung fertig ist.</summary>
        public void RequestFit()
        {
            if (!fit || fitQueued || IsDisposed || !IsHandleCreated) return;
            fitQueued = true;
            BeginInvoke((Action)Fit);
        }

        /// <summary>Höhe sofort messen (nach dem Anordnen).</summary>
        public void Fit()
        {
            fitQueued = false;
            if (!fit || IsDisposed || !Visible) return;
            int bottom = 0;
            foreach (Control c in Controls)
                if (c.Visible) bottom = Math.Max(bottom, c.Top + TileFit.Extent(c, Watch));
            if (bottom <= 0) return;
            int want = bottom + Padding.Bottom;
            if (want == fitH) return;
            fitH = want;
            // Mindest- und Höchstmaß gleich: AutoSize kann die Kachel weder größer noch kleiner rechnen
            if (want < MinimumSize.Height) MinimumSize = new Size(0, want);
            MaximumSize = new Size(0, want);
            MinimumSize = new Size(0, want);
        }

        /// <summary>Jedes Raster im Inhalt meldet, wenn es sich neu anordnet (Reiter gewechselt, Text umgebrochen …).</summary>
        private void Watch(Control c)
        {
            if (!watched.Add(c)) return;
            c.Layout += (s, e) => RequestFit();
            c.VisibleChanged += (s, e) => RequestFit();
        }

        protected override void OnControlAdded(ControlEventArgs e) { base.OnControlAdded(e); Watch(e.Control); }
        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); RequestFit(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); RequestFit(); }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); RequestFit(); }

        private Rectangle CloseRect => title == null
            ? new Rectangle(Width - Theme.Px(30), Theme.Px(8), Theme.Px(22), Theme.Px(22))
            : new Rectangle(Width - Theme.Px(34), Theme.Px(12), Theme.Px(22), Theme.Px(22));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hot = editable && CloseRect.Contains(e.Location);
            if (hot != hotClose) { hotClose = hot; Invalidate(CloseRect); }
            if (hot) Cursor = Cursors.Hand;
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hotClose) { hotClose = false; Invalidate(CloseRect); } }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (editable && e.Button == MouseButtons.Left && CloseRect.Contains(e.Location)) HideRequested?.Invoke();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            Theme.FillRound(g, Theme.Card, Theme.Border, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Px(10));
            if (title != null)
            {
                using (var b = new SolidBrush(Theme.Primary))
                    g.FillRectangle(b, Theme.Px(16), Theme.Px(15), Theme.Px(3), Theme.Px(17));
                TextRenderer.DrawText(g, title, titleFont, new Point(Theme.Px(25), Theme.Px(13)), Theme.Heading, TextFormatFlags.NoPrefix);
            }
            if (editable)
                DrawChrome(g, CloseRect, hotClose, chromeFont, title == null);
            if (editable && BottomGrip)
            {
                // Griff an der Unterkante: hier lässt sich die Kachel höher oder flacher ziehen
                using var pen = new Pen(Theme.BorderStrong, Theme.Px(1.5));
                float cx = Width / 2f, by = Height - Theme.Px(6);
                g.DrawLine(pen, cx - Theme.Px(12), by, cx + Theme.Px(12), by);
            }
        }

        /// <summary>⠿ (verschieben) und ✕ (ausblenden) – auch für die Fortschrittskachel.</summary>
        internal static void DrawChrome(Graphics g, Rectangle close, bool hot, Font font, bool stacked = false)
        {
            // ohne Titel: Griff unter dem ✕, damit der Inhalt seine Breite behält
            var grip = stacked ? new Rectangle(close.X, close.Bottom + Theme.Px(2), close.Width, close.Height)
                               : new Rectangle(close.X - close.Width - Theme.Px(2), close.Y, close.Width, close.Height);
            var c = TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            if (hot) Theme.FillRound(g, Theme.Soft, Color.Empty, close, close.Height / 2f, 0);
            // Griff: 2 × 3 Punkte
            using (var b = new SolidBrush(Theme.Muted))
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 2; j++)
                        g.FillEllipse(b, grip.X + grip.Width / 2f - Theme.Px(4) + j * Theme.Px(5), grip.Y + grip.Height / 2f - Theme.Px(6) + i * Theme.Px(5), Theme.Px(2.6), Theme.Px(2.6));
            TextRenderer.DrawText(g, "✕", font, close, hot ? Theme.Error : Theme.Muted, c);
        }
    }

    // =========================================================================
    //  Schaltflächen
    // =========================================================================
    internal enum ButtonKind { Primary, Secondary, Danger, Ghost }

    internal sealed class FlatButton : Button
    {
        private ButtonKind kind;
        /// <summary>Art nachträglich ändern (z. B. „Entfernen“ rot, danach „Schließen“ normal).</summary>
        public ButtonKind Kind
        {
            get => kind;
            set { kind = value; Font = kind == ButtonKind.Primary || kind == ButtonKind.Danger ? Theme.SemiBold(10f) : Theme.Regular(9.75f); Invalidate(); }
        }
        private bool hover, down, emphasis;
        /// <summary>Hebt eine normale Schaltfläche in der Hausfarbe hervor (z. B. „Vorschau“ beim Synchronisieren).</summary>
        public bool Emphasis
        {
            get => emphasis;
            set { if (emphasis == value) return; emphasis = value; Invalidate(); }
        }

        public FlatButton(string text, ButtonKind kind, int minWidth = 96, int height = 34)
        {
            this.kind = kind;
            Text = L.T(text);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseMnemonic = false;
            Cursor = Cursors.Hand;
            AutoSize = true;
            Font = kind == ButtonKind.Primary || kind == ButtonKind.Danger ? Theme.SemiBold(10f) : Theme.Regular(9.75f);
            Padding = new Padding(Theme.Px(12), 0, Theme.Px(12), 0);
            MinimumSize = new Size(Theme.Px(minWidth), Theme.Px(height));
            Margin = new Padding(Theme.Px(3), Theme.Px(3), Theme.Px(6), Theme.Px(3));
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { hover = down = false; Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var parent = Theme.ParentBack(this);
            g.Clear(parent);
            Theme.Smooth(g);
            Color bg, fg, border;
            switch (kind)
            {
                case ButtonKind.Primary:
                    bg = !Enabled ? Theme.Disabled : down ? Theme.PrimaryPressed : hover ? Theme.PrimaryHover : Theme.Primary;
                    fg = Color.White; border = bg; break;
                case ButtonKind.Danger:
                    bg = !Enabled ? Theme.Card : down || hover ? Theme.AccentHover : Theme.Accent;
                    fg = Enabled ? Color.White : Theme.Disabled; border = Enabled ? bg : Theme.Border; break;
                case ButtonKind.Ghost:
                    bg = Enabled && (hover || down) ? Theme.Soft : parent;
                    fg = Enabled ? Theme.PrimaryPressed : Theme.Disabled; border = bg; break;
                default:
                    bg = !Enabled ? Theme.Card : down ? Theme.Border : hover ? Theme.Soft : Theme.Card;
                    fg = Enabled ? Theme.Heading : Theme.Disabled;
                    border = Enabled && hover ? Theme.Primary : Theme.BorderStrong;
                    if (emphasis && Enabled) { bg = down ? Theme.Border : Theme.Soft; fg = Theme.PrimaryPressed; border = Theme.Primary; }
                    break;
            }
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, bg, border, r, Theme.Px(7));
            if (Focused && ShowFocusCues)
            {
                var fr = RectangleF.Inflate(r, -Theme.Px(2.5), -Theme.Px(2.5));
                using var path = Theme.RoundRect(fr, Theme.Px(5));
                using var pen = new Pen(kind == ButtonKind.Primary || kind == ButtonKind.Danger ? Color.FromArgb(180, Color.White) : Theme.Primary, 1f) { DashStyle = DashStyle.Dot };
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    // =========================================================================
    //  Eingabefeld mit abgerundetem Rahmen (für TextBox / NumericUpDown)
    // =========================================================================
    internal sealed class FieldBox : Panel
    {
        private bool focused;
        public Control Inner { get; }

        public FieldBox(Control inner, int width = 0)
        {
            Inner = inner;
            DoubleBuffered = true; ResizeRedraw = true;
            BackColor = Theme.Card;
            inner.Font = Theme.Regular(10f);
            inner.ForeColor = Theme.Text;
            inner.BackColor = Theme.Card;
            if (inner is TextBox tb) tb.BorderStyle = BorderStyle.None;
            if (inner is NumericUpDown nu) nu.BorderStyle = BorderStyle.None;
            int innerH = inner.PreferredSize.Height;
            int h = Theme.Px(34);
            int top = Math.Max(Theme.Px(4), (h - innerH) / 2);
            Padding = new Padding(Theme.Px(10), top, inner is NumericUpDown ? Theme.Px(3) : Theme.Px(10), 0);
            inner.Dock = DockStyle.Top;
            Controls.Add(inner);
            Height = h;
            if (width > 0) { Width = Theme.Px(width); Anchor = AnchorStyles.Left; }
            else Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Margin = new Padding(Theme.Px(3), Theme.Px(4), Theme.Px(3), Theme.Px(4));
            inner.GotFocus += (s, e) => { focused = true; Invalidate(); };
            inner.LostFocus += (s, e) => { focused = false; Invalidate(); };
            Cursor = Cursors.IBeam;
        }

        protected override void OnClick(EventArgs e) { Inner.Focus(); base.OnClick(e); }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Inner.BackColor = Enabled ? Theme.Card : Theme.Surface;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            var fill = Enabled ? Theme.Card : Theme.Surface;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, fill, focused ? Theme.Primary : Theme.BorderStrong, r, Theme.Px(7), focused ? 1.6f : 1f);
        }
    }

    // =========================================================================
    //  Auswahlfeld (Dropdown) im Stil der Textfelder – neu in 1.6.2.
    //  Das Windows-Standardfeld sah im flachen Stil wie ein Hinweistext aus; dieses zeichnet Rahmen und Pfeil selbst
    //  und klappt eine Liste im HPC-Stil auf. Bedienung: Klick, Leertaste/Enter/F4, Pfeiltasten wechseln direkt.
    // =========================================================================
    internal sealed class HpcCombo : Control
    {
        public List<string> Items { get; } = new List<string>();
        public event EventHandler SelectedIndexChanged;
        private int selected = -1;
        private bool hover, open;
        private ContextMenuStrip list;
        private DateTime closedAt = DateTime.MinValue;

        public HpcCombo(int height = 32)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Height = Theme.Px(height);
            Font = Theme.Regular(9.75f);
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
        }

        public int SelectedIndex
        {
            get => selected;
            set
            {
                if (value >= Items.Count) value = Items.Count - 1;
                if (value < -1) value = -1;
                if (selected == value) return;
                selected = value;
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string SelectedText => selected >= 0 && selected < Items.Count ? Items[selected] : "";

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            bool active = Enabled && (Focused || open || hover);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, Enabled ? Theme.Card : Theme.Surface, active ? Theme.Primary : Theme.BorderStrong, r, Theme.Px(7), Focused || open ? 1.6f : 1f);

            int btn = Theme.Px(34);
            var text = new Rectangle(Theme.Px(11), 0, Math.Max(0, Width - btn - Theme.Px(13)), Height);
            TextRenderer.DrawText(g, L.T(SelectedText), Font, text, Enabled ? Theme.Text : Theme.Disabled,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            // Trennstrich und Pfeil – daran erkennt man das Feld als Auswahl
            using (var sep = new Pen(Theme.Border))
                g.DrawLine(sep, Width - btn, Theme.Px(7), Width - btn, Height - Theme.Px(8));
            float cx = Width - btn / 2f, cy = Height / 2f + (open ? -Theme.Px(1) : Theme.Px(1)), w = Theme.Px(5), h = Theme.Px(3) * (open ? -1 : 1);
            using (var pen = new Pen(Enabled ? Theme.Primary : Theme.Disabled, Theme.Px(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(cx - w, cy - h), new PointF(cx, cy + h), new PointF(cx + w, cy - h) });
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            // Ein Klick auf das Feld schließt die offene Liste (das Menü schließt sich dabei von selbst) – dann nicht gleich wieder öffnen
            if ((DateTime.UtcNow - closedAt).TotalMilliseconds < 250) return;
            ShowList();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            var k = keyData & Keys.KeyCode;
            return k == Keys.Up || k == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.F4 || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || (e.Alt && e.KeyCode == Keys.Down)) { ShowList(); e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { if (selected < Items.Count - 1) SelectedIndex = selected + 1; e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { if (selected > 0) SelectedIndex = selected - 1; e.Handled = true; }
            else if (e.KeyCode == Keys.Home && Items.Count > 0) { SelectedIndex = 0; e.Handled = true; }
            else if (e.KeyCode == Keys.End && Items.Count > 0) { SelectedIndex = Items.Count - 1; e.Handled = true; }
        }

        private void ShowList()
        {
            if (!Enabled || Items.Count == 0 || open) return;
            list?.Dispose();
            list = new ContextMenuStrip
            {
                Renderer = new HpcMenuRenderer(), Font = Font, ShowImageMargin = false, ShowCheckMargin = false,
                BackColor = Theme.Card, DropShadowEnabled = true
            };
            using (var bold = Theme.SemiBold(Font.Size))
                for (int i = 0; i < Items.Count; i++)
                {
                    int index = i;
                    var item = new ToolStripMenuItem(L.T(Items[i]).Replace("&", "&&"))
                    {
                        AutoSize = false, Height = Theme.Px(32), Width = Math.Max(Width - Theme.Px(10), Theme.Measure(L.T(Items[i]), bold).Width + Theme.Px(40)),
                        TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Theme.Px(10), 0, 0, 0)
                    };
                    if (i == selected) { item.Font = new Font(bold, bold.Style); item.Tag = HpcMenuRenderer.Current; }
                    item.Click += (s, e) => SelectedIndex = index;
                    list.Items.Add(item);
                }
            HpcMenuRenderer.Style(list);
            list.Closed += (s, e) => { open = false; closedAt = DateTime.UtcNow; Invalidate(); };
            open = true;
            Invalidate();
            list.Show(this, new Point(0, Height + Theme.Px(3)));
            if (selected >= 0 && selected < list.Items.Count) list.Items[selected].Select();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) list?.Dispose();
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    //  Schalter (Toggle) mit Titel und Beschreibung
    // =========================================================================
    internal sealed class ToggleSwitch : CheckBox
    {
        private readonly string description;
        private readonly Font titleFont = Theme.Regular(9.75f), descFont = Theme.Regular(8.5f);
        private bool hover;
        private int TrackW => Theme.Px(38);
        private int TrackH => Theme.Px(21);
        private int Gap => Theme.Px(12);

        public ToggleSwitch(string title, string description = null)
        {
            Text = L.T(title);
            this.description = L.T(description);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UseMnemonic = false;
            Cursor = Cursors.Hand;
            AutoSize = true;
            Margin = new Padding(Theme.Px(2), Theme.Px(4), Theme.Px(2), Theme.Px(4));
            Size = GetPreferredSize(Size.Empty);
        }

        private int maxWidth;
        /// <summary>Breiteste erlaubte Ausdehnung (0 = unbegrenzt): Titel und Beschreibung brechen dann um, statt abgeschnitten zu werden.</summary>
        public int MaxWidth
        {
            get => maxWidth;
            set
            {
                if (maxWidth == value) return;
                maxWidth = value;
                if (AutoSize) Size = GetPreferredSize(Size.Empty);
                Invalidate();
            }
        }

        private const TextFormatFlags Wrap = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
        /// <summary>Breite für den Text und die Größen von Titel und Beschreibung darin.</summary>
        private void MeasureParts(out int textW, out Size t, out Size d)
        {
            int limit = maxWidth > 0 ? Math.Max(Theme.Px(80), maxWidth - TrackW - Gap - Theme.Px(4)) : int.MaxValue;
            t = TextRenderer.MeasureText(Text, titleFont, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            if (t.Width > limit) t = TextRenderer.MeasureText(Text, titleFont, new Size(limit, 0), Wrap);
            d = Size.Empty;
            if (!string.IsNullOrEmpty(description))
            {
                d = TextRenderer.MeasureText(description, descFont, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                if (d.Width > limit) d = TextRenderer.MeasureText(description, descFont, new Size(limit, 0), Wrap);
            }
            textW = Math.Min(limit, Math.Max(t.Width, d.Width));
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            MeasureParts(out int w, out var t, out var d);
            return new Size(TrackW + Gap + w + Theme.Px(4), Math.Max(TrackH, t.Height + d.Height) + Theme.Px(4));
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (AutoSize) Size = GetPreferredSize(Size.Empty); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            MeasureParts(out int textW, out var t, out var dsz);
            int lineH = TextRenderer.MeasureText("Ag", titleFont, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height;
            int trackY = string.IsNullOrEmpty(description) && t.Height <= lineH ? (Height - TrackH) / 2 : Theme.Px(2) + Math.Max(0, (lineH - TrackH) / 2) + Theme.Px(1);
            var tr = new RectangleF(1, trackY, TrackW - 2, TrackH);
            Color track = !Enabled ? Theme.Border : Checked ? (hover ? Theme.PrimaryHover : Theme.Primary) : (hover ? Theme.Muted : Theme.BorderStrong);
            Theme.FillRound(g, track, Color.Empty, tr, TrackH / 2f, 0);
            float k = TrackH - Theme.Px(6);
            float kx = Checked ? tr.Right - k - Theme.Px(3) : tr.X + Theme.Px(3);
            using (var kb = new SolidBrush(Color.White)) g.FillEllipse(kb, kx, trackY + Theme.Px(3), k, k);
            if (Focused && ShowFocusCues)
            {
                using var path = Theme.RoundRect(RectangleF.Inflate(tr, Theme.Px(2), Theme.Px(2)), TrackH / 2f + Theme.Px(2));
                using var pen = new Pen(Theme.Primary, 1f) { DashStyle = DashStyle.Dot };
                g.DrawPath(pen, path);
            }
            int x = TrackW + Gap;
            TextRenderer.DrawText(g, Text, titleFont, new Rectangle(x, Theme.Px(2), textW + Theme.Px(4), t.Height), Enabled ? Theme.Heading : Theme.Disabled, Wrap);
            if (!string.IsNullOrEmpty(description))
                TextRenderer.DrawText(g, description, descFont, new Rectangle(x, Theme.Px(2) + t.Height, textW + Theme.Px(4), dsz.Height), Enabled ? Theme.Muted : Theme.Disabled, Wrap);
        }
    }

    // =========================================================================
    //  Kachel für den Modus (Kopieren / Verschieben / Spiegeln)
    // =========================================================================
    internal sealed class ModeTile : RadioButton
    {
        private readonly int tone;
        private readonly Font titleFont = Theme.SemiBold(10f);
        private bool hover;
        /// <summary>Erklärung des Modus – erscheint als Hinweis beim Überfahren mit der Maus.</summary>
        public string Description { get; }

        /// <summary>tone: 0 = Grundfarbe (Kopieren), 1 = Bernstein (Verschieben), 2 = Violett (Synchronisieren), 3 = Blau/Petrol (Abgleichen).</summary>
        public ModeTile(string title, string description, int tone = 0)
        {
            Text = L.T(title); Description = L.T(description); this.tone = tone;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UseMnemonic = false;
            AutoSize = false;
            Cursor = Cursors.Hand;
            Dock = DockStyle.Fill;
            Height = Theme.Px(46);
            Margin = new Padding(Theme.Px(3));
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        private int TextLeft => Theme.Px(12) + Theme.Px(22) + Theme.Px(9);

        /// <summary>Breite, ab der der Titel vollständig lesbar ist.</summary>
        public int TitleWidth => TextLeft + TextRenderer.MeasureText(Text, titleFont, Size.Empty, TextFormatFlags.NoPrefix).Width + Theme.Px(10);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            Color sel = tone == 1 ? Theme.ModeMove : tone == 2 ? Theme.ModeSync : tone == 3 ? Theme.ModeTwoWay : Theme.Primary;
            Color bg = Checked ? (tone == 1 ? Theme.ModeMoveSoft : tone == 2 ? Theme.ModeSyncSoft : tone == 3 ? Theme.ModeTwoWaySoft : Theme.Soft) : hover && Enabled ? Theme.Surface : Theme.Card;
            Color border = Checked ? sel : hover && Enabled ? Theme.BorderStrong : Theme.Border;
            if (!Enabled) border = Theme.Border;
            float bw = Checked ? 2f : 1f;
            Theme.FillRound(g, bg, border, new RectangleF(bw / 2 + 0.5f, bw / 2 + 0.5f, Width - bw - 1.5f, Height - bw - 1.5f), Theme.Px(9), bw);

            float s = Theme.Px(22);
            var box = new RectangleF(Theme.Px(12), (Height - s) / 2f, s, s);
            Color ic = !Enabled ? Theme.Disabled : Checked || hover ? sel : Theme.Muted;
            DrawIcon(g, box, ic, bg);

            var fg = Enabled ? Theme.Heading : Theme.Disabled;
            TextRenderer.DrawText(g, Text, titleFont, new Rectangle(TextLeft, 0, Math.Max(0, Width - TextLeft - Theme.Px(6)), Height), fg,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues)
            {
                using var path = Theme.RoundRect(new RectangleF(Theme.Px(4), Theme.Px(4), Width - Theme.Px(9), Height - Theme.Px(9)), Theme.Px(7));
                using var pen = new Pen(sel, 1f) { DashStyle = DashStyle.Dot };
                g.DrawPath(pen, path);
            }
        }

        /// <summary>Symbol je Modus: zwei Blätter (Kopieren), Blatt mit Pfeil (Verschieben), Kreispfeile (Synchronisieren), Doppelpfeil (Abgleichen).</summary>
        private void DrawIcon(Graphics g, RectangleF r, Color c, Color back)
        {
            float u = r.Width / 22f;
            using var pen = new Pen(c, Math.Max(1.4f, 1.7f * u)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            using var fill = new SolidBrush(back);
            PointF P(float x, float y) => new PointF(r.X + x * u, r.Y + y * u);
            void Sheet(float x, float y, float w, float h)
            {
                using var path = Theme.RoundRect(new RectangleF(r.X + x * u, r.Y + y * u, w * u, h * u), 2.2f * u);
                g.FillPath(fill, path); g.DrawPath(pen, path);
            }
            void Head(PointF tip, float dx, float dy)   // Pfeilspitze in Richtung (dx, dy)
            {
                float a = 3.6f * u;
                g.DrawLines(pen, new[] { new PointF(tip.X - dx * a - dy * a, tip.Y - dy * a + dx * a), tip, new PointF(tip.X - dx * a + dy * a, tip.Y - dy * a - dx * a) });
            }
            switch (tone)
            {
                case 0:   // Kopieren: zwei Blätter hintereinander
                    Sheet(3, 2, 11, 13);
                    Sheet(8, 7, 11, 13);
                    break;
                case 1:   // Verschieben: Blatt, Pfeil nach rechts hinaus
                    Sheet(2, 4, 10, 14);
                    g.DrawLine(pen, P(9, 11), P(20, 11));
                    Head(P(20, 11), 1, 0);
                    break;
                case 2:   // Synchronisieren: zwei Kreispfeile
                    g.DrawArc(pen, r.X + 3 * u, r.Y + 3 * u, 16 * u, 16 * u, 200, 130);
                    g.DrawArc(pen, r.X + 3 * u, r.Y + 3 * u, 16 * u, 16 * u, 20, 130);
                    Head(P(18.5f, 8.2f), 0.35f, 0.94f);
                    Head(P(3.5f, 13.8f), -0.35f, -0.94f);
                    break;
                default:  // Abgleichen: Pfeil hin, Pfeil zurück
                    g.DrawLine(pen, P(3, 7.5f), P(19, 7.5f)); Head(P(19, 7.5f), 1, 0);
                    g.DrawLine(pen, P(19, 14.5f), P(3, 14.5f)); Head(P(3, 14.5f), -1, 0);
                    break;
            }
        }
    }

    // =========================================================================
    //  Navigations-Pille für die Optionsbereiche
    // =========================================================================
    internal sealed class NavPill : RadioButton
    {
        private bool hover;
        private readonly Font font = Theme.SemiBold(9.75f);

        public NavPill(string text)
        {
            Text = L.T(text);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UseMnemonic = false;
            AutoSize = false;
            Cursor = Cursors.Hand;
            var t = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            Size = new Size(t.Width + Theme.Px(30), Theme.Px(32));
            Margin = new Padding(0, 0, Theme.Px(6), 0);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            Color fg;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (Checked) { Theme.FillRound(g, Theme.Primary, Color.Empty, r, Height / 2f, 0); fg = Color.White; }
            else if (hover) { Theme.FillRound(g, Theme.Soft, Color.Empty, r, Height / 2f, 0); fg = Theme.Heading; }
            else fg = Theme.Muted;
            if (!Enabled) fg = Checked ? Theme.Soft : Theme.Disabled;
            TextRenderer.DrawText(g, Text, font, ClientRectangle, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    // =========================================================================
    //  Laufbalken (unbestimmt)
    // =========================================================================
    internal sealed class BusyBar : Control
    {
        private readonly Timer timer = new Timer { Interval = 25 };
        private float pos = -0.35f;

        public BusyBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            timer.Tick += (s, e) => { pos += 0.012f; if (pos > 1.05f) pos = -0.35f; Invalidate(); };
        }

        public bool Running
        {
            get => timer.Enabled;
            set { timer.Enabled = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, Running ? Theme.Soft : Theme.ParentBack(this), Color.Empty, r, Height / 2f, 0);
            if (!Running) return;
            float w = Width * 0.3f, x = pos * Width;
            var seg = RectangleF.Intersect(new RectangleF(x, 0, w, Height - 1), r);
            if (seg.Width > 1) Theme.FillRound(g, Theme.Primary, Color.Empty, seg, Height / 2f, 0);
        }

        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
    }

    // =========================================================================
    //  Statusleiste
    // =========================================================================
    internal sealed class StatusBar : Panel
    {
        private string text = "";
        private Color dot = Theme.Muted;
        private readonly string right;
        private readonly Font font = Theme.Regular(9f);

        public StatusBar(string rightText)
        {
            right = L.T(rightText);
            DoubleBuffered = true; ResizeRedraw = true;
            Dock = DockStyle.Bottom;
            Height = Theme.Px(30);
            BackColor = Theme.Card;
        }

        public void Set(string value, Color color) { text = L.T(value ?? ""); dot = color; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Card);
            using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, 0, 0, Width, 0);
            Theme.Smooth(g);
            int d = Theme.Px(9);
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, Theme.Px(14), (Height - d) / 2f, d, d);
            var rs = Theme.Measure(right, font);
            rs.Width += Theme.Px(6);
            TextRenderer.DrawText(g, text, font, new Rectangle(Theme.Px(30), 0, Math.Max(0, Width - Theme.Px(52) - rs.Width), Height),
                Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, right, font, new Rectangle(Width - rs.Width - Theme.Px(16), 0, rs.Width, Height),
                Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    // =========================================================================
    //  Dunkle Code-/Konsolen-Fläche
    // =========================================================================
    internal sealed class CodePanel : Panel
    {
        public CodePanel(Control inner, Color back)
        {
            DoubleBuffered = true; ResizeRedraw = true;
            BackColor = back;
            Padding = new Padding(Theme.Px(12), Theme.Px(9), Theme.Px(6), Theme.Px(8));
            inner.Dock = DockStyle.Fill;
            inner.BackColor = back;
            Controls.Add(inner);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            Theme.FillRound(g, BackColor, Color.Empty, new RectangleF(0, 0, Width - 1, Height - 1), Theme.Px(8), 0);
        }
    }

    // =========================================================================
    //  Menü in HPC-Farben
    // =========================================================================
    internal sealed class HpcColorTable : ProfessionalColorTable
    {
        public override Color MenuStripGradientBegin => Theme.Card;
        public override Color MenuStripGradientEnd => Theme.Card;
        public override Color MenuItemSelected => Theme.Soft;
        public override Color MenuItemBorder => Theme.Primary;
        public override Color MenuItemSelectedGradientBegin => Theme.Soft;
        public override Color MenuItemSelectedGradientEnd => Theme.Soft;
        public override Color MenuItemPressedGradientBegin => Theme.Soft;
        public override Color MenuItemPressedGradientMiddle => Theme.Soft;
        public override Color MenuItemPressedGradientEnd => Theme.Soft;
        public override Color MenuBorder => Theme.Border;
        public override Color ToolStripDropDownBackground => Theme.Card;
        public override Color ImageMarginGradientBegin => Theme.Card;
        public override Color ImageMarginGradientMiddle => Theme.Card;
        public override Color ImageMarginGradientEnd => Theme.Card;
        public override Color SeparatorDark => Theme.Border;
        public override Color SeparatorLight => Theme.Card;
    }

    /// <summary>Menüs und Aufklapplisten im neuen Stil (1.8): mehr Luft, runde Markierung, eigene Haken und Pfeile.</summary>
    internal sealed class HpcMenuRenderer : ToolStripProfessionalRenderer
    {
        /// <summary>Kennzeichen (Tag) für den gerade gewählten Eintrag einer Auswahlliste.</summary>
        public static readonly object Current = new object();

        public HpcMenuRenderer() : base(new HpcColorTable()) { RoundedEdges = false; }

        /// <summary>Abstände und runde Ecken für ein Menü samt Untermenüs setzen – einmal nach dem Aufbau aufrufen.</summary>
        public static void Style(ToolStrip strip)
        {
            foreach (ToolStripItem item in strip.Items) StyleItem(item, strip is MenuStrip);
            if (strip is ToolStripDropDown dd) StyleDropDown(dd);
        }

        private static void StyleItem(ToolStripItem item, bool top)
        {
            if (!(item is ToolStripMenuItem mi)) return;
            if (top) mi.Padding = new Padding(Theme.Px(7), Theme.Px(3), Theme.Px(7), Theme.Px(3));
            else if (mi.AutoSize) mi.Padding = new Padding(Theme.Px(2), Theme.Px(5), Theme.Px(6), Theme.Px(5));
            if (!mi.HasDropDownItems) return;
            StyleDropDown(mi.DropDown);
            foreach (ToolStripItem child in mi.DropDownItems) StyleItem(child, false);
        }

        private static void StyleDropDown(ToolStripDropDown dd)
        {
            dd.Padding = new Padding(Theme.Px(5));
            dd.BackColor = Theme.Card;
            dd.HandleCreated += (s, e) => Theme.RoundPopup(dd.Handle);
        }

        private static RectangleF Inset(ToolStripItem item, bool top) =>
            top ? new RectangleF(1, 1, item.Width - 2.5f, item.Height - 2.5f) : new RectangleF(1, 0.5f, item.Width - 2.5f, item.Height - 1.5f);

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var item = e.Item;
            bool top = e.ToolStrip is MenuStrip;
            bool hot = item.Enabled && (item.Selected || item.Pressed);
            bool current = ReferenceEquals(item.Tag, Current);
            if (!hot && !current) return;
            var g = e.Graphics;
            var state = g.Save();
            Theme.Smooth(g);
            var r = Inset(item, top);
            Theme.FillRound(g, Theme.Soft, hot && !top ? Color.Empty : Color.Empty, r, Theme.Px(6), 0);
            if (current)
            {
                // gewählter Eintrag: kleiner Balken in der Grundfarbe links
                float h = Math.Min(r.Height - Theme.Px(12), Theme.Px(16));
                Theme.FillRound(g, Theme.Primary, Color.Empty, new RectangleF(r.X + Theme.Px(2), r.Y + (r.Height - h) / 2f, Theme.Px(3), h), Theme.Px(1.5), 0);
            }
            g.Restore(state);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            // Tastenkürzel rechts etwas zurückhaltender
            bool shortcut = e.Item is ToolStripMenuItem mi && !(e.ToolStrip is MenuStrip) && e.Text != mi.Text;
            e.TextColor = !e.Item.Enabled ? Theme.Disabled : shortcut ? Theme.Muted : Theme.Heading;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(Theme.Card)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            var g = e.Graphics;
            if (e.ToolStrip is MenuStrip)
                using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, 0, e.ToolStrip.Height - 1, e.ToolStrip.Width, e.ToolStrip.Height - 1);
            else if (!Theme.PopupsRounded)
                using (var pen = new Pen(Theme.BorderStrong)) g.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            if (e.Vertical || !(e.ToolStrip is ToolStripDropDown)) { base.OnRenderSeparator(e); return; }
            int y = e.Item.Height / 2;
            using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, Theme.Px(8), y, e.Item.Width - Theme.Px(8), y);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            var state = g.Save();
            Theme.Smooth(g);
            var r = e.ImageRectangle;
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, u = Theme.Px(1);
            using (var pen = new Pen(e.Item.Enabled ? Theme.Primary : Theme.Disabled, 2f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(cx - 5 * u, cy), new PointF(cx - 1.5f * u, cy + 3.5f * u), new PointF(cx + 5 * u, cy - 4 * u) });
            g.Restore(state);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            if (e.Direction != ArrowDirection.Right && e.Direction != ArrowDirection.Left) { e.ArrowColor = Theme.Muted; base.OnRenderArrow(e); return; }
            var g = e.Graphics;
            var state = g.Save();
            Theme.Smooth(g);
            var r = e.ArrowRectangle;
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, u = Theme.Px(1), d = e.Direction == ArrowDirection.Right ? 1 : -1;
            using (var pen = new Pen(e.Item != null && !e.Item.Enabled ? Theme.Disabled : Theme.Muted, 1.6f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(cx - 2 * u * d, cy - 4 * u), new PointF(cx + 2 * u * d, cy), new PointF(cx - 2 * u * d, cy + 4 * u) });
            g.Restore(state);
        }
    }
}

namespace RobocopyUI
{
    using System;
    using System.Drawing;
    using System.Windows.Forms;

    // =========================================================================
    //  Umschalter mit mehreren Segmenten (z. B. „Alle | Nur Probleme“), optional mit Zähler
    // =========================================================================
    internal sealed class Segmented : Control
    {
        private readonly string[] items;
        private readonly string[] counts, reserve;
        private readonly Color[] countColors;
        private int selected, hover = -1;
        private readonly Font font, countFont;
        private Rectangle[] rects = new Rectangle[0];
        public event EventHandler SelectedChanged;

        public Segmented(float fontSize, params string[] items)
        {
            this.items = items = items.Select(L.T).ToArray();
            counts = new string[items.Length];
            reserve = new string[items.Length];
            countColors = new Color[items.Length];
            font = Theme.SemiBold(fontSize);
            countFont = Theme.SemiBold(fontSize - 1.25f);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            TabStop = true;
            Relayout();
        }

        public int Selected
        {
            get => selected;
            set
            {
                if (value < 0 || value >= items.Length || value == selected) return;
                selected = value;
                Invalidate();
                SelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Zähler-Pille hinter einem Segment (leer = keine).</summary>
        public void SetCount(int index, string text, Color color)
        {
            if (counts[index] == text && countColors[index] == color) return;
            counts[index] = text; countColors[index] = color;
            Relayout();
            Invalidate();
        }

        /// <summary>Platz für einen Zähler fest einplanen – die Breite ändert sich dann nicht, wenn er erscheint.</summary>
        public void ReserveCount(int index, string sample)
        {
            reserve[index] = sample;
            Relayout();
            Invalidate();
        }

        private int maxWidth;
        /// <summary>Breiteste erlaubte Ausdehnung (0 = unbegrenzt): die Segmente rücken dann enger zusammen, statt rechts abgeschnitten zu werden.</summary>
        public int MaxWidth { get => maxWidth; set { if (maxWidth == value) return; maxWidth = value; Relayout(); Invalidate(); } }

        private void Relayout()
        {
            int pad = Theme.Px(14);
            while (!Place(pad) && pad > Theme.Px(5)) pad -= Theme.Px(1) > 0 ? Theme.Px(1) : 1;
        }

        /// <summary>Segmente mit diesem Innenabstand anordnen; false, wenn es breiter als erlaubt wird.</summary>
        private bool Place(int pad)
        {
            int x = Theme.Px(3), h = Theme.Px(fontSizeHeight());
            rects = new Rectangle[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                int w = TextRenderer.MeasureText(items[i], font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + 2 * pad;
                int cw = string.IsNullOrEmpty(counts[i]) ? 0 : TextRenderer.MeasureText(counts[i], countFont).Width + Theme.Px(12);
                int rw = string.IsNullOrEmpty(reserve[i]) ? 0 : TextRenderer.MeasureText(reserve[i], countFont).Width + Theme.Px(12);
                w += Math.Max(cw, rw);
                rects[i] = new Rectangle(x, Theme.Px(3), w, h - Theme.Px(6));
                x += w;
            }
            Size = new Size(x + Theme.Px(3), h);
            return maxWidth <= 0 || Width <= maxWidth;
        }

        private int fontSizeHeight() => font.Size >= 9.5f ? 34 : 30;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = Array.FindIndex(rects, r => r.Contains(e.Location));
            if (h != hover) { hover = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int h = Array.FindIndex(rects, r => r.Contains(e.Location));
            if (h >= 0) { Focus(); Selected = h; }
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || base.IsInputKey(k);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Selected = Math.Max(0, selected - 1);
            else if (e.KeyCode == Keys.Right) Selected = Math.Min(items.Length - 1, selected + 1);
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            var outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, Theme.Surface, Focused ? Theme.Primary : Theme.Border, outer, Height / 2f);
            for (int i = 0; i < items.Length; i++)
            {
                var r = rects[i];
                bool on = i == selected;
                if (on) Theme.FillRound(g, Enabled ? Theme.Primary : Theme.BorderStrong, Color.Empty, r, r.Height / 2f, 0);
                else if (i == hover && Enabled) Theme.FillRound(g, Theme.Soft, Color.Empty, r, r.Height / 2f, 0);
                var fg = on ? Color.White : Enabled ? Theme.Heading : Theme.Muted;
                int textW = TextRenderer.MeasureText(items[i], font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
                int cw = string.IsNullOrEmpty(counts[i]) ? 0 : TextRenderer.MeasureText(counts[i], countFont).Width + Theme.Px(12);
                int tx = r.X + (r.Width - textW - cw) / 2;
                TextRenderer.DrawText(g, items[i], font, new Rectangle(tx, r.Y, textW + Theme.Px(2), r.Height), fg,
                    TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                if (cw > 0)
                {
                    var cr = new RectangleF(tx + textW + Theme.Px(5), r.Y + (r.Height - Theme.Px(17)) / 2f, cw - Theme.Px(4), Theme.Px(17));
                    var cc = countColors[i] == Color.Empty ? Theme.Muted : countColors[i];
                    Theme.FillRound(g, on ? Color.White : cc, Color.Empty, cr, cr.Height / 2f, 0);
                    TextRenderer.DrawText(g, counts[i], countFont, Rectangle.Round(cr), on ? cc : Color.White,
                        TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                }
            }
        }
    }

    // =========================================================================
    //  Kleiner Auswahl-Chip (z. B. Wochentage)
    // =========================================================================
    internal sealed class ChipCheck : CheckBox
    {
        private bool hover;
        private readonly Font font = Theme.SemiBold(9f);

        public ChipCheck(string text)
        {
            Text = L.T(text);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UseMnemonic = false; AutoSize = false; Cursor = Cursors.Hand;
            Size = new Size(Theme.Px(40), Theme.Px(30));
            Margin = new Padding(0, Theme.Px(2), Theme.Px(6), Theme.Px(2));
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = Checked ? (Enabled ? Theme.Primary : Theme.BorderStrong) : hover && Enabled ? Theme.Soft : Theme.Card;
            Theme.FillRound(g, fill, Checked ? Color.Empty : Theme.BorderStrong, r, Theme.Px(8), Checked ? 0 : 1f);
            TextRenderer.DrawText(g, Text, font, ClientRectangle, Checked ? Color.White : Enabled ? Theme.Heading : Theme.Muted,
                TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (Focused) { using var pen = new Pen(Theme.Primary) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot }; g.DrawRectangle(pen, 2, 2, Width - 5, Height - 5); }
        }
    }
}
