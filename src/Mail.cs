using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace RobocopyUI
{
    // =========================================================================
    //  Bericht per E-Mail nach geplanten Aufgaben – als Sicherungsnachweis.
    //  Versand über den SMTP-Server des Benutzers (Einstellungen › E-Mail-Versand). Das Kennwort verwahrt
    //  die Windows-Anmeldeinformationsverwaltung, nie eine Datei. Empfänger und Zeitpunkt stehen in der Aufgabe.
    // =========================================================================
    [DataContract]
    public sealed class MailSettings
    {
        [DataMember] public string Server;
        [DataMember] public int Port;
        [DataMember] public bool StartTls;           // Verbindung mit STARTTLS verschlüsseln (Port 587)
        [DataMember] public string User;             // Anmeldename; leer = ohne Anmeldung
        [DataMember] public string From;             // Absenderadresse
        [DataMember] public string FromName;         // Absendername
        [DataMember] public string Provider;         // Smtp | Microsoft | Google (moderne Anmeldung, siehe MailOAuth.cs)
        [DataMember] public string Account;          // angemeldetes Konto bei Microsoft/Google = Absenderadresse
        [DataMember] public string ClientId;         // eigene App-Registrierung (leer = die von highlight-pc)
        [DataMember] public string ClientSecret;     // nur Google, bei Desktop-Programmen kein Geheimnis

        /// <summary>Name des Eintrags in der Windows-Anmeldeinformationsverwaltung.</summary>
        public const string CredentialName = "E-Mail:SMTP";      // „:“ kommt in Namen von Anmeldeprofilen nicht vor – keine Verwechslung

        public static string FilePath => Path.Combine(AppPaths.Data, "email.json");

        public MailSettings() { Defaults(); }
        [OnDeserializing] private void OnDeserializing(StreamingContext c) => Defaults();
        [OnDeserialized] private void OnDeserialized(StreamingContext c) { Server ??= ""; User ??= ""; From ??= ""; FromName ??= ""; Account ??= ""; ClientId ??= ""; ClientSecret ??= "";
                                                                           if (!OAuthProvider.IsOAuth(Provider)) Provider = OAuthProvider.Smtp; }

        private void Defaults() { Server = ""; Port = 587; StartTls = true; User = ""; From = ""; FromName = "HPC Copy&Sync";
                                Provider = OAuthProvider.Smtp; Account = ""; ClientId = ""; ClientSecret = ""; }

        /// <summary>Versand über Microsoft 365 oder Gmail mit Anmeldung im Browser statt über einen SMTP-Server.</summary>
        public bool IsOAuth => OAuthProvider.IsOAuth(Provider);

        public bool Configured => IsOAuth ? Mailer.IsAddress(Account) : Server.Trim().Length > 0 && From.Trim().Length > 0;

        /// <summary>Absenderadresse: beim SMTP-Server die eingetragene, sonst das angemeldete Konto.</summary>
        public string SenderAddress => (IsOAuth ? Account : From).Trim();

        public static MailSettings Load(string path = null)
        {
            try
            {
                path ??= FilePath;
                if (File.Exists(path))
                    using (var fs = File.OpenRead(path))
                        return (MailSettings)new DataContractJsonSerializer(typeof(MailSettings)).ReadObject(fs);
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            return new MailSettings();
        }

        public void Save(string path = null)
        {
            path ??= FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var fs = File.Create(path))
                new DataContractJsonSerializer(typeof(MailSettings)).WriteObject(fs, this);
        }

        /// <summary>Angaben prüfen; null = in Ordnung, sonst der Grund (für den Dialog).</summary>
        public string Validate()
        {
            if (IsOAuth)
            {
                var p = OAuthProvider.For(this);
                if (string.IsNullOrEmpty(p?.ClientId)) return "Bitte die App-ID der App-Registrierung angeben.";
                if (!Mailer.IsAddress(Account)) return $"Bitte zuerst bei {OAuthProvider.DisplayName(Provider)} anmelden.";
                return null;
            }
            if (Server.Trim().Length == 0) return "Bitte den SMTP-Server angeben, z. B. smtp.ionos.de.";
            if (Server.Trim().IndexOfAny(new[] { ' ', '/', ':' }) >= 0) return "Der SMTP-Server ist nur der Name, ohne „smtp://“ und ohne Port, z. B. smtp.ionos.de.";
            if (Port < 1 || Port > 65535) return "Der Port muss zwischen 1 und 65535 liegen (meist 587).";
            if (Port == 465) return "Port 465 (SSL von Anfang an) wird nicht unterstützt. Bitte Port 587 mit STARTTLS verwenden – das bieten alle gängigen Anbieter an.";
            if (!Mailer.IsAddress(From)) return "Bitte eine gültige Absenderadresse angeben.";
            return null;
        }
    }

    public static class Mailer
    {
        public const int TimeoutMs = 60_000;
        /// <summary>Größere Anhänge lehnen viele Server ab – der Bericht wird dann nicht angehängt (Hinweis im Text).</summary>
        public const long MaxAttachmentBytes = 15L * 1024 * 1024;

        /// <summary>Größter Anhang für diesen Versandweg (Microsoft Graph nimmt je Aufruf nur rund 4 MB an, Base64 eingerechnet).</summary>
        public static long AttachmentLimit(MailSettings s) => s.Provider == OAuthProvider.Microsoft ? 2L * 1024 * 1024 : MaxAttachmentBytes;

        private static readonly Regex AddressRx = new Regex(@"^[^@\s<>""(),;:]+@[^@\s<>""(),;:]+\.[^@\s<>""(),;:]{2,}$");

        public static bool IsAddress(string a) => !string.IsNullOrWhiteSpace(a) && AddressRx.IsMatch(a.Trim());

        /// <summary>Empfänger aus „a@x.de; b@y.de, c@z.de“. bad = was keine Adresse ist.</summary>
        public static List<string> SplitRecipients(string text, out List<string> bad)
        {
            bad = new List<string>();
            var ok = new List<string>();
            foreach (var part in (text ?? "").Split(new[] { ';', ',', '\n', '\r', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string a = part.Trim().Trim('<', '>');
                if (a.Length == 0) continue;
                if (IsAddress(a)) { if (!ok.Contains(a, StringComparer.OrdinalIgnoreCase)) ok.Add(a); }
                else bad.Add(part.Trim());
            }
            return ok;
        }

        /// <summary>Soll nach diesem Lauf eine E-Mail gehen? when = Off | Error | Always.</summary>
        public static bool ShouldSend(string when, bool ok) => when == "Always" || (when == "Error" && !ok);

        /// <summary>Betreff, z. B. „[HPC Copy&Sync] Nächtliche Sicherung: erfolgreich – BUERO-PC“.</summary>
        public static string Subject(string taskName, string level, bool dryRun, string computer)
        {
            string result = dryRun ? "Testlauf" : level == "error" ? "FEHLER" : level == "warn" ? "mit Warnungen" : "erfolgreich";
            return $"[HPC Copy&Sync] {taskName}: {L.T(result)} – {computer}";
        }

        /// <summary>Text der E-Mail: Ergebnis, Zeitraum und je Auftrag eine kurze Zusammenfassung.</summary>
        public static string Body(string taskName, string summary, int exitCode, DateTime started, TimeSpan duration,
                                  IList<RunRecord> runs, string computer, string appVersion, string attachmentNote)
        {
            var sb = new StringBuilder();
            void Line(string s = "") => sb.Append(s).Append("\r\n");
            Line(L.T($"Geplante Aufgabe „{taskName}“ auf {computer}"));
            Line();
            Line(L.T("Ergebnis: ") + L.T(summary));
            Line(L.T($"Exitcode: {exitCode}") + "  (" + L.T(Robo.ExitCodeText(exitCode)) + ")");
            Line(L.T($"Gestartet: {started:dd.MM.yyyy HH:mm:ss}  ·  Dauer: {Fmt.Duration(duration)}"));
            if (runs != null && runs.Count > 0)
            {
                Line(L.T(ReportBuilder.Summary(runs)));
                foreach (var r in runs)
                {
                    Line();
                    Line((r.Name.Length > 0 ? r.Name + "  ·  " : "") + L.T(r.ModeName) + "  ·  " + L.T(ReportBuilder.LevelText(r.Level, r.DryRun)));
                    Line(L.T("Quelle: ") + r.Source);
                    Line(L.T("Ziel: ") + r.Destination);
                    if (r.NotStarted) { Line(L.T(r.Status)); continue; }
                    Line(L.T($"Kopiert: {r.Copied:N0} Dateien ({Fmt.Bytes(r.CopiedBytes)})  ·  Fehler: {r.Failed:N0}"));
                    if (r.VerifyOk >= 0) Line(L.T($"Prüfung: {r.VerifyOk:N0} in Ordnung, {r.VerifyProblems:N0} Abweichungen"));
                    if (r.Failures != null && r.Failures.Count > 0)
                    {
                        foreach (var f in r.Failures.Take(10)) Line("  • " + f.Display + "  –  " + L.T(f.ErrorText));
                        if (r.Failures.Count > 10) Line(L.T($"  … und {r.Failures.Count - 10:N0} weitere"));
                    }
                }
            }
            if (!string.IsNullOrEmpty(attachmentNote)) { Line(); Line(L.T(attachmentNote)); }
            Line();
            Line("-- ");
            Line(L.T($"Gesendet von HPC Copy&Sync {appVersion}") + "  ·  https://www.highlight-pc.de/copy-sync/");
            return sb.ToString();
        }

        /// <summary>Dieselbe Nachricht als HTML im Stil der Berichte (der Text oben bleibt als Ersatz für reine Text-Programme).</summary>
        public static string BodyHtml(string taskName, string summary, int exitCode, DateTime started, TimeSpan duration,
                                      IList<RunRecord> runs, string computer, string appVersion, string attachmentNote, string level, bool dryRun)
        {
            var facts = new List<(string, string)>
            {
                (L.T("Aufgabe"), taskName),
                (L.T("Ergebnis"), L.T(summary)),
                (L.T("Gestartet"), started.ToString("dd.MM.yyyy HH:mm:ss")),
                (L.T("Dauer"), Fmt.Duration(duration)),
                (L.T("Exitcode"), exitCode + "  (" + L.T(Robo.ExitCodeText(exitCode)) + ")"),
            };
            var list = new List<MailHtml.Run>();
            foreach (var r in runs ?? new List<RunRecord>())
            {
                var run = new MailHtml.Run
                {
                    Title = (r.Name.Length > 0 ? r.Name + "  ·  " : "") + L.T(r.ModeName) + "  ·  " + L.T(ReportBuilder.LevelText(r.Level, r.DryRun)),
                    Level = r.DryRun ? "dry" : r.Level, Source = r.Source, Destination = r.Destination,
                };
                if (r.NotStarted) run.Notes.Add(L.T(r.Status));
                else
                {
                    run.Tiles.Add((L.T("Kopiert"), $"{r.Copied:N0}", ""));
                    run.Tiles.Add((L.T("Datenmenge"), Fmt.Bytes(r.CopiedBytes), ""));
                    run.Tiles.Add((L.T("Fehler"), $"{r.Failed:N0}", r.Failed > 0 ? "error" : "ok"));
                    if (r.VerifyOk >= 0) run.Tiles.Add((L.T("Prüfung"), r.VerifyProblems > 0 ? $"{r.VerifyProblems:N0} " + L.T("Abw.") : L.T("in Ordnung"), r.VerifyProblems > 0 ? "warn" : "ok"));
                    if (r.Failures != null)
                    {
                        foreach (var f in r.Failures.Take(10)) run.Notes.Add("• " + f.Display + "  –  " + L.T(f.ErrorText));
                        if (r.Failures.Count > 10) run.Notes.Add(L.T($"… und {r.Failures.Count - 10:N0} weitere"));
                    }
                }
                list.Add(run);
            }
            string verdict = dryRun ? L.T("Testlauf – es wurde nichts verändert.")
                           : runs != null && runs.Count > 0 ? L.T(ReportBuilder.Summary(runs)) : L.T(summary);
            return MailHtml.Page(L.T("Sicherungsnachweis"), computer, L.T($"Geplante Aufgabe „{taskName}“"),
                                 dryRun ? "dry" : level, verdict, facts, list, attachmentNote == null ? null : L.T(attachmentNote), appVersion);
        }

        /// <summary>Nachricht zusammenstellen (ohne zu senden) – getrennt, damit sie sich testen lässt.
        /// html: optional dieselbe Nachricht als HTML (der Text bleibt als Ersatz erhalten).</summary>
        public static MailMessage Build(MailSettings s, IEnumerable<string> to, string subject, string body, IEnumerable<string> attachments, string html = null)
        {
            var m = new MailMessage
            {
                From = new MailAddress(s.SenderAddress, string.IsNullOrWhiteSpace(s.FromName) ? "HPC Copy&Sync" : s.FromName.Trim(), Encoding.UTF8),
                Subject = subject, SubjectEncoding = Encoding.UTF8,
                Body = body, BodyEncoding = Encoding.UTF8, IsBodyHtml = false,
            };
            foreach (var a in to) m.To.Add(a);
            if (!string.IsNullOrEmpty(html))
            {
                m.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(body, Encoding.UTF8, "text/plain"));
                m.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, "text/html"));
            }
            foreach (var f in attachments ?? Enumerable.Empty<string>())
                if (File.Exists(f)) m.Attachments.Add(new Attachment(f));
            return m;
        }

        /// <summary>Senden. password = null: ohne Anmeldung. Rückgabe: null oder der Grund des Fehlers.</summary>
        public static string Send(MailSettings s, string password, MailMessage message)
        {
            string invalid = s.Validate();
            if (invalid != null) return invalid;
            if (s.IsOAuth) return OAuth.Send(s, message);
            try
            {
                try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch (Exception dx) { Diag.Ignored(dx); }
                using (var c = new SmtpClient(s.Server.Trim(), s.Port) { EnableSsl = s.StartTls, Timeout = TimeoutMs, DeliveryMethod = SmtpDeliveryMethod.Network })
                {
                    if (s.User.Trim().Length > 0) { c.UseDefaultCredentials = false; c.Credentials = new NetworkCredential(s.User.Trim(), password ?? ""); }
                    c.Send(message);
                }
                return null;
            }
            catch (SmtpException ex) { return Explain(ex); }
            catch (Exception ex) { return ex.Message; }
        }

        private static string Explain(SmtpException ex)
        {
            string inner = ex.InnerException?.Message;
            string msg = ex.Message + (string.IsNullOrEmpty(inner) ? "" : " – " + inner);
            if (ex.StatusCode == SmtpStatusCode.MustIssueStartTlsFirst) return msg + "\n" + L.T("Tipp: „Verschlüsselt (STARTTLS)“ einschalten.");
            if ((int)ex.StatusCode == 535 || msg.IndexOf("auth", StringComparison.OrdinalIgnoreCase) >= 0)
                return msg + "\n" + L.T("Tipp: Benutzername und Kennwort prüfen. Bei Microsoft 365 und Gmail besser „Microsoft 365“ bzw. „Gmail“ als Anbieter wählen (Anmeldung im Browser).");
            return msg;
        }
    }
}
