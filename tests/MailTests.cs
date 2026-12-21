using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;

namespace RobocopyUI.Tests
{
    /// <summary>Bericht per E-Mail nach geplanten Aufgaben: Empfänger, Inhalt, Einstellungen und Versand an einen Test-Server.</summary>
    public static class MailTests
    {
        [Test]
        public static void Empfaenger_trennen_und_pruefen()
        {
            var ok = Mailer.SplitRecipients("chef@firma.de; it@firma.de,  <backup@firma.de>\nchef@FIRMA.de;;", out var bad);
            Assert.Equal(3, ok.Count, "doppelte Adresse nur einmal");
            Assert.Equal(0, bad.Count);
            Mailer.SplitRecipients("chef@firma.de; keine-adresse; a@b", out bad);
            Assert.Equal(2, bad.Count);
            Assert.True(Mailer.IsAddress("max.mustermann+backup@sub.firma.de"));
            Assert.False(Mailer.IsAddress("max@firma"));
            Assert.False(Mailer.IsAddress(""));
        }

        [Test]
        public static void Wann_gesendet_wird()
        {
            Assert.False(Mailer.ShouldSend("Off", false));
            Assert.False(Mailer.ShouldSend(null, false));
            Assert.True(Mailer.ShouldSend("Error", false));
            Assert.False(Mailer.ShouldSend("Error", true));
            Assert.True(Mailer.ShouldSend("Always", true));
        }

        [Test]
        public static void Betreff_nennt_Ergebnis_und_Rechner()
        {
            Assert.Equal("[HPC Copy&Sync] Nachtsicherung: erfolgreich – BUERO-PC", Mailer.Subject("Nachtsicherung", "ok", false, "BUERO-PC"));
            Assert.True(Mailer.Subject("X", "error", false, "PC").Contains("FEHLER"));
            Assert.True(Mailer.Subject("X", "warn", false, "PC").Contains("mit Warnungen"));
            Assert.True(Mailer.Subject("X", "error", true, "PC").Contains("Testlauf"));
        }

        private static RunRecord Run(string level = "ok") => new RunRecord
        {
            Name = "Fotos", Source = @"C:\Fotos", Destination = @"\\nas\backup\Fotos", ModeName = "Synchronisieren", Level = level,
            Start = new DateTime(2026, 12, 11, 2, 0, 0), Duration = TimeSpan.FromMinutes(5), Code = 1,
            Copied = 120, CopiedBytes = 1536L * 1024 * 1024, Failed = level == "error" ? 1 : 0, VerifyOk = 120, VerifyProblems = 0,
            Failures = level == "error" ? new List<FailedItem> { new FailedItem { Rel = @"2026\IMG_0001.jpg", Reason = "Zugriff verweigert", Code = 5 } } : new List<FailedItem>(),
        };

        [Test]
        public static void Text_mit_Ergebnis_je_Auftrag()
        {
            string body = Mailer.Body("Nachtsicherung", "Fertig – Dateien wurden kopiert.", 1, new DateTime(2026, 12, 11, 2, 0, 0),
                                      TimeSpan.FromMinutes(5), new List<RunRecord> { Run("error") }, "BUERO-PC", "2.0.1", "Der vollständige Bericht ist angehängt.");
            Assert.True(body.Contains("Geplante Aufgabe „Nachtsicherung“ auf BUERO-PC"), body);
            Assert.True(body.Contains("Exitcode: 1"));
            Assert.True(body.Contains(@"Quelle: C:\Fotos"));
            Assert.True(body.Contains(@"Ziel: \\nas\backup\Fotos"));
            Assert.True(body.Contains("Kopiert: " + (120).ToString("N0") + " Dateien"));
            Assert.True(body.Contains(@"2026\IMG_0001.jpg"), "fehlgeschlagene Datei");
            Assert.True(body.Contains("Zugriff verweigert"));
            Assert.True(body.Contains("Der vollständige Bericht ist angehängt."));
            Assert.True(body.Contains("Gesendet von HPC Copy&Sync 2.0.1"));
            Assert.True(body.Contains("\r\n"), "Zeilenenden für E-Mail");
        }

        [Test]
        public static void Einstellungen_pruefen()
        {
            var s = new MailSettings { Server = "smtp.firma.de", From = "backup@firma.de" };
            Assert.Equal(587, s.Port, "Standard-Port");
            Assert.True(s.StartTls, "Standard: verschlüsselt");
            Assert.True(s.Validate() == null, s.Validate());
            Assert.True(s.Configured);
            s.Port = 465; Assert.True(s.Validate().Contains("465"), "Port 465 wird nicht unterstützt");
            s.Port = 587; s.Server = "smtp://smtp.firma.de"; Assert.True(s.Validate() != null, "ohne smtp://");
            s.Server = "smtp.firma.de"; s.From = "backup"; Assert.True(s.Validate() != null, "Absender");
            Assert.False(new MailSettings().Configured);
        }

