using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Tausch-Knopf zwischen Quelle und Ziel (neu in 1.8): zwei gegenläufige Pfeile
    // =========================================================================
    internal sealed class SwapButton : Control
    {
        private bool hover, down;

        public SwapButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Cursor = Cursors.Hand;
            Size = new Size(Theme.Px(34), Theme.Px(50));
            Anchor = AnchorStyles.None;
            Margin = new Padding(Theme.Px(2), 0, Theme.Px(4), 0);
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = L.T("Quelle und Ziel tauschen");
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Focus(); Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            bool hot = Enabled && (hover || Focused);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, !Enabled ? Theme.Surface : down ? Theme.Soft : hover ? Theme.Soft : Theme.Card, hot ? Theme.Primary : Theme.BorderStrong, r, Theme.Px(9), hot ? 1.6f : 1f);

            // Pfeil nach oben (links) und nach unten (rechts)
            float u = Theme.Px(1), cx = Width / 2f, cy = Height / 2f, half = 9 * u, off = 5 * u, head = 4 * u;
            using var pen = new Pen(Enabled ? Theme.Primary : Theme.Disabled, 1.9f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            float xl = cx - off, xr = cx + off;
            g.DrawLine(pen, xl, cy + half, xl, cy - half);
            g.DrawLines(pen, new[] { new PointF(xl - head, cy - half + head), new PointF(xl, cy - half), new PointF(xl + head, cy - half + head) });
            g.DrawLine(pen, xr, cy - half, xr, cy + half);
            g.DrawLines(pen, new[] { new PointF(xr - head, cy + half - head), new PointF(xr, cy + half), new PointF(xr + head, cy + half - head) });
        }
    }
}
