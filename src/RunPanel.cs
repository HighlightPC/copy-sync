using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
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
    internal sealed class RunPanel : Control, ITileChrome
    {
        // Höhe der Tempokurve (Pixel bei 100 %); frei an der Unterkante ziehbar. Unter 30 entfällt die Kurve, die Kachel zeigt nur die Messwerte.
        public const int PlotMin = -56, PlotSmall = 70, PlotNormal = 132, PlotLarge = 220, PlotMax = 320;
        private int plotH = PlotNormal;
        /// <summary>Höhe der Tempokurve – bestimmt die Höhe der Kachel im Lauf.</summary>
        public int PlotHeight
        {
            get => plotH;
            set { int v = Math.Max(PlotMin, Math.Min(PlotMax, value)); if (v == 0) v = 1; if (v == plotH) return; plotH = v; WantedHeightChanged?.Invoke(); Invalidate(); }
        }
        /// <summary>Titel, Prozent oder Messwerte haben sich geändert (für die Anzeige in der Kopfleiste).</summary>
        public event Action StateChanged;

        private bool editable, hotClose;
        public bool Editable { get => editable; set { if (editable == value) return; editable = value; Invalidate(); } }
        public event Action HideRequested;
        private Rectangle CloseRect => new Rectangle(Width - Px(34), Px(12), Px(22), Px(22));

        // Zustand für die Kopfleiste
        public string Title => title;
        public string Detail => detail;
        public double Percent => percent;
        public Color TitleColor => titleColor;
        public Color BarColor => barColor;
        public LiveInfo Live => live;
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

        // Tempokurve (ab 2.1): Tempo je Abschnitt des Fortschritts, 120 Abschnitte
        private LiveInfo live;
        private readonly double[] hist = new double[120];
        private readonly bool[] histHas = new bool[120];
        private int histLast = -1;
        private readonly Font bigFont = Theme.SemiBold(28f), tileLabelFont = Theme.Regular(7.5f), tileValueFont = Theme.SemiBold(11.25f), tileValueFontS = Theme.SemiBold(9.5f), tileValueFontXS = Theme.SemiBold(8.25f),
                              smallFont = Theme.Regular(8.25f), bubbleFont = Theme.SemiBold(8.5f), bubbleFont2 = Theme.Regular(8.25f);

        /// <summary>Gewünschte Höhe – mit der Tempokurve ist die Karte höher.</summary>
        /// <summary>In jedem Zustand gleich hoch – die Kachel springt beim Start nicht.</summary>
        public int WantedHeight => Px(206 + plotH);
        public event Action WantedHeightChanged;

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
            EndLive();
            title = text; detail = hint; badge = ""; titleColor = Theme.Heading; percent = -2; stats = null;
            steps = stepTexts != null && stepTexts.Length > 0 ? stepTexts : null;
            anim.Enabled = false; Invalidate();
            StateChanged?.Invoke();
        }

        /// <param name="pct">-1 = unbestimmt, sonst 0..100</param>
        public void SetProgress(string text, double pct, string detailText, Color? color = null, string badgeText = "")
        {
            EndLive();
            title = text; percent = pct; detail = detailText ?? ""; badge = badgeText ?? ""; stats = null; steps = null;
            titleColor = color ?? Theme.Heading;
            barColor = color.HasValue && color.Value != Theme.Heading ? color.Value : Theme.Primary;
            anim.Enabled = pct < 0 && pct > -2;
            Invalidate();
            StateChanged?.Invoke();
        }

        public void SetResult(string text, Color color, IList<Stat> values, string detailText)
        {
            EndLive();
            title = text; titleColor = color; percent = -2; detail = detailText ?? ""; badge = ""; steps = null;
            stats = new Stat[values.Count];
            values.CopyTo(stats, 0);
            statRects = new RectangleF[0];
            anim.Enabled = false;
            Invalidate();
            StateChanged?.Invoke();
        }

        /// <summary>Neuer Kopierlauf: die Tempokurve beginnt leer.</summary>
        public void ResetLive()
        {
            Array.Clear(hist, 0, hist.Length); Array.Clear(histHas, 0, histHas.Length); histLast = -1;
        }

        /// <summary>Kopierlauf mit bekanntem Umfang: Tempokurve, Prozent, Messwerte.</summary>
        public void SetLive(LiveInfo info)
        {
            bool was = live != null;
            live = info; stats = null; steps = null; anim.Enabled = false;
            title = info.Title; badge = info.Badge ?? ""; detail = info.Detail ?? ""; percent = info.Percent;
            titleColor = info.Paused ? Theme.Warning : Theme.Heading;
            int b = Math.Max(0, Math.Min(hist.Length - 1, (int)(info.Percent / 100.0 * hist.Length)));
            if (b < histLast) ResetLive();
            if (!info.Paused)
            {
                for (int i = Math.Max(0, histLast + 1); i < b; i++) if (!histHas[i]) { hist[i] = info.Rate; histHas[i] = true; }
                hist[b] = histHas[b] ? hist[b] * 0.7 + info.Rate * 0.3 : info.Rate;
                histHas[b] = true;
            }
            histLast = Math.Max(histLast, b);
            if (!was) WantedHeightChanged?.Invoke();
            Invalidate();
            StateChanged?.Invoke();
        }

        private void EndLive()
        {
            if (live == null) return;
            live = null;
            WantedHeightChanged?.Invoke();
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
            int right = Width - Px(18) - (editable ? Px(56) : 0);
            if (editable) Card.DrawChrome(g, CloseRect, hotClose, detailFont);
            if (editable)
            {
                // Griff an der Unterkante: höher oder flacher ziehen
                using var pen = new Pen(Theme.BorderStrong, Px(1.5));
                float cx = Width / 2f, by = Height - Px(5);
                g.DrawLine(pen, cx - Px(14), by - Px(2), cx + Px(14), by - Px(2));
                g.DrawLine(pen, cx - Px(8), by + Px(1), cx + Px(8), by + Px(1));
            }
            string pctText = percent >= 0 && live == null ? $"{Math.Floor(percent):0} %" : "";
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

            if (live != null)
            {
                PaintLive(g);
                return;
            }

            // Platz der Tempokurve: außerhalb eines Laufs als leerer Rahmen mit Hinweis
            if (plotH >= 30)
            {
                var ph = new Rectangle(Px(18), Px(150), Width - Px(36), Height - Px(150) - Px(18));
                Theme.FillRound(g, Theme.Surface, Theme.Border, ph, Px(8));
                using (var grid = new Pen(Color.FromArgb(Theme.IsDark ? 40 : 90, Theme.Border)))
                {
                    g.DrawLine(grid, ph.X + 1, ph.Y + ph.Height / 3, ph.Right - 1, ph.Y + ph.Height / 3);
                    g.DrawLine(grid, ph.X + 1, ph.Y + ph.Height * 2 / 3, ph.Right - 1, ph.Y + ph.Height * 2 / 3);
                }
                TextRenderer.DrawText(g, L.T("Tempokurve – erscheint, sobald kopiert wird"), smallFont, ph, Theme.Muted,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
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

        /// <summary>
        /// Tempokurve: große Prozentzahl, sechs Messwerte, darunter die Kurve (waagerecht der Fortschritt, senkrecht das Tempo)
        /// mit Ball an der Spitze, gestrichelter Prognose und Prozent-Skala.
        /// </summary>
        private void PaintLive(Graphics g)
        {
            var d = live;
            int left = Px(18), right = Width - Px(18), w = right - left;
            Color line = d.Paused ? Theme.Warning : d.Color;
            var one = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

            // Prozentzahl
            int top = Px(40);
            string pct = $"{Math.Floor(Math.Max(0, Math.Min(100, d.Percent))):0} %";
            TextRenderer.DrawText(g, pct, bigFont, new Rectangle(left - Px(3), top, Px(170), Px(56)), Theme.Heading, one | TextFormatFlags.VerticalCenter);

            // Messwerte: 3 × 2 Kacheln rechts daneben
            string rest = d.Paused ? "–" : d.Remaining.HasValue ? Fmt.Duration(d.Remaining.Value) : "…";
            var tiles = new (string k, string v, Color c)[]
            {
                (L.T("Tempo"), d.Paused ? "0 B/s" : Fmt.Bytes((long)d.Rate) + "/s", line),
                (L.T("Restzeit"), rest, Theme.Heading),
                (L.T("Daten"), $"{Fmt.Bytes(Math.Min(d.Bytes, d.TotalBytes))} / {Fmt.Bytes(d.TotalBytes)}", Theme.Heading),
                (L.T("Spitze"), Fmt.Bytes((long)d.Peak) + "/s", Theme.Heading),
                (L.T("Dateien"), d.Files < 0 ? $"{d.TotalFiles:N0} {L.T("gesamt")}" : $"{Math.Min(d.Files, d.TotalFiles):N0} {L.T("von")} {d.TotalFiles:N0}", Theme.Heading),
                (L.T("Laufzeit"), Fmt.Duration(d.Elapsed), Theme.Heading),
            };
            int gx = left + Px(150), gap = Px(6), tw = (right - gx - 2 * gap) / 3, th = Px(42);
            int tww = tw - Px(18);
            // schmale Kachel: erst die Datenmenge kürzer schreiben („4,7 / 14,0 GB“), dann alle Werte gemeinsam kleiner – nie abschneiden
            int Wd(string s, Font f) => TextRenderer.MeasureText(s, f, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + Px(2);
            var fonts = new[] { tileValueFont, tileValueFontS, tileValueFontXS };
            string total = Fmt.Bytes(d.TotalBytes), done = Fmt.Bytes(Math.Min(d.Bytes, d.TotalBytes));
            int sp = total.LastIndexOf(' ');
            if (Wd(tiles[2].v, tileValueFontS) > tww && sp > 0 && done.EndsWith(total.Substring(sp)))
                tiles[2].v = $"{done.Substring(0, done.Length - (total.Length - sp))} / {total}";
            if (Wd(tiles[2].v, tileValueFontXS) > tww) tiles[2].v = done;      // ganz schmal: nur das Geschaffte, die Summe steht in der Kopfleiste
            int fi = 0;
            foreach (var t in tiles) while (fi < fonts.Length - 1 && Wd(t.v, fonts[fi]) > tww) fi++;
            for (int i = 0; i < tiles.Length; i++)
            {
                var r = new RectangleF(gx + (i % 3) * (tw + gap), top - Px(2) + (i / 3) * (th + gap), tw, th);
                Theme.FillRound(g, Theme.Surface, Theme.Border, r, Px(7));
                int tx = (int)r.X + Px(10);
                TextRenderer.DrawText(g, tiles[i].k.ToUpperInvariant(), tileLabelFont, new Rectangle(tx, (int)r.Y + Px(4), tww, Px(15)), Theme.Muted, one);
                TextRenderer.DrawText(g, tiles[i].v, fonts[fi], new Rectangle(tx, (int)r.Y + Px(17), tw - Px(12), Px(22)), tiles[i].c, one | TextFormatFlags.VerticalCenter);
            }

            // Kurve (bei sehr flacher Kachel nur die Messwerte)
            if (plotH < 30) return;
            var plot = new Rectangle(left, top + 2 * th + gap + Px(10), w, Px(plotH));
            Theme.FillRound(g, Theme.Surface, Theme.Border, plot, Px(8));
            using (var grid = new Pen(Color.FromArgb(Theme.IsDark ? 40 : 90, Theme.Border)))
            {
                g.DrawLine(grid, plot.X + 1, plot.Y + plot.Height / 3, plot.Right - 1, plot.Y + plot.Height / 3);
                g.DrawLine(grid, plot.X + 1, plot.Y + plot.Height * 2 / 3, plot.Right - 1, plot.Y + plot.Height * 2 / 3);
            }
            double scale = Math.Max(1, Math.Max(d.Peak, d.Rate));
            float baseY = plot.Bottom - Px(3), span = plot.Height - Px(26);
            Func<double, float> Y = v => baseY - Px(3) - (float)(Math.Min(1, v / scale) * span);
            float edgeX = plot.X + (float)(plot.Width * Math.Max(0, Math.Min(100, d.Percent)) / 100.0);
            var pts = new List<PointF>();
            for (int i = 0; i <= histLast && i < hist.Length; i++)
            {
                double sum = 0; int n = 0;
                for (int j = i - 2; j <= i + 2; j++) if (j >= 0 && j <= histLast && histHas[j]) { sum += hist[j]; n++; }
                float x = Math.Min(edgeX, plot.X + (float)((i + 0.5) / hist.Length * plot.Width));
                pts.Add(new PointF(x, Y(n > 0 ? sum / n : 0)));
            }
            double cur = d.Paused ? (histLast >= 0 ? hist[histLast] : 0) : d.Rate;
            var ball = new PointF(edgeX, Y(cur));
            pts.Add(ball);
            if (pts.Count >= 2)
            {
                var poly = new List<PointF>(pts) { new PointF(ball.X, baseY), new PointF(pts[0].X, baseY) };
                using (var b = new SolidBrush(Color.FromArgb(Theme.IsDark ? 34 : 36, line))) g.FillPolygon(b, poly.ToArray());
                using (var pen = new Pen(line, Px(2)) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts.ToArray());
            }

            // Prognose: gestrichelt auf Höhe des Durchschnittstempos bis zum Ziel
            if (!d.Paused && d.Remaining.HasValue && d.AvgRate > 0 && d.Percent < 100)
            {
                float fy = Y(d.AvgRate);
                using (var pen = new Pen(Theme.Muted, 1f) { DashStyle = DashStyle.Dash }) g.DrawLine(pen, ball.X + Px(10), fy, plot.Right - Px(4), fy);
                var end = DateTime.Now + d.Remaining.Value;
                string when = end.Date == DateTime.Today ? end.ToString("HH:mm") : end.ToString("dd.MM. HH:mm");
                string ft = string.Format(L.T("Prognose: fertig ca. {0} Uhr"), when);
                var fs = TextRenderer.MeasureText(ft, smallFont);
                var fr = new Rectangle(plot.Right - fs.Width - Px(10), (int)fy - fs.Height - Px(2), fs.Width + Px(4), fs.Height);
                if (fr.Y < plot.Y + Px(2)) fr.Y = (int)fy + Px(3);
                if (fr.X > ball.X + Px(80))
                {
                    using (var b = new SolidBrush(Theme.Surface)) g.FillRectangle(b, fr);
                    TextRenderer.DrawText(g, ft, smallFont, fr, Theme.Muted, one);
                }
            }

            // Ball mit Leuchten (stärker bei mehr Tempo)
            using (var pen = new Pen(Color.FromArgb(110, line), 1f) { DashStyle = DashStyle.Dot }) g.DrawLine(pen, ball.X, ball.Y, ball.X, baseY);
            float amp = d.Paused ? 0 : (float)Math.Min(1, d.Rate / scale), r0 = Px(7);
            for (int k = 3; k >= 1; k--)
            {
                float rr = r0 + amp * Px(4) * k;
                using (var b = new SolidBrush(Color.FromArgb((int)(18 + 14 * amp), line))) g.FillEllipse(b, ball.X - rr, ball.Y - rr, rr * 2, rr * 2);
            }
            using (var b = new SolidBrush(line)) g.FillEllipse(b, ball.X - r0, ball.Y - r0, r0 * 2, r0 * 2);
            using (var pen = new Pen(Theme.Card, Px(2.5))) g.DrawEllipse(pen, ball.X - r0, ball.Y - r0, r0 * 2, r0 * 2);

            // Sprechblase am Ball: Tempo und Restzeit
            string b1 = d.Paused ? L.T("Angehalten") : Fmt.Bytes((long)d.Rate) + "/s";
            string b2 = d.Paused ? L.T("Fortsetzen mit F8") : d.Remaining.HasValue ? string.Format(L.T("noch ca. {0}"), Fmt.Duration(d.Remaining.Value)) : L.T("Restzeit wird ermittelt");
            var s1 = TextRenderer.MeasureText(b1, bubbleFont); var s2 = TextRenderer.MeasureText(b2, bubbleFont2);
            int bw = Math.Max(s1.Width, s2.Width) + Px(14), bh = s1.Height + s2.Height + Px(8);
            float bx = ball.X + Px(12), by = ball.Y - bh - Px(8);
            if (bx + bw > plot.Right - Px(4)) bx = ball.X - Px(12) - bw;
            if (bx < plot.X + Px(4)) bx = plot.X + Px(4);
            if (by < plot.Y + Px(4)) by = Math.Min(ball.Y + Px(12), plot.Bottom - bh - Px(4));
            var br = new RectangleF(bx, by, bw, bh);
            Theme.FillRound(g, Theme.Heading, Color.Empty, br, Px(6), 0);
            TextRenderer.DrawText(g, b1, bubbleFont, new Rectangle((int)bx + Px(7), (int)by + Px(4), bw, s1.Height), Theme.Card, one);
            TextRenderer.DrawText(g, b2, bubbleFont2, new Rectangle((int)bx + Px(7), (int)by + Px(4) + s1.Height, bw, s2.Height), Theme.Card, one);

            // Prozent-Skala
            int sy = plot.Bottom + Px(8);
            var bar = new RectangleF(left, sy, w, Px(5));
            Theme.FillRound(g, Theme.Soft, Color.Empty, bar, bar.Height / 2f, 0);
            float fw = (float)(w * Math.Max(0, Math.Min(100, d.Percent)) / 100.0);
            if (fw >= bar.Height) Theme.FillRound(g, line, Color.Empty, new RectangleF(left, sy, fw, bar.Height), bar.Height / 2f, 0);
            for (int t = 0; t <= 4; t++)
            {
                string lt = (t * 25) + " %";
                var ls = TextRenderer.MeasureText(lt, tileLabelFont);
                int lx = left + w * t / 4 - (t == 0 ? 0 : t == 4 ? ls.Width : ls.Width / 2);
                TextRenderer.DrawText(g, lt, tileLabelFont, new Point(lx, sy + Px(8)), Theme.Muted, TextFormatFlags.NoPrefix);
            }

            if (detail.Length > 0)
                TextRenderer.DrawText(g, L.T(detail), labelFont, new Rectangle(left, sy + Px(26), w, Height - sy - Px(28)), Theme.Muted, one);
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

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool hot = editable && CloseRect.Contains(e.Location);
            if (hot != hotClose) { hotClose = hot; Invalidate(CloseRect); }
            Cursor = hot || StatAt(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hotClose) { hotClose = false; Invalidate(CloseRect); } }

        /// <summary>Tempokurve klein zeichnen (Kopfleiste): Fläche, Linie und Ball bis zum aktuellen Fortschritt.</summary>
        public void DrawMiniCurve(Graphics g, RectangleF r, Color c)
        {
            var d = live;
            if (d == null) return;
            double scale = Math.Max(1, Math.Max(d.Peak, d.Rate));
            float baseY = r.Bottom - 1, span = r.Height - Theme.Px(6);
            Func<double, float> Y = v => baseY - Theme.Px(2) - (float)(Math.Min(1, v / scale) * span);
            float edgeX = r.X + (float)(r.Width * Math.Max(0, Math.Min(100, d.Percent)) / 100.0);
            var pts = new List<PointF>();
            for (int i = 0; i <= histLast && i < hist.Length; i++)
            {
                double sum = 0; int n = 0;
                for (int j = i - 2; j <= i + 2; j++) if (j >= 0 && j <= histLast && histHas[j]) { sum += hist[j]; n++; }
                pts.Add(new PointF(Math.Min(edgeX, r.X + (float)((i + 0.5) / hist.Length * r.Width)), Y(n > 0 ? sum / n : 0)));
            }
            var ball = new PointF(edgeX, Y(d.Paused ? (histLast >= 0 ? hist[histLast] : 0) : d.Rate));
            pts.Add(ball);
            if (pts.Count >= 2)
            {
                var poly = new List<PointF>(pts) { new PointF(ball.X, baseY), new PointF(pts[0].X, baseY) };
                using (var b = new SolidBrush(Color.FromArgb(60, c))) g.FillPolygon(b, poly.ToArray());
                using (var pen = new Pen(c, Theme.Px(1.6)) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts.ToArray());
            }
            float r0 = Theme.Px(4);
            using (var b = new SolidBrush(Color.FromArgb(70, c))) g.FillEllipse(b, ball.X - r0 * 2, ball.Y - r0 * 2, r0 * 4, r0 * 4);
            using (var b = new SolidBrush(c)) g.FillEllipse(b, ball.X - r0, ball.Y - r0, r0 * 2, r0 * 2);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (editable && e.Button == MouseButtons.Left && CloseRect.Contains(e.Location)) { HideRequested?.Invoke(); return; }
            int i = StatAt(e.Location);
            if (i >= 0 && e.Button == MouseButtons.Left) stats[i].Click();
            base.OnMouseClick(e);
        }

        protected override void Dispose(bool disposing) { if (disposing) { anim.Dispose(); bigFont.Dispose(); tileLabelFont.Dispose(); tileValueFont.Dispose(); smallFont.Dispose(); bubbleFont.Dispose(); bubbleFont2.Dispose(); } base.Dispose(disposing); }
    }
}