        [Test]
        public static void Einstellungen_speichern_und_laden_ohne_Kennwort()
        {
            string f = Path.Combine(Path.GetTempPath(), "hpc-mail-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                new MailSettings { Server = "smtp.firma.de", Port = 2525, User = "max@firma.de", From = "backup@firma.de", StartTls = false }.Save(f);
                string json = File.ReadAllText(f);
                Assert.False(json.IndexOf("pass", StringComparison.OrdinalIgnoreCase) >= 0 || json.IndexOf("kennwort", StringComparison.OrdinalIgnoreCase) >= 0,
                             "kein Kennwort in der Datei");
                var l = MailSettings.Load(f);
                Assert.Equal("smtp.firma.de", l.Server);
                Assert.Equal(2525, l.Port);
                Assert.False(l.StartTls);
                Assert.Equal("max@firma.de", l.User);
                Assert.Equal("HPC Copy&Sync", l.FromName, "Standard bleibt");
                Assert.Equal("smtp.x.de", MailSettings.Load(WriteTemp(@"{""Server"":""smtp.x.de""}")).Server, "ältere Datei ohne weitere Felder");
                Assert.Equal(587, MailSettings.Load(WriteTemp(@"{""Server"":""smtp.x.de""}")).Port);
                Assert.Equal("", MailSettings.Load(WriteTemp("kaputt")).Server, "unlesbar: leere Einstellungen");
            }
            finally { File.Delete(f); }
        }

        private static string WriteTemp(string text)
        {
            string f = Path.Combine(Path.GetTempPath(), "hpc-mail-" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(f, text);
            return f;
        }

        [Test]
        public static void Aufgabe_ohne_EMail_Angaben_bleibt_ohne_EMail()
        {
            // Aufgaben aus älteren Versionen kennen die Felder nicht
            var ser = new DataContractJsonSerializer(typeof(TaskOptions));
            var t = (TaskOptions)ser.ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(@"{""Notify"":""Always"",""KeepDays"":30}")));
            Assert.Equal("Off", t.MailWhen);
            Assert.Equal("", t.MailTo);
            Assert.Equal("Always", t.Notify);
            Assert.Equal("Off", new TaskOptions().MailWhen);
        }

