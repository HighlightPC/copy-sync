using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    /// <summary>Einstellungen › E-Mail-Versand: SMTP-Server für den Bericht nach geplanten Aufgaben, mit Testmail.</summary>
    internal sealed class MailSettingsDialog : HpcForm
    {
        private readonly TextBox tbServer, tbPort, tbUser, tbPass, tbFrom, tbFromName, tbTest;
        private readonly ToggleSwitch tTls;
        private readonly Label lInfo;
        private readonly FlatButton bTest;
        private static string AppVersion => typeof(MailSettingsDialog).Assembly.GetName().Version?.ToString(3) ?? "";

        public MailSettingsDialog()
            : base("E-Mail-Versand", "Für den Bericht per E-Mail nach geplanten Aufgaben (Aufgabe › Meldungen). " +
                                     "Es gelten die Angaben Ihres E-Mail-Anbieters für den Postausgang (SMTP).", 640)
        {
            var s = MailSettings.Load();
            bool hasPass = NetLogin.HasPassword(MailSettings.CredentialName);

            TextBox Field(string label, string text, string hint = null, int width = 0)
            {
                RowLabel(label, Y, Px(34));
                var tb = new TextBox { Text = text ?? "" };
                var fb = new FieldBox(tb) { Anchor = AnchorStyles.Top | AnchorStyles.Left };
                fb.SetBounds(FieldX, Y, width > 0 ? Px(width) : W - FieldX - Pad, Px(34));
                Controls.Add(fb);
                Y = fb.Bottom + Px(hint == null ? 10 : 2);
                if (hint != null) { AddText(hint, Theme.Muted, Theme.Regular(8.5f), FieldX); Y += Px(4); }
                return tb;
            }

            tbServer = Field("SMTP-Server", s.Server, "z. B. smtp.ionos.de, smtp.strato.de, smtp.office365.com, smtp.gmail.com");
            tbPort = Field("Port", s.Port.ToString(), null, 90);
            tTls = new ToggleSwitch("Verschlüsselt (STARTTLS)", "Mit Port 587 – Standard bei allen gängigen Anbietern.")
                   { Checked = s.StartTls, BackColor = Theme.Card, Location = new Point(FieldX - Px(2), Y) };
            Controls.Add(tTls);
            Y = tTls.Bottom + Px(8);
            tbUser = Field("Benutzer", s.User, "meist die E-Mail-Adresse – leer = ohne Anmeldung (z. B. interner Mailserver)");
            tbPass = Field("Kennwort", "", hasPass ? "Leer lassen: Das bisher abgelegte Kennwort bleibt."
                                                  : "Wird in der Windows-Anmeldeinformationsverwaltung abgelegt, nicht in einer Datei. Bei Microsoft 365 und Gmail meist ein App-Kennwort.");
            tbPass.UseSystemPasswordChar = true;
            tbFrom = Field("Absender", s.From, "Adresse, von der die Berichte kommen – meist dieselbe wie beim Benutzer");
            tbFromName = Field("Name", s.FromName);
            tbTest = Field("Testmail an", s.From);

            lInfo = AddText(" ", Theme.Muted, Theme.SemiBold(9f), FieldX);
            lInfo.Height = Px(54);
            Y = lInfo.Bottom;

            var cancel = AddButton("Abbrechen", ButtonKind.Secondary, 100, DialogResult.Cancel);
            bTest = AddButton("Testmail senden", ButtonKind.Secondary, 150);
            var ok = AddButton("Speichern", ButtonKind.Primary, 120);
            Bar.Controls.SetChildIndex(ok, 0);
            Bar.Controls.SetChildIndex(bTest, 1);
            AcceptButton = ok; CancelButton = cancel;
            Finish();

            ok.Click += (o, e) => { if (Store() != null) DialogResult = DialogResult.OK; };
            bTest.Click += async (o, e) => await SendTest();
            Shown += (o, e) => tbServer.Focus();
        }

        private void Note(string text, Color color) { lInfo.ForeColor = color; lInfo.Text = L.T(text); }

        /// <summary>Eingaben prüfen und speichern; null bei einem Fehler (steht dann im Dialog).</summary>
        private MailSettings Store()
        {
            var s = new MailSettings
            {
                Server = tbServer.Text.Trim(), StartTls = tTls.Checked, User = tbUser.Text.Trim(),
                From = tbFrom.Text.Trim(), FromName = tbFromName.Text.Trim(),
                Port = int.TryParse(tbPort.Text.Trim(), out int port) ? port : -1,
            };
            string err = s.Validate();
            if (err != null) { Note(err, Theme.Error); return null; }
            if (!s.StartTls && s.User.Length > 0 && !IsLocal(s.Server))
            { Note("Mit Anmeldung bitte „Verschlüsselt (STARTTLS)“ einschalten – sonst ginge das Kennwort unverschlüsselt über das Netz.", Theme.Error); return null; }
            try { s.Save(); }
            catch (Exception ex) { Note("Speichern nicht möglich: " + ex.Message, Theme.Error); return null; }
            if (tbPass.Text.Length > 0)
            {
                string pe = NetLogin.SavePassword(MailSettings.CredentialName, s.User, tbPass.Text);
                if (pe != null) { Note("Das Kennwort ließ sich nicht ablegen: " + pe, Theme.Error); return null; }
                tbPass.Text = "";
            }
            else if (s.User.Length == 0) NetLogin.DeletePassword(MailSettings.CredentialName);
            return s;
        }

        private static bool IsLocal(string server) =>
            server.Equals("localhost", StringComparison.OrdinalIgnoreCase) || server == "127.0.0.1" || server.IndexOf('.') < 0;

        private async Task SendTest()
        {
            var s = Store();
            if (s == null) return;
            var to = Mailer.SplitRecipients(tbTest.Text, out var bad);
            if (to.Count == 0 || bad.Count > 0) { Note("Bitte eine gültige Adresse für die Testmail angeben.", Theme.Error); return; }
            bTest.Enabled = false;
            Note("Testmail wird gesendet …", Theme.Muted);
            string pass = s.User.Length > 0 ? NetLogin.ReadPassword(MailSettings.CredentialName) : null;
            string body = L.T("Diese Testmail bestätigt, dass HPC Copy&Sync Berichte über diesen Server senden kann.") + "\r\n\r\n" +
                          L.T("Server: ") + s.Server + ":" + s.Port + (s.StartTls ? "  (STARTTLS)" : "") + "\r\n" +
                          L.T("Rechner: ") + Environment.MachineName + "\r\n\r\n-- \r\n" + L.T("Gesendet von HPC Copy&Sync " + AppVersion);
            string err = await Task.Run(() =>
            {
                try { using (var m = Mailer.Build(s, to, "[HPC Copy&Sync] " + L.T("Testmail"), body, null)) return Mailer.Send(s, pass, m); }
                catch (Exception ex) { return ex.Message; }
            });
            if (IsDisposed) return;
            bTest.Enabled = true;
            if (err == null) Note("Testmail gesendet an " + string.Join(", ", to) + ". Bitte im Posteingang (und im Spam-Ordner) nachsehen.", Theme.Success);
            else { Note("Senden fehlgeschlagen: " + err, Theme.Error); Diag.Info("Testmail: " + err); }
        }
    }
}
