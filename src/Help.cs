using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Hilfe (neu in 1.8)
    //  1. Hilfe-Punkte: kleine „?“ an den Kacheln, ein Klick zeigt eine kurze Erklärung.
    //  2. Ganze Hilfe: bebilderte Anleitung (Deutsch/Englisch), in der exe enthalten, öffnet im Browser (F1).
    //  Die Texte stehen hier auf Deutsch; die Übersetzung kommt wie überall aus dem Sprachpaket.
    // =========================================================================
    internal sealed class HelpTopic
    {
        public string Id, Anchor, Title;
        public string[] Lines;
    }

    internal static class HelpTopics
    {
        private static readonly Dictionary<string, HelpTopic> all = new Dictionary<string, HelpTopic>();

        public static HelpTopic Get(string id) => id != null && all.TryGetValue(id, out var t) ? t : null;
        public static IEnumerable<HelpTopic> All => all.Values;

        private static void Add(string id, string anchor, string title, params string[] lines) =>
            all[id] = new HelpTopic { Id = id, Anchor = anchor, Title = title, Lines = lines };

        static HelpTopics()
        {
            Add("paths", "pfade", "Quelle und Ziel",
                "Quelle: der Ordner, aus dem kopiert wird.",
                "Ziel: der Ordner, in den kopiert wird. Fehlt er, wird er angelegt.",
                "Ordner mit „Durchsuchen …“ auswählen oder einfach mit der Maus ins Feld ziehen.",
                "Der Knopf mit den zwei Pfeilen tauscht Quelle und Ziel.");
            Add("mode", "modus", "Modus",
                "Kopieren: Neues und Geändertes kommt ins Ziel. Gelöscht wird nichts.",
                "Verschieben: erst kopieren, dann in der Quelle löschen.",
                "Synchronisieren: Das Ziel wird ein genaues Abbild der Quelle. Was es in der Quelle nicht gibt, wird im Ziel gelöscht.",
                "Abgleichen: beide Ordner in beide Richtungen auf denselben Stand bringen. Die neuere Datei gewinnt.",
                "Tipp: Vor dem Verschieben und Synchronisieren erst einen Testlauf machen.");
            Add("opt0", "zeitstempel", "Optionen › Zeitstempel",
                "Dateien behalten immer ihr Original-Datum.",
                "Mit den Schaltern hier behalten auch die Ordner ihr Datum.",
                "Die 2-Sekunden-Toleranz hilft bei NAS-Geräten und USB-Sticks: Sie verhindert unnötiges Neukopieren.");
            Add("opt1", "kopieren", "Optionen › Kopieren",
                "Hier legen Sie fest, ob Unterordner mitkopiert werden.",
                "Bei Fehlern versucht es das Programm mehrmals, mit einer Wartezeit dazwischen.",
                "„Neuere Dateien im Ziel nicht überschreiben“ schützt neuere Stände im Ziel.");
            Add("opt2", "tempo", "Optionen › Tempo",
                "Schonend: langsamer, der PC bleibt gut bedienbar.",
                "Ausgewogen: empfohlen für die meisten Fälle.",
                "Schnell und Maximal: für NAS, SSD und schnelle Netzwerke.",
                "Mit dem Tempolimit bleibt die Leitung für andere frei.");
            Add("opt3", "filter", "Optionen › Filter",
                "Hier wählen Sie aus, welche Dateien kopiert werden.",
                "Beispiel: *.jpg kopiert nur Bilder im JPG-Format.",
                "Dateien und Ordner lassen sich ausschließen – auch nach Alter und Größe.");
            Add("opt4", "sicherheit", "Optionen › Sicherheit",
                "Prüfen: vergleicht nach dem Kopieren Quelle und Ziel.",
                "Versionen aufheben: Was überschrieben oder gelöscht würde, kommt vorher in einen Versionsordner.",
                "„Wenn fertig“ legt fest, was nach dem Lauf passiert, z. B. den PC herunterfahren.");
            Add("opt5", "protokoll", "Optionen › Protokoll",
                "Protokolldatei: schreibt alles in eine Textdatei.",
                "Bericht: erstellt nach dem Lauf eine Übersicht als PDF oder HTML.",
                "Weitere Parameter: für Kenner – sie gehen unverändert an robocopy.");
            Add("cmd", "befehl", "Robocopy-Befehl",
                "Das Programm bedient im Hintergrund das Windows-Werkzeug robocopy.",
                "Hier steht der genaue Befehl, der ausgeführt wird.",
                "Mit „Kopieren“ kommt er in die Zwischenablage, z. B. für eigene Skripte.");
            Add("run", "starten", "Testlauf und Starten",
                "Testlauf (F6): zeigt, was passieren würde. Es wird nichts verändert.",
                "Starten (F5): führt den Vorgang wirklich aus.",
                "Pause (F8) hält an. Stoppen bricht ab – bereits Kopiertes bleibt erhalten.",
                "Danach sehen Sie Ergebnis, Dauer und mögliche Fehler.");
            Add("out", "ausgabe", "Ausgabe",
                "Hier sehen Sie, was gerade passiert.",
                "Übersicht: nur das Wichtigste. Alle: jede einzelne Zeile.",
                "Nur Fehler & Warnungen: zeigt nur Probleme – auch mit F9.",
                "Mit F11 wird die Ausgabe ein eigenes Fenster, z. B. für den zweiten Bildschirm.");
        }
    }

    /// <summary>Kleiner runder „?“-Knopf; ein Klick öffnet die Erklärung.</summary>
    internal sealed class HelpDot : Control
    {
        private readonly Func<string> topic;
        private bool hover;
        private readonly Font font = Theme.SemiBold(8.25f);
        internal bool Open;

        public HelpDot(string topicId) : this(() => topicId) { }

        public HelpDot(Func<string> topic)
        {
            this.topic = topic;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.StandardClick, true);
            SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, false);
            TabStop = false;
            Cursor = Cursors.Hand;
            Size = new Size(Theme.Px(18), Theme.Px(18));
            Margin = new Padding(Theme.Px(8), Theme.Px(13), 0, 0);
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = L.T("Hilfe");
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            var t = HelpTopics.Get(topic());
            if (t != null) HelpPopup.Toggle(this, t);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.ParentBack(this));
            Theme.Smooth(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = Open ? Theme.Primary : hover ? Theme.Soft : Theme.Card, line = Open || hover ? Theme.Primary : Theme.BorderStrong;
            Theme.FillRound(g, fill, line, r, r.Height / 2f, 1.2f);
            TextRenderer.DrawText(g, "?", font, new Rectangle(Theme.Px(1), 0, Width, Height), Open ? Color.White : hover ? Theme.Primary : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>Erklär-Fenster zu einem Hilfe-Punkt: Titel, kurze Sätze, Verweis auf die ganze Hilfe.</summary>
    internal sealed class HelpPopup : Form, IMessageFilter
    {
        private static HelpPopup current;
        private readonly HelpTopic topic;
        private readonly HelpDot dot;
        private readonly string title, more;
        private readonly List<(Rectangle rect, string text, bool tip)> lines = new List<(Rectangle, string, bool)>();
        private readonly Font titleFont = Theme.SemiBold(10.5f), textFont = Theme.Regular(9.25f), linkFont = Theme.SemiBold(9.25f);
        private Rectangle linkRect, closeRect;
        private bool hotLink, hotClose;
        private const TextFormatFlags Wrap = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;

        /// <summary>Öffnet die Erklärung am Punkt – oder schließt sie, wenn sie dort schon offen ist.</summary>
        public static void Toggle(HelpDot dot, HelpTopic topic)
        {
            bool same = current != null && !current.IsDisposed && current.dot == dot;
            CloseCurrent();
            if (same) return;
            current = new HelpPopup(dot, topic);
            dot.Open = true; dot.Invalidate();
            Application.AddMessageFilter(current);
            current.Show(dot.FindForm());
        }

        /// <summary>Ein Mausklick irgendwo außerhalb schließt die Erklärung (der Punkt selbst schaltet um).</summary>
        public bool PreFilterMessage(ref Message m)
        {
            const int WM_LBUTTONDOWN = 0x201, WM_RBUTTONDOWN = 0x204, WM_MBUTTONDOWN = 0x207, WM_NCLBUTTONDOWN = 0xA1;
            if (m.Msg != WM_LBUTTONDOWN && m.Msg != WM_RBUTTONDOWN && m.Msg != WM_MBUTTONDOWN && m.Msg != WM_NCLBUTTONDOWN) return false;
            if (IsDisposed || !IsHandleCreated || m.HWnd == Handle || (!dot.IsDisposed && dot.IsHandleCreated && m.HWnd == dot.Handle)) return false;
            if (current == this) CloseCurrent();
            return false;
        }

        public static void CloseCurrent()
        {
            var c = current;
            current = null;
            if (c != null && !c.IsDisposed) c.Close();
        }

        private HelpPopup(HelpDot dot, HelpTopic topic)
        {
            this.dot = dot; this.topic = topic;
            title = L.T(topic.Title);
            more = L.T("Ganze Hilfe öffnen (F1)");
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Card;
            KeyPreview = true;
            DoubleBuffered = true;

            int pad = Theme.Px(16), width = Theme.Px(370), indent = Theme.Px(14), inner = width - 2 * pad;
            int y = pad + TextRenderer.MeasureText(title, titleFont, new Size(inner - Theme.Px(24), 0), Wrap).Height + Theme.Px(8);
            foreach (string raw in topic.Lines)
            {
                string text = L.T(raw);
                bool tip = raw.StartsWith("Tipp:", StringComparison.Ordinal);
                int w = inner - indent;
                var size = TextRenderer.MeasureText(text, textFont, new Size(w, 0), Wrap);
                lines.Add((new Rectangle(pad + indent, y, w, size.Height), text, tip));
                y += size.Height + Theme.Px(7);
            }
            y += Theme.Px(5);
            var ls = Theme.Measure(more + "  ›", linkFont);
            linkRect = new Rectangle(pad, y, ls.Width + Theme.Px(4), ls.Height + Theme.Px(4));
            closeRect = new Rectangle(width - Theme.Px(34), Theme.Px(10), Theme.Px(24), Theme.Px(24));
            ClientSize = new Size(width, linkRect.Bottom + pad - Theme.Px(4));

            // unter dem Punkt, auf dem Bildschirm bleiben
            var p = dot.PointToScreen(new Point(-Theme.Px(12), dot.Height + Theme.Px(6)));
            var area = Screen.FromControl(dot).WorkingArea;
            if (p.X + Width > area.Right - 4) p.X = area.Right - 4 - Width;
            if (p.X < area.Left + 4) p.X = area.Left + 4;
            if (p.Y + Height > area.Bottom - 4) p.Y = dot.PointToScreen(Point.Empty).Y - Height - Theme.Px(6);
            Location = p;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                if (Environment.OSVersion.Platform == PlatformID.Win32NT) cp.ClassStyle |= 0x20000;     // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.RoundPopup(Handle); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (current == this) CloseCurrent(); }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            Application.RemoveMessageFilter(this);
            if (current == this) current = null;
            if (!dot.IsDisposed) { dot.Open = false; dot.Invalidate(); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); }
            else if (e.KeyCode == Keys.F1 || e.KeyCode == Keys.Enter) { e.Handled = true; OpenHelp(); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool l = linkRect.Contains(e.Location), c = closeRect.Contains(e.Location);
            if (l == hotLink && c == hotClose) return;
            hotLink = l; hotClose = c;
            Cursor = l || c ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hotLink || hotClose) { hotLink = hotClose = false; Cursor = Cursors.Default; Invalidate(); } }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            if (linkRect.Contains(e.Location)) OpenHelp();
            else if (closeRect.Contains(e.Location)) Close();
        }

        private void OpenHelp()
        {
            var owner = Owner;
            string anchor = topic.Anchor;
            Close();
            HelpCenter.Open(owner, anchor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Card);
            if (!Theme.PopupsRounded)
                using (var pen = new Pen(Theme.BorderStrong)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(Theme.Primary)) g.FillRectangle(b, 0, 0, Width, Theme.Px(3));
            int pad = Theme.Px(16);
            TextRenderer.DrawText(g, title, titleFont, new Rectangle(pad, pad, Width - 2 * pad - Theme.Px(24), Theme.Px(60)), Theme.Heading, Wrap);
            Theme.Smooth(g);
            foreach (var (rect, text, tip) in lines)
            {
                float d = Theme.Px(5);
                using (var b = new SolidBrush(tip ? Theme.Warning : Theme.Primary))
                    g.FillEllipse(b, pad + Theme.Px(1), rect.Y + Theme.Px(6), d, d);
                TextRenderer.DrawText(g, text, textFont, rect, Theme.Text, Wrap);
            }
            TextRenderer.DrawText(g, more + "  ›", linkFont, linkRect, hotLink ? Theme.PrimaryPressed : Theme.Primary,
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            if (hotLink)
                using (var pen = new Pen(Theme.PrimaryPressed)) g.DrawLine(pen, linkRect.X + Theme.Px(3), linkRect.Bottom - Theme.Px(2), linkRect.Right - Theme.Px(6), linkRect.Bottom - Theme.Px(2));
            // Schließen-Kreuz
            if (hotClose) Theme.FillRound(g, Theme.Soft, Color.Empty, closeRect, Theme.Px(6), 0);
            float cx = closeRect.X + closeRect.Width / 2f, cy = closeRect.Y + closeRect.Height / 2f, u = Theme.Px(4);
            using (var pen = new Pen(hotClose ? Theme.Heading : Theme.Muted, Theme.Px(1) * 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, cx - u, cy - u, cx + u, cy + u);
                g.DrawLine(pen, cx - u, cy + u, cx + u, cy - u);
            }
        }
    }

    /// <summary>Die ganze, bebilderte Hilfe: steckt als HTML-Datei in der exe und wird im Standard-Browser geöffnet.</summary>
    internal static class HelpCenter
    {
        /// <summary>Deutsch – oder Englisch für jedes andere Sprachpaket.</summary>
        public static string Language => string.Equals(L.Code, "de", StringComparison.OrdinalIgnoreCase) || !L.Active ? "de" : "en";

        /// <summary>Zuletzt geöffnete Datei (für Tests und Statusmeldungen).</summary>
        public static string LastFile { get; private set; }

        /// <summary>Hilfe öffnen, optional gleich an einer Sprungmarke (z. B. „modus“).</summary>
        public static bool Open(IWin32Window owner, string anchor = null)
        {
            try
            {
                string lang = Language;
                string name = lang == "de" ? "HPC-CopySync-Hilfe.html" : "HPC-CopySync-Help.html";
                string file = Extract("hilfe-" + lang + ".html", name);
                string open = file;
                if (!string.IsNullOrEmpty(anchor))
                {
                    // Browser verlieren die Sprungmarke, wenn man sie beim Öffnen einer Datei mitgibt – deshalb über eine kleine Weiterleitung
                    open = Path.Combine(Path.GetDirectoryName(file), "Hilfe-oeffnen.html");
                    string target = Uri.EscapeUriString(name) + "#" + anchor;
                    File.WriteAllText(open, "<!doctype html><meta charset=\"utf-8\"><meta http-equiv=\"refresh\" content=\"0; url=" + target + "\">" +
                                            "<script>location.replace('" + target + "')</script><a href=\"" + target + "\">Hilfe / Help</a>", new UTF8Encoding(false));
                }
                LastFile = open;
                if (AppPaths.TestEnv("HPC_COPYSYNC_HELP_NOOPEN") == null)
                    Process.Start(new ProcessStartInfo(open) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                HpcDialog.Show(owner, "Hilfe", "Die Hilfe ließ sich nicht öffnen:\n" + ex.Message, MessageBoxIcon.Warning, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1);
                return false;
            }
        }

        /// <summary>Hilfedatei aus der exe in den Datenordner legen (bei Bedarf in den Temp-Ordner) und den Pfad liefern.</summary>
        private static string Extract(string resource, string name)
        {
            byte[] data;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (s == null) throw new FileNotFoundException(resource);
                data = new byte[s.Length];
                int n = 0;
                while (n < data.Length) { int r = s.Read(data, n, data.Length - n); if (r <= 0) break; n += r; }
            }
            foreach (string dir in new[] { AppPaths.Help, Path.Combine(Path.GetTempPath(), "HPC-CopySync-Hilfe") })
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    string file = Path.Combine(dir, name);
                    try { File.WriteAllBytes(file, data); }
                    catch when (File.Exists(file) && new FileInfo(file).Length == data.Length) { }      // gerade im Browser geöffnet und unverändert
                    return file;
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            }
            throw new IOException(L.T("Kein beschreibbarer Ordner für die Hilfedatei."));
        }
    }
}