        [Test]
        public static void Aufgabe_ohne_Berichtsangaben_speichert_keinen_Bericht()
        {
            // Aufgaben bis 2.2 kennen Bericht und Anhang-Format nicht: kein eigener Bericht, Anhang wie bisher als HTML
            var ser = new DataContractJsonSerializer(typeof(TaskOptions));
            var t = (TaskOptions)ser.ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(@"{""MailWhen"":""Always"",""MailTo"":""a@b.de""}")));
            Assert.Equal("", t.ReportWhat);
            Assert.Equal("", t.ReportDir);
            Assert.Equal("Html", t.MailAttach);
            Assert.Equal(0, TaskOptions.Formats(t.ReportWhat).Count);
            Assert.Equal("Html", new TaskOptions().MailAttach);
        }

        [Test]
        public static void Berichtsformate_HTML_PDF_oder_beide()
        {
            Assert.Equal("Html", string.Join("+", TaskOptions.Formats("Html")));
            Assert.Equal("Pdf", string.Join("+", TaskOptions.Formats("Pdf")));
            Assert.Equal("Html+Pdf", string.Join("+", TaskOptions.Formats("Both")));
            Assert.Equal(0, TaskOptions.Formats(null).Count);
            Assert.Equal(0, TaskOptions.Formats("Unsinn").Count);

            // Wahl bleibt beim Speichern und Laden erhalten
            var o = new TaskOptions { ReportWhat = "Both", ReportDir = @"\\NAS\Berichte", MailAttach = "Pdf" };
            var c = o.Clone();
            Assert.Equal("Both", c.ReportWhat);
            Assert.Equal(@"\\NAS\Berichte", c.ReportDir);
            Assert.Equal("Pdf", c.MailAttach);
        }

        [Test]
        public static void Verlauf_merkt_sich_zweiten_Bericht()
        {
            string f = Path.Combine(Path.GetTempPath(), "hpc-verlauf-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                TaskHistory.Append(f, new TaskRun { Start = "2026-12-21 10:00:00", Report = @"C:\B\a.pdf", Report2 = @"C:\B\a.html" });
                var r = TaskHistory.Load(f).Last;
                Assert.Equal(@"C:\B\a.pdf", r.Report);
                Assert.Equal(@"C:\B\a.html", r.Report2);
                Assert.True(TaskHistory.IsOutputFile(r.Report2));
            }
            finally { File.Delete(f); }
        }

        // ---------------------------------------------------------------- Versand an einen kleinen Test-Server

        /// <summary>Minimaler SMTP-Server (ohne Verschlüsselung) – nimmt genau eine Nachricht an.</summary>
        private sealed class FakeSmtp : IDisposable
        {
            private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            private readonly Thread thread;
            public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
            public readonly List<string> Recipients = new List<string>();
            public string Data = "";
            public FakeSmtp()
            {
                listener.Start();
                thread = new Thread(Serve) { IsBackground = true };
                thread.Start();
            }
            private void Serve()
            {
                try
                {
                    using (var c = listener.AcceptTcpClient())
                    using (var st = c.GetStream())
                    using (var rd = new StreamReader(st, Encoding.ASCII))
                    using (var wr = new StreamWriter(st, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true })
                    {
                        wr.WriteLine("220 test ESMTP");
                        string line;
                        while ((line = rd.ReadLine()) != null)
                        {
                            string u = line.ToUpperInvariant();
                            if (u.StartsWith("EHLO")) { wr.WriteLine("250-test"); wr.WriteLine("250 8BITMIME"); }
                            else if (u.StartsWith("HELO")) wr.WriteLine("250 test");
                            else if (u.StartsWith("MAIL FROM")) wr.WriteLine("250 OK");
                            else if (u.StartsWith("RCPT TO")) { Recipients.Add(line.Substring(8).Trim().Trim(':', '<', '>', ' ')); wr.WriteLine("250 OK"); }
                            else if (u == "DATA")
                            {
                                wr.WriteLine("354 go");
                                var sb = new StringBuilder();
                                while ((line = rd.ReadLine()) != null && line != ".") sb.Append(line).Append('\n');
                                Data = sb.ToString();
                                wr.WriteLine("250 queued");
                            }
                            else if (u == "QUIT") { wr.WriteLine("221 bye"); break; }
                            else wr.WriteLine("250 OK");
                        }
                    }
                }
                catch (Exception) { }
            }
            public void Wait() => thread.Join(10000);
            public void Dispose() => listener.Stop();
        }

        [Test]
        public static void Versand_mit_Anhang_an_Test_Server()
        {
            using (var srv = new FakeSmtp())
            {
                var s = new MailSettings { Server = "localhost", Port = srv.Port, StartTls = false, From = "backup@firma.de", FromName = "Sicherung Büro" };
                string att = Path.Combine(Path.GetTempPath(), "Bericht-" + Guid.NewGuid().ToString("N") + ".html");
                File.WriteAllText(att, "<html><body>Bericht äöü</body></html>", new UTF8Encoding(true));
                try
                {
                    string body = Mailer.Body("Nachtsicherung", "Fertig.", 1, DateTime.Now, TimeSpan.FromSeconds(3), new List<RunRecord> { Run() }, "PC", "2.0.1", null);
                    string err;
                    using (var m = Mailer.Build(s, new[] { "chef@firma.de", "it@firma.de" }, Mailer.Subject("Nachtsicherung", "ok", false, "PC"), body, new[] { att, "/gibt/es/nicht.pdf" }))
                    {
                        Assert.Equal(1, m.Attachments.Count, "fehlende Datei wird übersprungen");
                        err = Mailer.Send(s, null, m);
                    }
                    srv.Wait();
                    Assert.True(err == null, "Fehler: " + err);
                    Assert.Equal(2, srv.Recipients.Count);
                    Assert.Contains("chef@firma.de", srv.Recipients);
                    Assert.True(srv.Data.Contains("Subject:"), "Betreff");
                    Assert.True(srv.Data.Contains(Path.GetFileName(att)), "Anhang mit Dateinamen");
                    Assert.True(srv.Data.IndexOf("multipart/mixed", StringComparison.OrdinalIgnoreCase) >= 0, "Text und Anhang");
                }
                finally { File.Delete(att); }
            }
        }

        [Test]
        public static void Versand_ohne_Server_meldet_Grund()
        {
            var s = new MailSettings { Server = "localhost", Port = 1, StartTls = false, From = "backup@firma.de" };
            using (var m = Mailer.Build(s, new[] { "a@firma.de" }, "x", "y", null))
                Assert.True(!string.IsNullOrEmpty(Mailer.Send(s, null, m)), "Fehlertext statt Ausnahme");
            var bad = new MailSettings { Server = "", From = "backup@firma.de" };
            using (var m = Mailer.Build(new MailSettings { Server = "x", From = "backup@firma.de" }, new[] { "a@firma.de" }, "x", "y", null))
                Assert.True(Mailer.Send(bad, null, m).Contains("SMTP-Server"), "ungültige Einstellungen werden nicht versucht");
        }
    }
}
