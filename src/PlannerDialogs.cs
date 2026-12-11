using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Grundgerüst für größere Dialoge: Überschrift, Erklärung, Inhalt, Knopfleiste
    // =========================================================================
    internal class HpcForm : Form
    {
        protected static int Px(double v) => Theme.Px(v);
        protected readonly int W, Pad;
        protected int Y;                                   // nächste freie Zeile im Inhalt
        protected readonly FlowLayoutPanel Bar;

        protected HpcForm(string heading, string info, int width)
        {
            Text = "HPC Copy&Sync";
            Font = Theme.Regular(9.75f);
            BackColor = Theme.Card;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception dx) { Diag.Ignored(dx); }

            heading = L.T(heading); info = L.T(info);
            W = Px(width); Pad = Px(24);
            var head = new Label { Text = heading, Font = Theme.SemiBold(13f), ForeColor = Theme.Heading, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card };
            var hs = TextRenderer.MeasureText(heading, head.Font);
            head.SetBounds(Pad, Px(20), W - 2 * Pad, hs.Height + Px(2));
            Controls.Add(head);
            Y = head.Bottom + Px(4);
            if (!string.IsNullOrEmpty(info)) AddText(info, Theme.Muted, Font);
            Y += Px(12);

            Bar = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, BackColor = Theme.Surface, WrapContents = false,
                                        Padding = new Padding(Px(16), Px(12), Px(16), Px(12)) };
            Bar.Paint += (s, e) => { using var pen = new Pen(Theme.Border); e.Graphics.DrawLine(pen, 0, 0, Bar.Width, 0); };
        }

        protected Label AddText(string text, Color color, Font font, int x = -1, int width = -1)
        {
            text = L.T(text);
            if (x < 0) x = Pad;
            if (width < 0) width = W - x - Pad;
            var sz = TextRenderer.MeasureText(text, font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            var l = new Label { Text = text, ForeColor = color, Font = font, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card };
            l.SetBounds(x, Y, width, sz.Height + Px(2));
            Controls.Add(l);
            Y = l.Bottom + Px(4);
            return l;
        }

        protected Label RowLabel(string text, int y, int h)
        {
            var l = new Label { Text = L.T(text), ForeColor = Theme.Text, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card, TextAlign = ContentAlignment.MiddleLeft };
            l.SetBounds(Pad, y, Px(100), h);
            Controls.Add(l);
            return l;
        }

        protected int FieldX => Pad + Px(104);

        protected FlatButton AddButton(string text, ButtonKind kind, int minWidth, DialogResult result = DialogResult.None)
        {
            var b = new FlatButton(text, kind, minWidth, 36);
            if (result != DialogResult.None) b.DialogResult = result;
            Bar.Controls.Add(b);
            return b;
        }

        protected void Finish()
        {
            Y += Px(14);
            Bar.SetBounds(0, Y, W, Px(60));
            Controls.Add(Bar);
            ClientSize = new Size(W, Bar.Bottom);
        }

        protected void Warn(string text) => HpcDialog.Show(this, null, text, MessageBoxIcon.Warning, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.TintTitleBar(Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            L.Apply(this);
            base.OnLoad(e);
        }

        /// <summary>Liste im HPC-Look: weiß, ohne Gitter, mit höheren Zeilen.</summary>
        protected static ListView NewList(params (string title, int width)[] cols)
        {
            var lv = new ListView
            {
                View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, BorderStyle = BorderStyle.None,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, Font = Theme.Regular(9.5f), ForeColor = Theme.Text, BackColor = Theme.Card,
                SmallImageList = new ImageList { ImageSize = new Size(1, Px(26)) }
            };
            foreach (var (t, w) in cols) lv.Columns.Add(t, Px(w));
            Theme.DarkScroll(lv);
            return lv;
        }

        /// <summary>Rahmen um eine Liste (wie FieldBox, aber für große Inhalte).</summary>
        protected Panel Framed(Control inner, int height)
        {
            var p = new Panel { BackColor = Theme.BorderStrong, Padding = new Padding(1) };
            p.SetBounds(Pad, Y, W - 2 * Pad, height);
            inner.Dock = DockStyle.Fill;
            p.Controls.Add(inner);
            Controls.Add(p);
            Y = p.Bottom + Px(8);
            return p;
        }

        protected FlowLayoutPanel Toolbar(params Control[] controls)
        {
            var f = new FlowLayoutPanel { WrapContents = false, BackColor = Theme.Card, AutoSize = false };
            foreach (var c in controls) { c.Margin = new Padding(0, 0, Px(8), 0); f.Controls.Add(c); }
            f.SetBounds(Pad, Y, W - 2 * Pad, Px(38));
            Controls.Add(f);
            Y = f.Bottom + Px(8);
            return f;
        }
    }

    // =========================================================================
    //  Warteschlange: mehrere Profile nacheinander
    // =========================================================================
    internal sealed class QueueDialog : HpcForm
    {
        public enum Choice { None, Start, DryRun, Schedule }
        public Choice Action { get; private set; }
        public List<string> Profiles { get; } = new List<string>();
        public bool StopOnError => tStop.Checked;

        private readonly ListView list;
        private readonly Label empty;
        private readonly ToggleSwitch tStop;
        private readonly FlatButton bUp, bDown, bRemove, bStart, bTest, bPlan;
        private readonly Func<string> addCurrent;
        private readonly string profileDir;

        public QueueDialog(QueueFile q, string profileDir, Func<string> addCurrent)
            : base("Warteschlange",
                   "Mehrere Profile nacheinander ausführen – z. B. erst die Fotos, dann die Dokumente. Jedes Profil läuft mit seinen eigenen " +
                   "Einstellungen, inklusive Prüfung und Ordner-Zeitstempeln.", 820)
        {
            this.addCurrent = addCurrent;
            this.profileDir = profileDir;
            Profiles.AddRange(q.Profiles);

            var bAdd = new FlatButton("+  Profile hinzufügen …", ButtonKind.Secondary, 170, 34);
            var bCur = new FlatButton("+  Aktuelle Einstellungen …", ButtonKind.Secondary, 190, 34);
            bUp = new FlatButton("▲", ButtonKind.Secondary, 44, 34);
            bDown = new FlatButton("▼", ButtonKind.Secondary, 44, 34);
            bRemove = new FlatButton("Entfernen", ButtonKind.Secondary, 100, 34);
            tip(bUp, "Nach oben"); tip(bDown, "Nach unten");
            Toolbar(bAdd, bCur, bUp, bDown, bRemove);

            list = NewList(("Nr.", 44), ("Profil", 170), ("Quelle → Ziel", 400), ("Modus", 130));
            var frame = Framed(list, Px(250));
            empty = new Label { Text = "Noch keine Profile.\nMit „Profile hinzufügen …“ gespeicherte Profile auswählen (Datei › Profil speichern unter …).",
                                ForeColor = Theme.Muted, BackColor = Theme.Card, AutoSize = false, TextAlign = ContentAlignment.MiddleCenter };
            empty.SetBounds(Px(1), Px(50), frame.Width - Px(2), Px(70));
            list.Controls.Add(empty);

            tStop = new ToggleSwitch("Bei Fehler anhalten", "Endet ein Auftrag mit Fehlern, laufen die folgenden nicht mehr.") { Checked = q.StopOnError, BackColor = Theme.Card };
            tStop.Location = new Point(Pad, Y + Px(2));
            Controls.Add(tStop);
            Y = tStop.Bottom + Px(4);

            var close = AddButton("Schließen", ButtonKind.Secondary, 100, DialogResult.Cancel);
            bPlan = AddButton("Planen …", ButtonKind.Secondary, 100);
            bTest = AddButton("Testlauf", ButtonKind.Secondary, 100);
            bStart = AddButton("▶  Alle starten", ButtonKind.Primary, 140);
            CancelButton = close;
            Finish();

            bAdd.Click += (s, e) => AddFiles();
            bCur.Click += (s, e) => { string f = addCurrent(); if (f != null) { Profiles.Add(f); Fill(Profiles.Count - 1); } };
            bUp.Click += (s, e) => MoveItem(-1);
            bDown.Click += (s, e) => MoveItem(+1);
            bRemove.Click += (s, e) => { int i = Index(); if (i >= 0) { Profiles.RemoveAt(i); Fill(Math.Min(i, Profiles.Count - 1)); } };
            list.SelectedIndexChanged += (s, e) => Sync();
            list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) bRemove.PerformClick(); };
            bStart.Click += (s, e) => Choose(Choice.Start);
            bTest.Click += (s, e) => Choose(Choice.DryRun);
            bPlan.Click += (s, e) => Choose(Choice.Schedule);
            Fill(0);
        }

        private void tip(Control c, string text) => new ToolTip().SetToolTip(c, text);

        private int Index() => list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] : -1;

        private void Sync()
        {
            int i = Index();
            bUp.Enabled = i > 0;
            bDown.Enabled = i >= 0 && i < Profiles.Count - 1;
            bRemove.Enabled = i >= 0;
            bStart.Enabled = bTest.Enabled = bPlan.Enabled = Profiles.Count > 0;
            empty.Visible = Profiles.Count == 0;
        }

        private void Fill(int select)
        {
            list.BeginUpdate();
            list.Items.Clear();
            for (int i = 0; i < Profiles.Count; i++)
            {
                string f = Profiles[i];
                var it = new ListViewItem((i + 1).ToString()) { UseItemStyleForSubItems = false };
                it.SubItems.Add(Path.GetFileNameWithoutExtension(f));
                if (!File.Exists(f))
                {
                    it.SubItems.Add(L.T("Profil nicht gefunden: " + f)).ForeColor = Theme.Error;
                    it.SubItems.Add("–");
                }
                else
                {
                    try
                    {
                        var s = Settings.Load(f);
                        it.SubItems.Add($"{s.Source}  →  {s.Destination}");
                        var m = it.SubItems.Add(L.T(Robo.ModeName(s.Mode)));
                        if (s.Mode != "Copy") m.ForeColor = Theme.Accent;
                    }
                    catch (Exception ex) { it.SubItems.Add(L.T("Profil nicht lesbar: " + ex.Message)).ForeColor = Theme.Error; it.SubItems.Add("–"); }
                }
                foreach (ListViewItem.ListViewSubItem si in it.SubItems) si.Font = list.Font;
                list.Items.Add(it);
            }
            list.EndUpdate();
            if (select >= 0 && select < list.Items.Count) { list.Items[select].Selected = true; list.Items[select].EnsureVisible(); }
            Sync();
        }

        private void MoveItem(int d)
        {
            int i = Index(), j = i + d;
            if (i < 0 || j < 0 || j >= Profiles.Count) return;
            (Profiles[i], Profiles[j]) = (Profiles[j], Profiles[i]);
            Fill(j);
        }

        private void AddFiles()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Profile hinzufügen", Filter = "Copy&Sync-Profil (*.json)|*.json|Alle Dateien (*.*)|*.*", Multiselect = true,
                InitialDirectory = Directory.Exists(profileDir) ? profileDir : ""
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            Profiles.AddRange(dlg.FileNames);
            Fill(Profiles.Count - 1);
        }

        private void Choose(Choice c)
        {
            var missing = Profiles.Where(f => !File.Exists(f)).ToList();
            if (missing.Count > 0 && c != Choice.Schedule)
            {
                Warn("Diese Profile wurden nicht gefunden:\n\n" + string.Join("\n", missing) + "\n\nBitte entfernen oder neu hinzufügen.");
                return;
            }
            Action = c;
            DialogResult = DialogResult.OK;
        }
    }
}
