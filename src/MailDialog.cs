using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RobocopyUI
{
    /// <summary>
    /// Einstellungen › E-Mail-Versand für den Bericht nach geplanten Aufgaben: SMTP-Server oder
    /// Microsoft 365 / Gmail mit moderner Anmeldung im Browser (OAuth), jeweils mit Testmail.
    /// </summary>
    internal sealed class MailSettingsDialog : HpcForm
    {
        private static readonly string[] Providers = { OAuthProvider.Smtp, OAuthProvider.Microsoft, OAuthProvider.Google };

        private readonly Segmented segProvider;
        private readonly TextBox tbServer, tbPort, tbUser, tbPass, tbFrom, tbFromName, tbTest, tbClientId, tbSecret;
        private readonly ToggleSwitch tTls;
        private readonly Label lInfo, lAccount, lOAuthHint, lAppHint;
        private readonly FlatButton bTest, bSignIn, bSignOut;
        private readonly Panel pSmtp, pOAuth, pApp, pSecret, pCommon;
        private readonly int yTop;
        private readonly Dictionary<string, string> accounts = new Dictionary<string, string>();
        private CancellationTokenSource signIn;
        private static string AppVersion => typeof(MailSettingsDialog).Assembly.GetName().Version?.ToString(3) ?? "";

        private string Provider => Providers[segProvider.Selected];

        public MailSettingsDialog()
            : base("E-Mail-Versand", "Für den Bericht per E-Mail nach geplanten Aufgaben (Aufgabe › Meldungen). " +
                                     "Microsoft 365 und Gmail mit Anmeldung im Browser, alle anderen Anbieter über ihren SMTP-Server.", 640)
        {
            var s = MailSettings.Load();
            bool hasPass = NetLogin.HasPassword(MailSettings.CredentialName);
            foreach (var p in new[] { OAuthProvider.Microsoft, OAuthProvider.Google })
                accounts[p] = MailTokenStore.Load(p)?.Account ?? "";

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

            // Steuerelemente eines Abschnitts in ein eigenes Feld verschieben – die Abschnitte werden je nach Anbieter ein- und ausgeblendet
            int mark = 0, markY = 0;
            void Begin() { mark = Controls.Count; markY = Y; }
            Panel End()
            {
                var pn = new Panel { BackColor = Theme.Card };
                pn.SetBounds(0, markY, W, Y - markY);
                var moved = Controls.Cast<Control>().Skip(mark).ToList();
                foreach (var c in moved) { Controls.Remove(c); c.Top -= markY; pn.Controls.Add(c); }
                Controls.Add(pn);
                return pn;
            }

            RowLabel("Anbieter", Y, Px(34));
            segProvider = new Segmented(9f, "SMTP-Server", "Microsoft 365", "Gmail") { Location = new Point(FieldX, Y + Px(2)) };
            segProvider.Selected = Math.Max(0, Array.IndexOf(Providers, s.Provider));
            Controls.Add(segProvider);
            Y += Px(46);
            yTop = Y;

            // --- SMTP-Server
            Begin();
            tbServer = Field("SMTP-Server", s.Server, "z. B. smtp.ionos.de, smtp.strato.de, mail.gmx.net");
            tbPort = Field("Port", s.Port.ToString(), null, 90);
            tTls = new ToggleSwitch("Verschlüsselt (STARTTLS)", "Mit Port 587 – Standard bei allen gängigen Anbietern.")
                   { Checked = s.StartTls, BackColor = Theme.Card, Location = new Point(FieldX - Px(2), Y) };
            Controls.Add(tTls);
            Y = tTls.Bottom + Px(8);
            tbUser = Field("Benutzer", s.User, "meist die E-Mail-Adresse – leer = ohne Anmeldung (z. B. interner Mailserver)");
            tbPass = Field("Kennwort", "", hasPass ? "Leer lassen: Das bisher abgelegte Kennwort bleibt."
                                                  : "Wird in der Windows-Anmeldeinformationsverwaltung abgelegt, nicht in einer Datei.");
            tbPass.UseSystemPasswordChar = true;
            tbFrom = Field("Absender", s.From, "Adresse, von der die Berichte kommen – meist dieselbe wie beim Benutzer");
            pSmtp = End();

            // --- Microsoft 365 / Gmail: Anmeldung im Browser
            Y = yTop; Begin();
            RowLabel("Konto", Y, Px(34));
            lAccount = new Label { AutoSize = false, UseMnemonic = false, BackColor = Theme.Card, Font = Theme.SemiBold(9.5f), TextAlign = ContentAlignment.MiddleLeft };
            lAccount.SetBounds(FieldX, Y, W - FieldX - Pad, Px(34));
            Controls.Add(lAccount);
            Y = lAccount.Bottom + Px(4);
            bSignIn = new FlatButton("Anmelden …", ButtonKind.Primary, 150, 34);
            bSignOut = new FlatButton("Abmelden", ButtonKind.Secondary, 110, 34);
            var fl = new FlowLayoutPanel { WrapContents = false, BackColor = Theme.Card };
            foreach (var b in new Control[] { bSignIn, bSignOut }) { b.Margin = new Padding(0, 0, Px(8), 0); fl.Controls.Add(b); }
            fl.SetBounds(FieldX, Y, W - FieldX - Pad, Px(38));
            Controls.Add(fl);
            Y = fl.Bottom + Px(6);
            lOAuthHint = AddText(" ", Theme.Muted, Theme.Regular(8.5f), FieldX);
            lOAuthHint.Height = Px(58);
            Y = lOAuthHint.Bottom + Px(6);
            pOAuth = End();

            Begin();
            tbClientId = Field("App-ID", s.ClientId);
            lAppHint = AddText(" ", Theme.Muted, Theme.Regular(8.5f), FieldX);
            lAppHint.Height = Px(34);
            Y = lAppHint.Bottom + Px(6);
            pApp = End();

            Begin();
            tbSecret = Field("App-Schlüssel", s.ClientSecret, "steht bei Google neben der Client-ID (Desktop-App)");
            pSecret = End();

            // --- gemeinsam
            Begin();
            tbFromName = Field("Name", s.FromName);
            tbTest = Field("Testmail an", s.SenderAddress.Length > 0 ? s.SenderAddress : accounts.Values.FirstOrDefault(a => a.Length > 0) ?? "");
            lInfo = AddText(" ", Theme.Muted, Theme.SemiBold(9f), FieldX);
            lInfo.Height = Px(38);
            Y = lInfo.Bottom;
            pCommon = End();

            var cancel = AddButton("Abbrechen", ButtonKind.Secondary, 100, DialogResult.Cancel);
            bTest = AddButton("Testmail senden", ButtonKind.Secondary, 150);
            var ok = AddButton("Speichern", ButtonKind.Primary, 120);
            Bar.Controls.SetChildIndex(ok, 0);
            Bar.Controls.SetChildIndex(bTest, 1);
            AcceptButton = ok; CancelButton = cancel;
            Finish();

            segProvider.SelectedChanged += (o, e) => { Note(" ", Theme.Muted); Relayout(); };
            ok.Click += (o, e) => { if (Store() != null) DialogResult = DialogResult.OK; };
            bTest.Click += async (o, e) => await SendTest();
            bSignIn.Click += async (o, e) => await SignIn();
            bSignOut.Click += (o, e) => SignOut();
            tbClientId.TextChanged += (o, e) => UpdateAccount();
            FormClosed += (o, e) => signIn?.Cancel();
            Shown += (o, e) => { if (Provider == OAuthProvider.Smtp) tbServer.Focus(); else bSignIn.Focus(); };
            Relayout();
        }

        private bool BuiltInApp(string provider) =>
            provider == OAuthProvider.Microsoft ? OAuthApps.MicrosoftClientId.Length > 0 :
            provider == OAuthProvider.Google && OAuthApps.GoogleClientId.Length > 0;

        /// <summary>Abschnitte für den gewählten Anbieter zeigen und die Fenstergröße anpassen.</summary>
        private void Relayout()
        {
            string pr = Provider;
            bool oauth = OAuthProvider.IsOAuth(pr);
            bool app = oauth && (!BuiltInApp(pr) || tbClientId.Text.Trim().Length > 0);
            pSmtp.Visible = !oauth;
            pOAuth.Visible = oauth;
            pApp.Visible = app;
            pSecret.Visible = app && pr == OAuthProvider.Google;
            if (oauth)
            {
                lOAuthHint.Text = L.T(pr == OAuthProvider.Microsoft
                    ? "Die Anmeldung läuft im Browser bei Microsoft (auch mit Mehrfaktor-Anmeldung). Copy&Sync erhält nur das Recht, E-Mails in Ihrem Namen zu senden – Ihr Kennwort sieht das Programm nicht. Für Geschäftskonten und private Konten (outlook.com, hotmail.de)."
                    : "Die Anmeldung läuft im Browser bei Google (auch mit Bestätigung in zwei Schritten). Copy&Sync erhält nur das Recht, E-Mails in Ihrem Namen zu senden – Ihr Kennwort sieht das Programm nicht. Für Gmail und Google Workspace.");
                lAppHint.Text = L.T(BuiltInApp(pr) ? "Nur für eine eigene App-Registrierung – leer lassen, um die von highlight-pc zu verwenden."
                                                   : (pr == OAuthProvider.Microsoft ? "Aus Ihrer App-Registrierung in Microsoft Entra" : "Aus Ihrer App-Registrierung in der Google Cloud") +
                                                     " – Anleitung in der Hilfe unter „Bericht per E-Mail“.");
                UpdateAccount();
            }
            // Nicht „Visible“ abfragen: Vor dem Anzeigen des Fensters meldet jedes Feld unsichtbar – das Fenster war dann zu niedrig.
            int y = yTop;
            foreach (var (pn, show) in new[] { (pSmtp, !oauth), (pOAuth, oauth), (pApp, app), (pSecret, app && pr == OAuthProvider.Google), (pCommon, true) })
                if (show) { pn.Top = y; y = pn.Bottom; }
            y += Px(14);
            Bar.Top = y;
            ClientSize = new Size(W, Bar.Bottom);
        }

        private void UpdateAccount()
        {
            if (!OAuthProvider.IsOAuth(Provider)) return;
            string a = accounts[Provider];
            bool busy = signIn != null;
            if (busy) { lAccount.ForeColor = Theme.Muted; lAccount.Text = L.T("Anmeldung im Browser läuft …"); }
            else if (a.Length > 0) { lAccount.ForeColor = Theme.Success; lAccount.Text = "✓  " + L.T($"Angemeldet als {a}"); }
            else { lAccount.ForeColor = Theme.Muted; lAccount.Text = L.T("Noch nicht angemeldet"); }
            bSignIn.Text = L.T(busy ? "Abbrechen" : a.Length > 0 ? "Erneut anmelden …" : "Anmelden …");
            bSignOut.Visible = !busy && a.Length > 0;
            segProvider.Enabled = !busy;
        }

        private void Note(string text, Color color) { lInfo.ForeColor = color; lInfo.Text = L.T(text); }

        /// <summary>Angaben aus dem Dialog (ohne zu prüfen oder zu speichern).</summary>
        private MailSettings Collect() => new MailSettings
        {
            Provider = Provider,
            Server = tbServer.Text.Trim(), StartTls = tTls.Checked, User = tbUser.Text.Trim(),
            From = tbFrom.Text.Trim(), FromName = tbFromName.Text.Trim(),
            Port = int.TryParse(tbPort.Text.Trim(), out int port) ? port : -1,
            Account = OAuthProvider.IsOAuth(Provider) ? accounts[Provider] : "",
            ClientId = tbClientId.Text.Trim(), ClientSecret = tbSecret.Text.Trim(),
        };

        /// <summary>Eingaben prüfen und speichern; null bei einem Fehler (steht dann im Dialog).</summary>
        private MailSettings Store()
        {
            var s = Collect();
            string err = s.Validate();
            if (err != null) { Note(err, Theme.Error); return null; }
            if (!s.IsOAuth && !s.StartTls && s.User.Length > 0 && !IsLocal(s.Server))
            { Note("Mit Anmeldung bitte „Verschlüsselt (STARTTLS)“ einschalten – sonst ginge das Kennwort unverschlüsselt über das Netz.", Theme.Error); return null; }
            try { s.Save(); }
            catch (Exception ex) { Note("Speichern nicht möglich: " + ex.Message, Theme.Error); return null; }
            if (s.IsOAuth) return s;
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

        private async Task SignIn()
        {
            if (signIn != null) { signIn.Cancel(); return; }          // Knopf heißt währenddessen „Abbrechen“
            string pr = Provider;
            var s = Collect();
            var p = OAuthProvider.For(s);
            if (string.IsNullOrEmpty(p.ClientId)) { Note("Bitte die App-ID der App-Registrierung angeben.", Theme.Error); tbClientId.Focus(); return; }
            signIn = new CancellationTokenSource();
            UpdateAccount();
            Note("Bitte im Browser anmelden und das Senden von E-Mails erlauben. Das Fenster wartet bis zu 5 Minuten.", Theme.Muted);
            try
            {
                string hint = accounts[pr].Length > 0 ? accounts[pr] : null;
                var (tok, account) = await OAuth.SignInAsync(p, OpenBrowser, signIn.Token, null, hint);
                MailTokenStore.Save(pr, account, tok.RefreshToken);
                if (IsDisposed) return;
                accounts[pr] = account;
                if (Mailer.IsAddress(account) && !Mailer.IsAddress(tbTest.Text)) tbTest.Text = account;
                var saved = MailSettings.Load();                     // Anmeldung sofort festhalten – auch wenn der Dialog danach abgebrochen wird
                saved.Provider = pr; saved.Account = account; saved.ClientId = s.ClientId; saved.ClientSecret = s.ClientSecret;
                try { saved.Save(); } catch (Exception dx) { Diag.Ignored(dx); }
                Note("Angemeldet. Mit „Testmail senden“ prüfen Sie den Versand.", Theme.Success);
                try { Activate(); } catch (Exception dx) { Diag.Ignored(dx); }
            }
            catch (OperationCanceledException) { if (!IsDisposed) Note("Anmeldung abgebrochen.", Theme.Muted); }
            catch (Exception ex)
            {
                Diag.Info("E-Mail-Anmeldung " + pr + ": " + ex.Message);
                if (!IsDisposed) Note("Anmeldung fehlgeschlagen: " + ex.Message, Theme.Error);
            }
            finally
            {
                signIn?.Dispose();
                signIn = null;
                if (!IsDisposed) UpdateAccount();
            }
        }

        private static void OpenBrowser(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { throw new InvalidOperationException(L.T("Der Browser ließ sich nicht öffnen: ") + ex.Message, ex); }
        }

        private void SignOut()
        {
            string pr = Provider;
            MailTokenStore.Delete(pr);
            accounts[pr] = "";
            var saved = MailSettings.Load();
            if (saved.Provider == pr) { saved.Account = ""; try { saved.Save(); } catch (Exception dx) { Diag.Ignored(dx); } }
            UpdateAccount();
            Note("Abgemeldet. Die Freigabe können Sie zusätzlich in Ihrem Konto beim Anbieter entfernen.", Theme.Muted);
        }

        private async Task SendTest()
        {
            var s = Store();
            if (s == null) return;
            var to = Mailer.SplitRecipients(tbTest.Text, out var bad);
            if (to.Count == 0 || bad.Count > 0) { Note("Bitte eine gültige Adresse für die Testmail angeben.", Theme.Error); return; }
            bTest.Enabled = false;
            Note("Testmail wird gesendet …", Theme.Muted);
            string pass = !s.IsOAuth && s.User.Length > 0 ? NetLogin.ReadPassword(MailSettings.CredentialName) : null;
            string via = s.IsOAuth ? L.T("Versand über: ") + OAuthProvider.DisplayName(s.Provider) + "  (" + s.Account + ")"
                                   : L.T("Server: ") + s.Server + ":" + s.Port + (s.StartTls ? "  (STARTTLS)" : "");
            string body = L.T("Diese Testmail bestätigt, dass HPC Copy&Sync Berichte auf diesem Weg senden kann.") + "\r\n\r\n" +
                          via + "\r\n" + L.T("Rechner: ") + Environment.MachineName + "\r\n\r\n-- \r\n" + L.T("Gesendet von HPC Copy&Sync " + AppVersion);
            string html = MailHtml.Page(L.T("Testmail"), Environment.MachineName, L.T("Der E-Mail-Versand funktioniert"), "ok",
                L.T("Diese Testmail bestätigt, dass HPC Copy&Sync Berichte auf diesem Weg senden kann."),
                new List<(string, string)>
                {
                    (L.T("Versand über"), s.IsOAuth ? OAuthProvider.DisplayName(s.Provider) : $"SMTP-Server {s.Server}:{s.Port}" + (s.StartTls ? " (STARTTLS)" : "")),
                    (L.T("Absender"), s.SenderAddress),
                    (L.T("Empfänger"), string.Join(", ", to)),
                    (L.T("Rechner"), Environment.MachineName),
                    (L.T("Gesendet"), DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss")),
                },
                null, L.T("So sehen auch die Berichte nach geplanten Aufgaben aus: Ergebnis oben, darunter je Auftrag Quelle, Ziel und Kennzahlen. Der vollständige Bericht hängt als Datei an."),
                AppVersion);
            string err = await Task.Run(() =>
            {
                try { using (var m = Mailer.Build(s, to, "[HPC Copy&Sync] " + L.T("Testmail"), body, null, html)) return Mailer.Send(s, pass, m); }
                catch (Exception ex) { return ex.Message; }
            });
            if (IsDisposed) return;
            bTest.Enabled = true;
            if (err == null) Note("Testmail gesendet an " + string.Join(", ", to) + ". Bitte im Posteingang (und im Spam-Ordner) nachsehen.", Theme.Success);
            else { Note("Senden fehlgeschlagen: " + err, Theme.Error); Diag.Info("Testmail: " + err); }
        }
    }
}
