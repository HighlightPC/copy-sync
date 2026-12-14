using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RobocopyUI
{
    /// <summary>Meldungsfenster im HPC-Design (ersetzt MessageBox).</summary>
    internal sealed class HpcDialog : Form
    {
        private readonly MessageBoxIcon icon;
        private readonly Color tone;

        private static int Px(double v) => Theme.Px(v);

        public static DialogResult Show(IWin32Window owner, string heading, string text, MessageBoxIcon icon,
                                        MessageBoxButtons buttons, MessageBoxDefaultButton def)
        {
            using var dlg = new HpcDialog(L.T(heading), L.T(text), icon, buttons, def);
            return owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
        }

        private HpcDialog(string heading, string text, MessageBoxIcon icon, MessageBoxButtons buttons, MessageBoxDefaultButton def)
        {
            this.icon = icon;
            bool danger = icon == MessageBoxIcon.Warning && buttons == MessageBoxButtons.YesNo;
            tone = icon == MessageBoxIcon.Error || danger ? Theme.Accent
                 : icon == MessageBoxIcon.Warning ? Theme.Warning
                 : Theme.Primary;

            heading ??= icon == MessageBoxIcon.Error ? "Fehler"
                      : icon == MessageBoxIcon.Warning ? (danger ? "Bitte bestätigen" : "Bitte prüfen")
                      : icon == MessageBoxIcon.Question ? "Rückfrage" : "Hinweis";
            heading = L.T(heading);

            Text = "HPC Copy&Sync";
            Font = Theme.Regular(9.75f);
            BackColor = Theme.Card;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // --- Inhalt (manuell vermessen – unabhängig von AutoSize-Eigenheiten) ---
            var inner = new Panel { BackColor = Theme.Card, Location = Point.Empty };
            var innerSize = BuildRichText(inner, heading, text);
            inner.Size = innerSize;

            int maxH = Px(560);
            bool needScroll = innerSize.Height > maxH;
            var scroller = new Panel { AutoScroll = needScroll, BackColor = Theme.Card };
            scroller.Controls.Add(inner);
            scroller.Size = new Size(innerSize.Width + (needScroll ? SystemInformation.VerticalScrollBarWidth + Px(8) : 0),
                                     Math.Min(innerSize.Height, maxH));

            int padL = Px(76), padT = Px(24), padR = Px(28), padB = Px(22);
            int formW = Math.Max(scroller.Width + padL + padR, Px(420));
            int contentH = scroller.Height + padT + padB;
            var content = new Panel { BackColor = Theme.Card, Dock = DockStyle.Top, Height = contentH };
            scroller.Location = new Point(padL, padT);
            content.Controls.Add(scroller);
            content.Paint += (s, e) => PaintBadge(e.Graphics);

            // --- Knöpfe ---------------------------------------------------------
            var bar = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Top, BackColor = Theme.Surface,
                Padding = new Padding(Px(16), Px(12), Px(16), Px(12)), WrapContents = false
            };
            bar.Paint += (s, e) => { using var pen = new Pen(Theme.Border); e.Graphics.DrawLine(pen, 0, 0, bar.Width, 0); };

            Button first, second = null;
            if (buttons == MessageBoxButtons.YesNo)
            {
                var yes = new FlatButton("Ja", danger ? ButtonKind.Danger : ButtonKind.Primary, 100, 36) { DialogResult = DialogResult.Yes };
                var no = new FlatButton("Nein", ButtonKind.Secondary, 100, 36) { DialogResult = DialogResult.No };
                bar.Controls.Add(no);
                bar.Controls.Add(yes);
                first = yes; second = no;
                CancelButton = no;
            }
            else
            {
                var ok = new FlatButton("OK", ButtonKind.Primary, 100, 36) { DialogResult = DialogResult.OK };
                bar.Controls.Add(ok);
                first = ok;
                CancelButton = ok;
            }
            var defaultButton = def == MessageBoxDefaultButton.Button2 && second != null ? second : first;
            AcceptButton = defaultButton;
            Shown += (o, e) => defaultButton.Focus();

            int barH = Px(36) + Px(24);
            bar.AutoSize = false;
            bar.Height = barH;
            Controls.Add(bar);
            Controls.Add(content);
            ClientSize = new Size(formW, contentH + barH);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.TintTitleBar(Handle);
        }

        private void PaintBadge(Graphics g)
        {
            Theme.Smooth(g);
            int d = Px(36), x = Px(24), y = Px(24);
            using (var b = new SolidBrush(Color.FromArgb(32, tone))) g.FillEllipse(b, x - Px(4), y - Px(4), d + Px(8), d + Px(8));
            using (var b = new SolidBrush(tone)) g.FillEllipse(b, x, y, d, d);
            string glyph = icon == MessageBoxIcon.Error ? "×" : icon == MessageBoxIcon.Warning ? "!" : icon == MessageBoxIcon.Question ? "?" : "i";
            using var f = Theme.SemiBold(glyph == "×" ? 17f : 14f);
            TextRenderer.DrawText(g, glyph, f, new Rectangle(x, y - Px(1), d, d), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        /// <summary>
        /// Einfache Formatierung: Zeilen in GROSSBUCHSTABEN = Zwischenüberschrift,
        /// Zeilen „  8   Text“ = Code-Tabelle, „•“ = Aufzählung, sonst Fließtext (mit Umbruch).
        /// Alle Größen werden mit TextRenderer gemessen und absolut positioniert.
        /// </summary>
        private Size BuildRichText(Panel host, string heading, string text)
        {
            const TextFormatFlags F = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
            Font body = Font, head = Theme.SemiBold(13f), sub = Theme.SemiBold(9f);
            int chipW = Px(40), chipGap = Px(10), bulletIndent = Px(14);

            var lines = (text ?? "").Replace("\r\n", "\n").Split('\n');

            // Breite: so schmal wie möglich, höchstens 500 px
            int maxW = Px(500), want = TextRenderer.MeasureText(heading, head, Size.Empty, TextFormatFlags.NoPrefix).Width;
            foreach (var raw in lines)
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                var m = Regex.Match(raw, @"^\s*(\d{1,3})\s{2,}(.+)$");
                int w = m.Success ? chipW + chipGap + TextRenderer.MeasureText(m.Groups[2].Value, body, Size.Empty, TextFormatFlags.NoPrefix).Width
                                  : TextRenderer.MeasureText(t, IsHeading(t) ? sub : body, Size.Empty, TextFormatFlags.NoPrefix).Width + (t.StartsWith("•") ? bulletIndent : 0);
                want = Math.Max(want, w);
            }
            int width = Math.Min(maxW, want + Px(4));

            int y = 0;
            Label Add(string t, Font f, Color c, int x, int w)
            {
                var size = TextRenderer.MeasureText(t, f, new Size(w, int.MaxValue), F);
                var l = new Label
                {
                    Text = t, Font = f, ForeColor = c, UseMnemonic = false, AutoSize = false, BackColor = Theme.Card,
                    Location = new Point(x, y), Size = new Size(w, size.Height + Px(2))
                };
                host.Controls.Add(l);
                return l;
            }

            var hl = Add(heading, head, Theme.Heading, 0, width);
            y += hl.Height + Px(6);

            bool gap = false;
            foreach (var raw in lines)
            {
                string t = raw.Trim();
                if (t.Length == 0) { gap = true; continue; }
                if (gap) { y += Px(8); gap = false; }

                var m = Regex.Match(raw, @"^\s*(\d{1,3})\s{2,}(.+)$");
                if (IsHeading(t))
                {
                    y += Px(4);
                    var l = Add(t, sub, Theme.Primary, 0, width);
                    y += l.Height + Px(2);
                }
                else if (m.Success)
                {
                    var chip = new CodeChip(m.Groups[1].Value) { Location = new Point(0, y) };
                    host.Controls.Add(chip);
                    int y0 = y;
                    y += Px(3);
                    var l = Add(m.Groups[2].Value, body, Theme.Text, chipW + chipGap, width - chipW - chipGap);
                    y = Math.Max(y0 + chip.Height, y + l.Height) + Px(4);
                }
                else if (t.StartsWith("•"))
                {
                    Add("•", body, Theme.Primary, 0, bulletIndent);
                    var l = Add(t.Substring(1).Trim(), body, Theme.Text, bulletIndent, width - bulletIndent);
                    y += l.Height + Px(3);
                }
                else
                {
                    var l = Add(t, body, Theme.Text, 0, width);
                    y += l.Height + Px(1);
                }
            }
            return new Size(width, y);
        }

        private static bool IsHeading(string t) =>
            t.Length > 3 && t == t.ToUpperInvariant() && Regex.IsMatch(t, "[A-ZÄÖÜ]{3}") && !t.StartsWith("•");

        private sealed class CodeChip : Control
        {
            public CodeChip(string text)
            {
                Text = text;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                Font = new Font("Consolas", 9.5f, FontStyle.Bold);
                Size = new Size(Px(40), Px(24));
                Margin = new Padding(0, Px(1), 0, 0);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(Theme.Card);
                Theme.Smooth(g);
                int code = int.TryParse(Text, out var c) ? c : 0;
                var bg = code >= 8 ? Color.FromArgb(253, 236, 236) : Theme.Soft;
                var fg = code >= 8 ? Theme.Error : Theme.PrimaryPressed;
                Theme.FillRound(g, bg, Color.Empty, new RectangleF(0, 0, Width - 1, Height - 1), Px(6), 0);
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    /// <summary>„Über“-Fenster mit Logo.</summary>
    internal sealed class AboutDialog : Form
    {
        private static int Px(double v) => Theme.Px(v);

        /// <summary>Internetseite des Herausgebers (Über-Fenster).</summary>
        public const string Website = "https://www.highlight-pc.de";

        public AboutDialog(Image logo, string appName, string version, string settingsDir)
        {
            Text = "Über " + appName;
            Font = Theme.Regular(9.75f);
            BackColor = Theme.Card;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Px(480), Px(560));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var head = new Panel { Dock = DockStyle.Top, Height = Px(130), BackColor = Theme.Dark };
            head.Paint += (s, e) =>
            {
                var g = e.Graphics;
                using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(head.ClientRectangle, Theme.Dark, Theme.DarkDeep, 45f))
                    g.FillRectangle(br, head.ClientRectangle);
                if (logo != null)
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    int h = Px(84), w = (int)(logo.Width * (h / (float)logo.Height));
                    g.DrawImage(logo, new Rectangle((head.Width - w) / 2, (head.Height - h) / 2, w, h));
                }
                using var accent = new SolidBrush(Theme.Accent);
                g.FillRectangle(accent, 0, head.Height - Px(3), head.Width, Px(3));
            };

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(Px(28), Px(20), Px(28), Px(8)), BackColor = Theme.Card };
            Label Lbl(string t, Font f, Color c, int top = 0) => new Label
            {
                Text = L.T(t), AutoSize = true, Font = f, ForeColor = c, UseMnemonic = false,
                MaximumSize = new Size(Px(420), 0), Margin = new Padding(0, Px(top), 0, 0)
            };
            body.Controls.Add(Lbl(appName, Theme.SemiBold(16f), Theme.Heading));
            body.Controls.Add(Lbl("Version " + version + "  ·  Highlight PC", Theme.Regular(9.5f), Theme.Primary, 2));
            body.Controls.Add(Lbl("Kopieren, Verschieben und Synchronisieren von Dateien und Ordnern – auch auf Netzlaufwerke – " +
                                "mit Erhalt der Original-Zeitstempel. Grafische Oberfläche für das in Windows enthaltene robocopy.",
                                Theme.Regular(9.75f), Theme.Text, 14));
            body.Controls.Add(Lbl("Einstellungen und Profile", Theme.SemiBold(9f), Theme.Muted, 14));
            body.Controls.Add(Lbl(settingsDir, new Font("Consolas", 9f), Theme.Text, 2));
            body.Controls.Add(Lbl("Freie Software unter der GNU General Public License, Version 3 (GPL-3.0). Ohne jede Gewährleistung. " +
                                "Der Quellcode ist öffentlich; Weitergabe und Änderung sind unter den Bedingungen der Lizenz erlaubt.",
                                Theme.Regular(8.75f), Theme.Muted, 14));
            body.Controls.Add(Lbl("© 2026 Highlight PC · Entwickelt von Highlight PC", Theme.SemiBold(9f), Theme.Text, 10));
            var web = new LinkLabel
            {
                Text = Website.Replace("https://", ""), AutoSize = true, Font = Theme.Regular(9.5f), Margin = new Padding(0, Px(2), 0, 0),
                LinkColor = Theme.Primary, ActiveLinkColor = Theme.Primary, LinkBehavior = LinkBehavior.HoverUnderline, BackColor = Theme.Card
            };
            web.LinkClicked += (s, e) => { try { System.Diagnostics.Process.Start(Website); } catch { } };
            body.Controls.Add(web);

            // Lizenzbestimmungen (Fenster mit Kurzfassung und vollständigem Text) und Datenschutzerklärung
            var legal = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, Px(8), 0, 0), BackColor = Theme.Card };
            var license = LicenseText.Link(L.T("Lizenzbestimmungen"), null, Theme.Card);
            license.Margin = new Padding(0, 0, Px(18), 0);
            license.LinkClicked += (s, e) => { using var d = new LicenseDialog(); d.ShowDialog(this); };
            var privacy = LicenseText.Link(L.T("Datenschutzerklärung"), LicenseText.PrivacyUrl, Theme.Card);
            privacy.Margin = new Padding(0);
            legal.Controls.Add(license);
            legal.Controls.Add(privacy);
            body.Controls.Add(legal);

            var bar = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, BackColor = Theme.Surface,
                Padding = new Padding(Px(16), Px(12), Px(16), Px(12)), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            bar.Paint += (s, e) => { using var pen = new Pen(Theme.Border); e.Graphics.DrawLine(pen, 0, 0, bar.Width, 0); };
            var ok = new FlatButton("Schließen", ButtonKind.Primary, 110, 36) { DialogResult = DialogResult.OK };
            bar.Controls.Add(ok);
            AcceptButton = CancelButton = ok;

            Controls.Add(body);
            Controls.Add(bar);
            Controls.Add(head);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.TintTitleBar(Handle);
        }
    }

    /// <summary>Eingabefenster im HPC-Design (mehrzeilig, z. B. zum Einfügen eines robocopy-Befehls).</summary>
    internal sealed class InputDialog : Form
    {
        private static int Px(double v) => Theme.Px(v);
        private readonly TextBox box;

        public static string Show(IWin32Window owner, string heading, string info, string initial, string okText)
        {
            using var dlg = new InputDialog(heading, info, initial, okText);
            return dlg.ShowDialog(owner) == DialogResult.OK ? dlg.box.Text : null;
        }

        private InputDialog(string heading, string info, string initial, string okText)
        {
            Text = "HPC Copy&Sync";
            Font = Theme.Regular(9.75f);
            BackColor = Theme.Card;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            int w = Px(640), pad = Px(24);
            var head = new Label { Text = heading, Font = Theme.SemiBold(13f), ForeColor = Theme.Heading, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card };
            var hs = TextRenderer.MeasureText(heading, head.Font);
            head.SetBounds(pad, Px(20), w - 2 * pad, hs.Height + Px(2));
            var infoSize = TextRenderer.MeasureText(info, Font, new Size(w - 2 * pad, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            var lbl = new Label { Text = info, ForeColor = Theme.Muted, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card };
            lbl.SetBounds(pad, head.Bottom + Px(6), w - 2 * pad, infoSize.Height + Px(4));

            box = new TextBox
            {
                Multiline = true, AcceptsReturn = false, WordWrap = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 9.75f), ForeColor = Theme.Text, Text = initial ?? ""
            };
            var field = new FieldBox(box) { Location = new Point(pad, lbl.Bottom + Px(10)), Size = new Size(w - 2 * pad, Px(120)), Anchor = AnchorStyles.None };
            box.Font = new Font("Consolas", 9.75f);
            box.Dock = DockStyle.Fill;
            field.Padding = new Padding(Px(10), Px(8), Px(4), Px(8));

            var bar = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, BackColor = Theme.Surface, WrapContents = false,
                                            Padding = new Padding(Px(16), Px(12), Px(16), Px(12)) };
            bar.Paint += (s, e) => { using var pen = new Pen(Theme.Border); e.Graphics.DrawLine(pen, 0, 0, bar.Width, 0); };
            var ok = new FlatButton(okText, ButtonKind.Primary, 120, 36) { DialogResult = DialogResult.OK };
            var cancel = new FlatButton("Abbrechen", ButtonKind.Secondary, 100, 36) { DialogResult = DialogResult.Cancel };
            bar.Controls.Add(ok);
            bar.Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
            int barH = Px(60);
            int bodyH = field.Bottom + Px(20);
            bar.SetBounds(0, bodyH, w, barH);
            Controls.AddRange(new Control[] { head, lbl, field, bar });
            ClientSize = new Size(w, bodyH + barH);
            Shown += (o, e) => { box.Focus(); box.SelectAll(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.TintTitleBar(Handle);
        }
    }
}
