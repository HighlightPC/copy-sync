using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Fehlerliste mit „Erneut versuchen“ (neu in 1.4)
    // =========================================================================
    internal sealed class FailuresDialog : HpcForm
    {
        public bool Retry { get; private set; }
        public bool RestartAdmin { get; private set; }
        private readonly List<FailedItem> items;
        private readonly ListView list;

        private static string Pl(int n, string one, string many) => $"{n:N0} {(n == 1 ? one : many)}";

        private static string Summary(List<FailedItem> items)
        {
            int files = items.Count(i => !i.IsDir && i.Kind == "robocopy"), dirs = items.Count(i => i.IsDir), checks = items.Count(i => i.Kind == "Prüfung");
            var parts = new List<string>();
            if (files > 0) parts.Add(Pl(files, "Datei", "Dateien"));
            if (dirs > 0) parts.Add(Pl(dirs, "Ordner", "Ordner"));
            string s = parts.Count == 0 ? "" : string.Join(" und ", parts) + (files + dirs == 1 ? " wurde" : " wurden") + " nicht kopiert";
            if (checks > 0) s += (s.Length > 0 ? ", " : "") + Pl(checks, "Datei weicht", "Dateien weichen") + " bei der Prüfung ab";
            return s + ".";
        }

        public FailuresDialog(List<FailedItem> failures, bool canRetry)
            : base("Fehlerliste", Summary(failures) + " „Erneut versuchen“ kopiert nur diese Einträge noch einmal – alles andere bleibt unberührt.", 900)
        {
            items = failures;
            var bRetry = new FlatButton("↻  Erneut versuchen", ButtonKind.Primary, 160, 34) { Enabled = canRetry && items.Any(i => i.Job != null && i.Rel != null) };
            var bCopy = new FlatButton("Liste kopieren", ButtonKind.Secondary, 120, 34);
            var bShow = new FlatButton("Im Explorer zeigen", ButtonKind.Secondary, 150, 34);
            Toolbar(bRetry, bCopy, bShow);

            list = NewList(("Datei oder Ordner", 300), ("Fehler", 280), ("Was tun?", 262));
            list.ShowItemToolTips = true;
            Framed(list, Px(250));
            foreach (var f in items)
            {
                var it = new ListViewItem((f.IsDir ? "▸ " : "") + f.Display) { UseItemStyleForSubItems = false, ToolTipText = f.Path + (f.Reason.Length > 0 ? "\n" + f.Reason : "") };
                it.SubItems.Add(L.T(f.ErrorText)).ForeColor = f.Kind == "Prüfung" ? Theme.Warning : Theme.Error;
                it.SubItems.Add(L.T(f.Hint)).ForeColor = Theme.Muted;
                foreach (ListViewItem.ListViewSubItem si in it.SubItems) si.Font = list.Font;
                list.Items.Add(it);
            }

            // Details zum gewählten Eintrag: voller Pfad, vollständige Meldung, Rat
            var detail = AddText(" ", Theme.Text, Theme.Regular(9f));
            detail.Height = Px(58);
            detail.BackColor = Theme.Surface;
            detail.Padding = new Padding(Px(8), Px(6), Px(8), Px(4));
            Y = detail.Bottom + Px(8);
            list.SelectedIndexChanged += (s, e) =>
            {
                if (list.SelectedIndices.Count == 0) { detail.Text = ""; return; }
                var f = items[list.SelectedIndices[0]];
                detail.Text = f.Path + "\n" + L.T((f.Kind == "Prüfung" ? "Prüfung: " : $"Fehler {f.Code}{(f.Action.Length > 0 ? " beim „" + f.Action + "“" : "")}: ") + f.Reason) +
                              (f.Hint.Length > 0 ? "\n→ " + L.T(f.Hint) : "");
            };
            if (list.Items.Count > 0) list.Items[0].Selected = true;

            var top = items.Where(i => i.Kind == "robocopy" && i.Code > 0).GroupBy(i => i.Code).OrderByDescending(g => g.Count()).FirstOrDefault();
            if (top != null && top.Count() > 1)
                AddText($"Häufigste Ursache ({top.Count()}×):  {ErrorHints.For(top.Key)}", Theme.Heading, Theme.SemiBold(9f));
            bool denied = items.Any(i => i.Kind == "robocopy" && (i.Code == 5 || i.Code == 1314)) && !Robo.IsAdmin();
            if (denied)
                AddText("Zugriff verweigert? Als Administrator – auf Wunsch mit Sicherungsmodus (/B) – lassen sich auch geschützte Dateien kopieren.",
                        Theme.Heading, Theme.SemiBold(9f));
            AddText("Die vollständigen Meldungen stehen auch in der Ausgabe („Nur Fehler & Warnungen“, F9).", Theme.Muted, Theme.Regular(8.75f));

            var close = AddButton("Schließen", ButtonKind.Secondary, 110, DialogResult.Cancel);
            if (denied && canRetry)
            {
                var admin = AddButton("🛡  Als Administrator neu starten", ButtonKind.Secondary, 230);
                admin.Click += (s, e) => { RestartAdmin = true; DialogResult = DialogResult.OK; };
            }
            CancelButton = close;
            Finish();

            bRetry.Click += (s, e) => { Retry = true; DialogResult = DialogResult.OK; };
            bCopy.Click += (s, e) =>
            {
                var lines = items.Select(f => $"{f.Path}\t{f.ErrorText}\t{f.Hint}");
                try { Clipboard.SetText("Pfad\tFehler\tWas tun?\r\n" + string.Join("\r\n", lines)); } catch (Exception ex) { Warn(ex.Message); }
            };
            bShow.Click += (s, e) =>
            {
                if (list.SelectedIndices.Count == 0) return;
                var f = items[list.SelectedIndices[0]];
                try
                {
                    if (f.IsDir) System.Diagnostics.Process.Start(Robo.WinExe("explorer.exe"), "\"" + f.Path.TrimEnd('\\') + "\"");
                    else System.Diagnostics.Process.Start(Robo.WinExe("explorer.exe"), "/select,\"" + f.Path + "\"");
                }
                catch (Exception ex) { Warn(ex.Message); }
            };
            list.DoubleClick += (s, e) => bShow.PerformClick();
        }
    }

    // =========================================================================
    //  Anmeldung an einer Netzwerkfreigabe (neu in 1.4)
    // =========================================================================
    internal sealed class LoginDialog : HpcForm
    {
        public string Share => tbShare.Text.Trim();
        public string User => tbUser.Text.Trim();
        public bool Saved { get; private set; }

        private readonly TextBox tbShare, tbUser, tbPass;
        private readonly ToggleSwitch tSave;
        private readonly Label lError;

        public LoginDialog(string share, string user, string reason)
            : base("Anmelden an Netzwerkfreigabe",
                   (reason ?? "Die Freigabe ist nicht erreichbar oder verlangt eine Anmeldung.") +
                   " HPC Copy&Sync verbindet ohne Laufwerksbuchstaben – das funktioniert auch, wenn das Programm als Administrator läuft.", 600)
        {
            TextBox Field(string label, string text, string hint = null)
            {
                RowLabel(label, Y, Px(34));
                var tb = new TextBox { Text = text ?? "" };
                var fb = new FieldBox(tb) { Anchor = AnchorStyles.Top | AnchorStyles.Left };
                fb.SetBounds(FieldX, Y, W - FieldX - Pad, Px(34));
                Controls.Add(fb);
                Y = fb.Bottom + Px(hint == null ? 10 : 2);
                if (hint != null) { AddText(hint, Theme.Muted, Theme.Regular(8.5f), FieldX); Y += Px(4); }
                return tb;
            }

            tbShare = Field("Freigabe", share, "z. B. \\\\NAS\\Backup");
            tbUser = Field("Benutzer", user, "z. B. max, NAS\\max oder max@firma.de");
            tbPass = Field("Passwort", "");
            tbPass.UseSystemPasswordChar = true;

            tSave = new ToggleSwitch("Anmeldung in Windows speichern",
                                     "Für geplante Aufgaben nötig – das Passwort verwahrt Windows.")
                    { Checked = true, BackColor = Theme.Card };
            tSave.Location = new Point(FieldX - Px(2), Y);
            Controls.Add(tSave);
            Y = tSave.Bottom + Px(8);

            lError = AddText(" ", Theme.Error, Theme.SemiBold(9f), FieldX);
            lError.Height = Px(36);
            Y = lError.Bottom;

            var cancel = AddButton("Abbrechen", ButtonKind.Secondary, 100, DialogResult.Cancel);
            var ok = AddButton("Verbinden", ButtonKind.Primary, 130);
            Bar.Controls.SetChildIndex(ok, 0);
            AcceptButton = ok; CancelButton = cancel;
            Finish();

            ok.Click += async (s, e) =>
            {
                string root = NetShare.ShareRoot(Share);
                if (root == null) { lError.Text = L.T("Bitte die Freigabe als \\\\Server\\Freigabe angeben."); tbShare.Focus(); return; }
                if (User.Length == 0) { lError.Text = L.T("Bitte einen Benutzernamen angeben."); tbUser.Focus(); return; }
                ok.Enabled = false; lError.ForeColor = Theme.Muted; lError.Text = L.T("Verbinde mit " + root + " …");
                string u = User, p = tbPass.Text;
                int code = await Task.Run(() => NetShare.Connect(root, u, p));
                ok.Enabled = true;
                if (code != 0) { lError.ForeColor = Theme.Error; lError.Text = NetShare.ErrorText(code); tbPass.Focus(); tbPass.SelectAll(); return; }
                if (tSave.Checked)
                {
                    string err = NetShare.SaveCredential(NetShare.Server(root), u, p);
                    if (err != null) Warn("Verbunden – aber die Anmeldung konnte nicht in Windows gespeichert werden:\n" + err);
                    else Saved = true;
                }
                DialogResult = DialogResult.OK;
            };
            Shown += (s, e) => { if (tbUser.Text.Length == 0) tbUser.Focus(); else tbPass.Focus(); };
        }

        public void ShowError(string text) { lError.ForeColor = Theme.Error; lError.Text = L.T(text); }
    }

    // =========================================================================
    //  Kopierbericht erstellen (neu in 1.5)
    // =========================================================================
    internal sealed class ReportDialog : HpcForm
    {
        public string Format { get; private set; } = "Pdf";
        public ReportInfo Info { get; } = new ReportInfo();

        private readonly TextBox tbTitle, tbCustomer, tbAuthor, tbNote;
        private readonly ToggleSwitch tFiles;

        public ReportDialog(string summary, string customer, string author, bool hasFiles, bool pdfPossible, int maxFiles)
            : base("Bericht erstellen", summary + " Der Bericht fasst Ergebnis, Prüfung und Fehler zusammen – z. B. als Nachweis für Kunden.", 620)
        {
            TextBox Field(string label, string text, int height = 34)
            {
                RowLabel(label, Y, Px(34));
                var tb = new TextBox { Text = text ?? "" };
                var fb = new FieldBox(tb) { Anchor = AnchorStyles.Top | AnchorStyles.Left };
                fb.SetBounds(FieldX, Y, W - FieldX - Pad, Px(height));
                if (height > 34)
                {
                    tb.Multiline = true; tb.AcceptsReturn = true; tb.ScrollBars = ScrollBars.Vertical;
                    tb.Height = Px(height - 12);
                }
                Controls.Add(fb);
                Y = fb.Bottom + Px(10);
                return tb;
            }

            tbTitle = Field("Titel", "Kopierbericht");
            tbCustomer = Field("Kunde / Auftrag", customer);
            tbAuthor = Field("Bearbeiter", author);
            tbNote = Field("Bemerkung", "", 78);

            tFiles = new ToggleSwitch("Liste der kopierten Dateien anhängen",
                                      hasFiles ? "Bis " + maxFiles.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("de-DE")) + " Dateien je Auftrag, mit Größe." : "Für diesen Lauf liegt keine Dateiliste vor.")
                     { Checked = false, Enabled = hasFiles, BackColor = Theme.Card };
            tFiles.Location = new Point(FieldX - Px(2), Y);
            Controls.Add(tFiles);
            Y = tFiles.Bottom + Px(6);
            if (!pdfPossible)
            {
                AddText("Für PDF wird Microsoft Edge benötigt – er wurde nicht gefunden. HTML lässt sich im Browser über „Drucken“ als PDF speichern.",
                        Theme.Warning, Theme.Regular(8.5f), FieldX);
                Y += Px(4);
            }

            var cancel = AddButton("Abbrechen", ButtonKind.Secondary, 100, DialogResult.Cancel);
            var html = AddButton("Als HTML …", ButtonKind.Secondary, 120);
            var pdf = AddButton("Als PDF speichern …", ButtonKind.Primary, 170);
            pdf.Enabled = pdfPossible;
            Bar.Controls.SetChildIndex(pdf, 0);
            Bar.Controls.SetChildIndex(html, 1);
            AcceptButton = pdfPossible ? pdf : html; CancelButton = cancel;
            Finish();

            void Done(string fmt)
            {
                Format = fmt;
                Info.Title = tbTitle.Text.Trim().Length > 0 ? tbTitle.Text.Trim() : "Kopierbericht";
                Info.Customer = tbCustomer.Text; Info.Author = tbAuthor.Text; Info.Note = tbNote.Text.Replace("\r\n", "\n");
                Info.FileList = tFiles.Checked; Info.MaxFiles = maxFiles;
                DialogResult = DialogResult.OK;
            }
            pdf.Click += (s, e) => Done("Pdf");
            html.Click += (s, e) => Done("Html");
            Shown += (s, e) => { tbCustomer.Focus(); };
        }
    }
}
