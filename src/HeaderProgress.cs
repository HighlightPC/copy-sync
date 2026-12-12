using System;
using System.Drawing;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Fortschritt in der Kopfleiste (2.1, Entwurf „Version 4“):
    //  Prozent, flache Tempokurve, Tempo · Restzeit · Daten, dazu Pause und Stopp.
    //  Liest alles aus der Fortschrittskachel (RunPanel) – auch wenn diese ausgeblendet ist.
    // =========================================================================
    internal sealed class HeaderProgress : Control
    {
        private readonly RunPanel run;
        private readonly Font pctFont = Theme.SemiBold(17f), titleFont = Theme.SemiBold(9f), infoFont = Theme.Regular(8.75f), btnFont = Theme.SemiBold(9f);
        private int hot = -1;                 // 0 = Pause, 1 = Stopp
        public Func<bool> CanPause = () => false, CanStop = () => false;
        public event Action PauseClick, StopClick;

        private static int Px(double v) => Theme.Px(v);

        public HeaderProgress(RunPanel run)
        {
            this.run = run;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            run.StateChanged += () => Invalidate();
        }

        /// <summary>In der Kopfleiste rechts einpassen (vor dem Hell/Dunkel-Schalter).</summary>
        public void Place(HeaderPanel header)
        {
            // rechts bis vor den Hell/Dunkel-Schalter, links nie über Titel und Marken; der Untertitel weicht, wenn es eng wird
            int right = header.Width - Px(80), max = Px(820), min = Px(300);
            int left = header.ContentRight(true) + Px(24);
            if (right - left < min) left = header.ContentRight(false) + Px(24);
            int w = Math.Min(max, Math.Max(Px(200), right - left));
            SetBounds(right - w, (header.Height - Px(3) - Px(54)) / 2, w, Px(54));
            header.Invalidate();
        }

        private Rectangle Btn(int i) => new Rectangle(Width - Px(10) - (2 - i) * Px(38) + Px(4), (Height - Px(30)) / 2, Px(32), Px(30));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = Btn(0).Contains(e.Location) && CanPause() ? 0 : Btn(1).Contains(e.Location) && CanStop() ? 1 : -1;
            if (h != hot) { hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hot >= 0) { hot = -1; Invalidate(); } }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            if (Btn(0).Contains(e.Location) && CanPause()) PauseClick?.Invoke();
            else if (Btn(1).Contains(e.Location) && CanStop()) StopClick?.Invoke();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var box = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, Color.FromArgb(22, Color.White), Color.FromArgb(46, Color.White), box, Px(10));
            var one = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            var d = run.Live;
            Color line = d != null ? (d.Paused ? Theme.Warning : Lighten(d.Color)) : Lighten(run.BarColor);
            int x = Px(14), btnLeft = Btn(0).X - Px(8);

            // Prozent (oder Statuspunkt)
            double pct = d != null ? d.Percent : run.Percent;
            if (pct >= 0)
            {
                string t = $"{Math.Floor(Math.Max(0, Math.Min(100, pct))):0} %";
                int tw = TextRenderer.MeasureText(t, pctFont).Width;
                TextRenderer.DrawText(g, t, pctFont, new Rectangle(x, 0, tw + Px(4), Height), Color.White, one | TextFormatFlags.VerticalCenter);
                x += Math.Max(tw, Px(62)) + Px(8);
            }
            else
            {
                using (var b = new SolidBrush(run.TitleColor == Theme.Heading ? Theme.Mint : Lighten(run.TitleColor)))
                    g.FillEllipse(b, x, Height / 2 - Px(5), Px(10), Px(10));
                x += Px(20);
            }

            // rechts: zwei Zeilen Text
            // so breit wie der Text braucht; reicht der Platz nicht, fällt erst die Datenmenge weg, dann die Restzeit – nie mitten im Wort
            int avail = btnLeft - x;
            int Wd(string s, Font f) => TextRenderer.MeasureText(s, f, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + Px(4);
            string l1 = L.T(run.Title), l2;
            int maxText = Math.Max(Px(110), Math.Min(Px(320), avail - Px(70)));
            if (d != null)
            {
                string rate = d.Paused ? "0 B/s" : Fmt.Bytes((long)d.Rate) + "/s";
                string rest = d.Paused ? L.T("angehalten") : d.Remaining.HasValue ? string.Format(L.T("noch {0}"), Fmt.Duration(d.Remaining.Value)) : "…";
                l2 = $"{rate} · {rest} · {Fmt.Bytes(Math.Min(d.Bytes, d.TotalBytes))} / {Fmt.Bytes(d.TotalBytes)}";
                if (Wd(l2, infoFont) > maxText) l2 = $"{rate} · {rest}";
                if (Wd(l2, infoFont) > maxText) l2 = rate;
            }
            else l2 = L.T(run.Detail);
            int textW = Math.Min(maxText, Math.Max(Px(110), Math.Max(Wd(l1, titleFont), Wd(l2, infoFont))));
            int textX = btnLeft - textW;

            // Mitte: Kurve, Balken oder nichts
            var mid = new RectangleF(x, Px(9), textX - x - Px(12), Height - Px(18));
            if (mid.Width > Px(40))
            {
                if (d != null)
                {
                    Theme.FillRound(g, Color.FromArgb(14, Color.White), Color.Empty, mid, Px(6), 0);
                    var st = g.Save();
                    g.SetClip(mid);
                    run.DrawMiniCurve(g, mid, line);
                    g.Restore(st);
                }
                else if (pct >= 0 || pct == -1)
                {
                    var bar = new RectangleF(mid.X, mid.Y + mid.Height / 2 - Px(3), mid.Width, Px(6));
                    Theme.FillRound(g, Color.FromArgb(30, Color.White), Color.Empty, bar, bar.Height / 2, 0);
                    float fw = pct >= 0 ? (float)(bar.Width * Math.Min(100, pct) / 100) : bar.Width * 0.3f;
                    if (fw >= bar.Height) Theme.FillRound(g, line, Color.Empty, new RectangleF(bar.X, bar.Y, fw, bar.Height), bar.Height / 2, 0);
                }
                else { textX = x; textW = btnLeft - x; }
            }
            TextRenderer.DrawText(g, l1, titleFont, new Rectangle(textX, Px(8), textW, Px(19)), Color.White, one);
            TextRenderer.DrawText(g, l2, infoFont, new Rectangle(textX, Px(27), textW, Px(19)), Theme.Mint, one);

            // Pause und Stopp
            for (int i = 0; i < 2; i++)
            {
                var r = Btn(i);
                bool on = i == 0 ? CanPause() : CanStop();
                Color fill = i == 1 && on ? (hot == 1 ? Theme.AccentHover : Theme.Accent) : Color.FromArgb(on ? (hot == i ? 60 : 30) : 12, Color.White);
                Theme.FillRound(g, fill, Color.FromArgb(on ? 70 : 25, Color.White), r, Px(7), i == 1 && on ? 0 : 1);
                Color fg = Color.FromArgb(on ? 255 : 90, Color.White);
                using var b = new SolidBrush(fg);
                if (i == 0)
                {
                    if (d != null && d.Paused)
                        g.FillPolygon(b, new[] { new PointF(r.X + r.Width / 2f - Px(4), r.Y + Px(9)), new PointF(r.X + r.Width / 2f + Px(5), r.Y + r.Height / 2f), new PointF(r.X + r.Width / 2f - Px(4), r.Bottom - Px(9)) });
                    else
                    {
                        g.FillRectangle(b, r.X + r.Width / 2f - Px(5), r.Y + Px(9), Px(3.5), r.Height - Px(18));
                        g.FillRectangle(b, r.X + r.Width / 2f + Px(1.5), r.Y + Px(9), Px(3.5), r.Height - Px(18));
                    }
                }
                else g.FillRectangle(b, r.X + r.Width / 2f - Px(5), r.Y + r.Height / 2f - Px(5), Px(10), Px(10));
            }
        }

        /// <summary>Auf dem dunklen Kopf brauchen die Modusfarben etwas mehr Licht.</summary>
        private static Color Lighten(Color c) => Theme.IsDark ? c : Color.FromArgb(c.R + (255 - c.R) * 2 / 5, c.G + (255 - c.G) * 2 / 5, c.B + (255 - c.B) * 2 / 5);

        protected override void Dispose(bool disposing) { if (disposing) { pctFont.Dispose(); titleFont.Dispose(); infoFont.Dispose(); btnFont.Dispose(); } base.Dispose(disposing); }
    }
}
