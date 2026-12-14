using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Lizenzbestimmungen: kurze Fassung (deutsch/englisch) plus vollständiger Text
    //  (NOTICE.md und LICENSE, als Ressource eingebettet). Gemeinsam für Setup
    //  (Lizenzseite vor der Installation) und Programm (Über › Lizenzbestimmungen).
    // =========================================================================
    internal static class LicenseText
    {
        public const string PrivacyUrl = "https://www.highlight-pc.de/datenschutz/";
        public const string LicenseUrl = "https://github.com/HighlightPC/copy-sync/blob/main/LICENSE";

        /// <summary>Englisch für jede Sprache außer Deutsch (Sprachcode von Setup bzw. Programm).</summary>
        public static bool English => !string.Equals(L.Code, "de", StringComparison.OrdinalIgnoreCase);

        public static string Summary => English ? SummaryEn : SummaryDe;

        private const string SummaryDe =
            "HPC Copy&Sync – Lizenzbestimmungen\r\n" +
            "Copyright © 2026 Highlight PC\r\n\r\n" +
            "1. Nutzung\r\n" +
            "HPC Copy&Sync ist kostenlose, freie Software unter der GNU General Public License, Version 3 (GPL-3.0). " +
            "Sie dürfen das Programm privat und gewerblich ohne Einschränkung und kostenlos nutzen, den Quellcode einsehen, " +
            "ändern und weitergeben. Wer das Programm oder eine geänderte Fassung weitergibt, muss das unter derselben Lizenz tun " +
            "und den Quellcode zugänglich machen.\r\n\r\n" +
            "2. Zusatzbedingungen (GPL Abschnitt 7)\r\n" +
            "Geänderte Fassungen müssen als geändert gekennzeichnet sein, einen anderen Namen und ein anderes Logo tragen und den Hinweis " +
            "„Based on HPC Copy&Sync by Highlight PC“ behalten. Die Namen „Highlight PC“, „HPC“ und „HPC Copy&Sync“ sowie das " +
            "Highlight-PC-Logo stehen nicht unter der GPL.\r\n\r\n" +
            "3. Keine Gewährleistung, Haftung\r\n" +
            "Das Programm wird unentgeltlich und ohne Gewährleistung bereitgestellt, so wie es ist. Highlight PC haftet nur für Vorsatz " +
            "und grobe Fahrlässigkeit. Die Haftung nach dem Produkthaftungsgesetz und für Schäden an Leben, Körper oder Gesundheit bleibt unberührt.\r\n\r\n" +
            "4. Ihre Daten\r\n" +
            "Copy&Sync kopiert, verschiebt, überschreibt und – beim Synchronisieren – löscht Dateien genau nach Ihren Einstellungen. " +
            "Prüfen Sie Aufträge vor dem Start mit einem Testlauf und halten Sie von wichtigen Daten immer eine aktuelle Sicherung bereit. " +
            "Für Datenverluste gilt die Haftung nach Punkt 3.\r\n\r\n" +
            "5. Datenschutz\r\n" +
            "Das Programm sammelt keine Nutzungsdaten und sendet nichts an Highlight PC. Ins Internet verbindet es sich nur für Funktionen, " +
            "die Sie nutzen: Die Suche nach neuen Versionen fragt einmal pro Woche bei GitHub nach (dabei erhält GitHub Ihre IP-Adresse; " +
            "abschaltbar unter Extras › Einstellungen), und E-Mail-Berichte werden über das Postfach versendet, das Sie selbst einrichten. " +
            "Mehr dazu: " + PrivacyUrl + "\r\n\r\n" +
            "Verbindlich ist der vollständige Lizenztext (englisch) unten.";

        private const string SummaryEn =
            "HPC Copy&Sync – License terms\r\n" +
            "Copyright © 2026 Highlight PC\r\n\r\n" +
            "1. Use\r\n" +
            "HPC Copy&Sync is free software under the GNU General Public License, version 3 (GPL-3.0). " +
            "You may use the program privately and commercially without restriction and free of charge, and you may study, " +
            "change and pass on the source code. If you distribute the program or a modified version, you must do so under the same " +
            "license and make the source code available.\r\n\r\n" +
            "2. Additional terms (GPL section 7)\r\n" +
            "Modified versions must be marked as changed, use a different name and a different logo, and keep the notice " +
            "“Based on HPC Copy&Sync by Highlight PC”. The names “Highlight PC”, “HPC” and “HPC Copy&Sync” and the Highlight PC logo " +
            "are not covered by the GPL.\r\n\r\n" +
            "3. No warranty, liability\r\n" +
            "The program is provided free of charge, as is, without any warranty. Highlight PC is liable only for intent and gross negligence. " +
            "Liability under mandatory product liability law and for injury to life, body or health remains unaffected.\r\n\r\n" +
            "4. Your data\r\n" +
            "Copy&Sync copies, moves, overwrites and – when synchronizing – deletes files exactly as you set it up. " +
            "Check jobs with a test run before you start them and always keep a current backup of important data. " +
            "Data loss is subject to the liability rules in item 3.\r\n\r\n" +
            "5. Privacy\r\n" +
            "The program collects no usage data and sends nothing to Highlight PC. It only connects to the internet for features you use: " +
            "the check for new versions asks GitHub once a week (GitHub receives your IP address; can be turned off under Tools › Settings), " +
            "and e-mail reports are sent through the mailbox you set up yourself. " +
            "More: " + PrivacyUrl + "\r\n\r\n" +
            "The full license text below is binding.";

        /// <summary>Kurzfassung, danach NOTICE und der vollständige Text der GPL.</summary>
        public static string Full()
        {
            var sb = new StringBuilder(Summary);
            sb.Append("\r\n\r\n").Append('─', 40).Append("\r\n\r\n");
            sb.Append(Resource("NOTICE.txt"));
            sb.Append("\r\n\r\n").Append('─', 40).Append("\r\n\r\n");
            sb.Append(Resource("LICENSE.txt"));
            return sb.ToString();
        }

        private static string Resource(string name)
        {
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
                if (s == null) return English ? "Full text: " + LicenseUrl : "Vollständiger Text: " + LicenseUrl;
                using var r = new StreamReader(s, Encoding.UTF8);
                return r.ReadToEnd().Replace("\r\n", "\n").Replace("\n", "\r\n").TrimEnd();
            }
            catch { return LicenseUrl; }
        }

        public static void Open(string url)
        {
            try { System.Diagnostics.Process.Start(url); } catch { }
        }

        /// <summary>Schreibgeschütztes Textfeld mit dem Lizenztext (Rahmen im HPC-Stil).</summary>
        public static Control Box(out TextBox text)
        {
            var tb = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true, BorderStyle = BorderStyle.None,
                BackColor = Color.White, ForeColor = Theme.Text, Font = Theme.Regular(9f), Text = Full(), TabStop = true, Dock = DockStyle.Fill
            };
            var frame = new Panel { BackColor = Color.White, Padding = new Padding(Theme.Px(10), Theme.Px(8), Theme.Px(2), Theme.Px(8)) };
            frame.Paint += (s, e) =>
            {
                using var p = new Pen(Theme.BorderStrong);
                e.Graphics.DrawRectangle(p, 0, 0, frame.Width - 1, frame.Height - 1);
            };
            frame.Controls.Add(tb);
            tb.HandleCreated += (s, e) => { tb.SelectionStart = 0; tb.SelectionLength = 0; };
            text = tb;
            return frame;
        }

        public static LinkLabel Link(string text, string url, Color back)
        {
            var l = new LinkLabel
            {
                Text = text, AutoSize = true, Font = Theme.Regular(9.25f), LinkColor = Theme.Primary, ActiveLinkColor = Theme.Primary,
                LinkBehavior = LinkBehavior.HoverUnderline, BackColor = back, UseMnemonic = false
            };
            if (url != null) l.LinkClicked += (s, e) => Open(url);
            return l;
        }
    }

    /// <summary>Fenster „Lizenzbestimmungen“ (Programm: Über › Lizenzbestimmungen).</summary>
    internal sealed class LicenseDialog : Form
    {
        public LicenseDialog()
        {
            int Px(double v) => Theme.Px(v);
            Text = LicenseText.English ? "License terms" : "Lizenzbestimmungen";
            Font = Theme.Regular(9.75f);
            BackColor = Theme.Card;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Px(640), Px(560));
            MinimumSize = new Size(Px(420), Px(320));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var box = LicenseText.Box(out _);
            box.Dock = DockStyle.Fill;
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Px(16), Px(16), Px(16), Px(8)), BackColor = Theme.Card };
            body.Controls.Add(box);

            var bar = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, BackColor = Theme.Surface,
                Padding = new Padding(Px(16), Px(12), Px(16), Px(12)), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            bar.Paint += (s, e) => { using var pen = new Pen(Theme.Border); e.Graphics.DrawLine(pen, 0, 0, bar.Width, 0); };
            var ok = new FlatButton(LicenseText.English ? "Close" : "Schließen", ButtonKind.Primary, 110, 36) { DialogResult = DialogResult.OK };
            var privacy = LicenseText.Link(LicenseText.English ? "Privacy policy" : "Datenschutzerklärung", LicenseText.PrivacyUrl, Theme.Surface);
            privacy.Margin = new Padding(0, Px(9), Px(16), 0);
            bar.Controls.Add(ok);
            bar.Controls.Add(privacy);
            AcceptButton = CancelButton = ok;

            Controls.Add(body);
            Controls.Add(bar);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.TintTitleBar(Handle);
        }
    }
}
