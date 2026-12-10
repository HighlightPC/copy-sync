using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RobocopyUI
{
    /// <summary>Kennzahl im Ergebnis (z. B. „Kopiert: 128 Dateien, 2,1 GB“).</summary>
    internal struct Stat
    {
        public string Label, Value, Sub;
        public Color Color;
        public Action Click;     // Kachel anklickbar (z. B. Fehler → Fehlerliste)
        public Stat(string label, string value, string sub, Color color) { Label = label; Value = value; Sub = sub; Color = color; }
    }

    /// <summary>
    /// Karte für Fortschritt und Ergebnis: Titel, Prozent, Balken (bestimmt oder laufend), Detailzeile –
    /// nach dem Lauf Kennzahl-Kacheln. Komplett selbst gezeichnet.
    /// </summary>
    internal sealed class RunPanel : Control
    {
        private string title = "Bereit", detail = "", badge = "";
        private Color titleColor = Theme.Heading, barColor = Theme.Primary;
        private double percent = -2;            // -2 = kein Balken, -1 = unbestimmt, 0..100
        private Stat[] stats;
        private RectangleF[] statRects = new RectangleF[0];
        private string[] steps;
        private readonly Timer anim = new Timer { Interval = 25 };
        private float pos = -0.35f;
        private readonly Font titleFont = Theme.SemiBold(10.5f), pctFont = Theme.SemiBold(15f), detailFont = Theme.Regular(9f),
                              valueFont = Theme.SemiBold(12.5f), labelFont = Theme.Regular(8.25f), badgeFont = Theme.SemiBold(8.25f);

        private static int Px(double v) => Theme.Px(v);

        public RunPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Px(140);
            Margin = new Padding(0, 0, 0, Px(12));
            anim.Tick += (s, e) => { pos += 0.012f; if (pos > 1.05f) pos = -0.35f; Invalidate(BarRect()); };
        }

        public bool IsIdle => steps != null;

        public void SetIdle(string text, string hint, params string[] stepTexts)
        {
            title = text; detail = hint; badge = ""; titleColor = Theme.Heading; percent = -2; stats = null;
            steps = stepTexts != null && stepTexts.Length > 0 ? stepTexts : null;
            anim.Enabled = false; Invalidate();
        }

        /// <param name="pct">-1 = unbestimmt, sonst 0..100</param>
        public void SetProgress(string text, double pct, string detailText, Color? color = null, string badgeText = "")
        {
            title = text; percent = pct; detail = detailText ?? ""; badge = badgeText ?? ""; stats = null; steps = null;
            titleColor = color ?? Theme.Heading;
            barColor = color.HasValue && color.Value != Theme.Heading ? color.Value : Theme.Primary;
            anim.Enabled = pct < 0 && pct > -2;
            Invalidate();
        }

        public void SetResult(string text, Color color, IList<Stat> values, string detailText)
        {
            title = text; titleColor = color; percent = -2; detail = detailText ?? ""; badge = ""; steps = null;
            stats = new Stat[values.Count];
            values.CopyTo(stats, 0);
            statRects = new RectangleF[0];
            anim.Enabled = false;
            Invalidate();
        }

        private Rectangle BarRect() => new Rectangle(Px(18), Px(54), Width - Px(36), Px(8));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            Theme.FillRound(g, Theme.Card, Theme.Border, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Px(10));

            // Statuspunkt + Titel
            int x = Px(18), y = Px(16);
            using (var b = new SolidBrush(titleColor == Theme.Heading ? Theme.Primary : titleColor))
                g.FillEllipse(b, x, y + Px(5), Px(9), Px(9));
            var tf = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            int right = Width - Px(18);
            string pctText = percent >= 0 ? $"{Math.Floor(percent):0} %" : "";
            int pctW = pctText.Length > 0 ? TextRenderer.MeasureText(pctText, pctFont).Width : 0;
            if (pctText.Length > 0)
                TextRenderer.DrawText(g, pctText, pctFont, new Rectangle(right - pctW, y - Px(4), pctW, Px(30)), Theme.Heading, tf | TextFormatFlags.Right);
            int titleRight = right - pctW - Px(8);
            var ts = TextRenderer.MeasureText(title, titleFont, Size.Empty, tf);
            TextRenderer.DrawText(g, L.T(title), titleFont, new Rectangle(x + Px(16), y, Math.Max(10, titleRight - x - Px(16)), Px(24)),
                titleColor == Theme.Heading ? Theme.Heading : titleColor, tf);

            if (badge.Length > 0)
            {
                int bx = x + Px(16) + ts.Width + Px(8);
                var bs = TextRenderer.MeasureText(badge, badgeFont);
                var br = new RectangleF(bx, y + Px(2), bs.Width + Px(12), Px(20));
                if (br.Right < titleRight)
                {
                    Theme.FillRound(g, Theme.Soft, Color.Empty, br, Px(10), 0);
                    TextRenderer.DrawText(g, L.T(badge), badgeFont, Rectangle.Round(br), Theme.PrimaryPressed,
                        TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                }
            }

            if (stats != null && stats.Length > 0)
            {
                PaintStats(g);
                return;
            }

            if (steps != null)
            {
                PaintSteps(g);
                return;
            }

            // Balken
            var bar = BarRect();
            Theme.FillRound(g, Theme.Soft, Color.Empty, bar, bar.Height / 2f, 0);
            if (percent >= 0)
            {
                float w = (float)(bar.Width * Math.Min(100, percent) / 100.0);
                if (w >= bar.Height) Theme.FillRound(g, barColor, Color.Empty, new RectangleF(bar.X, bar.Y, w, bar.Height), bar.Height / 2f, 0);
            }
            else if (percent > -2)
            {
                float w = bar.Width * 0.3f, bx = bar.X + pos * bar.Width;
                var seg = RectangleF.Intersect(new RectangleF(bx, bar.Y, w, bar.Height), bar);
                if (seg.Width > 1) Theme.FillRound(g, barColor, Color.Empty, seg, bar.Height / 2f, 0);
            }

            // Detailzeilen
            TextRenderer.DrawText(g, L.T(detail), detailFont, new Rectangle(Px(18), Px(72), Width - Px(36), Height - Px(80)), Theme.Muted,
                TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }

        /// <summary>Ruhezustand: nummerierte Schritte als Chips, darunter der Hinweis.</summary>
        private void PaintSteps(Graphics g)
        {
            int n = steps.Length, gap = Px(8), left = Px(18), top = Px(48), h = Px(34);
            int w = (Width - Px(36) - gap * (n - 1)) / n;
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
            for (int i = 0; i < n; i++)
            {
                var r = new RectangleF(left + i * (w + gap), top, w, h);
                Theme.FillRound(g, Theme.Surface, Theme.Border, r, Px(8));
                int d = Px(20);
                var c = new RectangleF(r.X + Px(8), r.Y + (h - d) / 2f, d, d);
                using (var b = new SolidBrush(Theme.Primary)) g.FillEllipse(b, c);
                TextRenderer.DrawText(g, (i + 1).ToString(), badgeFont, Rectangle.Round(c), Color.White,
                    TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                int tx = (int)c.Right + Px(8);
                TextRenderer.DrawText(g, L.T(steps[i]), detailFont, new Rectangle(tx, (int)r.Y, (int)r.Right - tx - Px(6), h), Theme.Heading, flags);
            }
            if (detail.Length > 0)
                TextRenderer.DrawText(g, L.T(detail), labelFont, new Rectangle(left, top + h + Px(10), Width - Px(36), Height - top - h - Px(12)), Theme.Muted,
                    TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }

        private void PaintStats(Graphics g)
        {
            int n = stats.Length, gap = Px(8);
            int left = Px(18), top = Px(48), w = (Width - Px(36) - gap * (n - 1)) / n, h = Px(66);
            var rects = new RectangleF[n];
            for (int i = 0; i < n; i++)
            {
                var st = stats[i];
                var r = new RectangleF(left + i * (w + gap), top, w, h);
                rects[i] = r;
                bool hot = st.Color != Theme.Heading && st.Color != Color.Empty;
                Theme.FillRound(g, hot ? Color.FromArgb(18, st.Color) : Theme.Surface, hot ? Color.FromArgb(70, st.Color) : Theme.Border, r, Px(8));
                var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                int tx = (int)r.X + Px(10), tw = w - Px(16);
                TextRenderer.DrawText(g, L.T(st.Label), labelFont, new Rectangle(tx, (int)r.Y + Px(7), tw, Px(16)), Theme.Muted, flags);
                TextRenderer.DrawText(g, st.Value, valueFont, new Rectangle(tx, (int)r.Y + Px(22), tw, Px(24)), hot ? st.Color : Theme.Heading, flags);
                if (!string.IsNullOrEmpty(st.Sub))
                    using (var f = st.Click != null ? new Font(labelFont, FontStyle.Underline) : null)
                        TextRenderer.DrawText(g, L.T(st.Sub), f ?? labelFont, new Rectangle(tx, (int)r.Y + Px(45), tw, Px(16)), st.Click != null ? st.Color : Theme.Muted, flags);
            }
            statRects = rects;
            if (detail.Length > 0)
                TextRenderer.DrawText(g, L.T(detail), labelFont, new Rectangle(Px(18), top + h + Px(4), Width - Px(36), Height - top - h - Px(6)), Theme.Muted,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        private int StatAt(Point p)
        {
            if (stats == null) return -1;
            for (int i = 0; i < statRects.Length && i < stats.Length; i++)
                if (stats[i].Click != null && statRects[i].Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = StatAt(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = StatAt(e.Location);
            if (i >= 0 && e.Button == MouseButtons.Left) stats[i].Click();
            base.OnMouseClick(e);
        }

        protected override void Dispose(bool disposing) { if (disposing) anim.Dispose(); base.Dispose(disposing); }
    }
}
