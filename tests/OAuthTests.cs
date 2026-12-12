using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RobocopyUI.Tests
{
    /// <summary>E-Mail über Microsoft 365 und Gmail mit moderner Anmeldung: PKCE, Rückleitung, Tokens, Ablage und Versand gegen einen Test-Server.</summary>
    public static class OAuthTests
    {
        // ---------------------------------------------------------------- kleiner HTTP-Server für Token- und Versand-Endpunkte

        private sealed class Request
        {
            public string Method, Path, Body;
            public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, string> Form => OAuth.ParseQuery("?" + Body);
        }

        private sealed class FakeHttp : IDisposable
        {
            private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            public readonly List<Request> Requests = new List<Request>();
            public Func<Request, (int status, string body)> Handler = r => (404, "");
            public string Base => "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
            public FakeHttp()
            {
                listener.Start();
                new Thread(Serve) { IsBackground = true }.Start();
            }
            private void Serve()
            {
                try
                {
                    while (true)
                        using (var c = listener.AcceptTcpClient())
                        using (var st = c.GetStream())
                        {
                            var r = new Request();
                            string line = ReadLine(st);
                            var parts = line.Split(' ');
                            r.Method = parts[0]; r.Path = parts[1];
                            while ((line = ReadLine(st)).Length > 0)
                            {
                                int i = line.IndexOf(':');
                                r.Headers[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                            }
                            int len = r.Headers.TryGetValue("Content-Length", out var l) ? int.Parse(l) : 0;
                            var buf = new byte[len];
                            int got = 0;
                            while (got < len) { int n = st.Read(buf, got, len - got); if (n <= 0) break; got += n; }
                            r.Body = Encoding.UTF8.GetString(buf, 0, got);
                            lock (Requests) Requests.Add(r);
                            var (status, body) = Handler(r);
                            var b = Encoding.UTF8.GetBytes(body);
                            var h = Encoding.ASCII.GetBytes($"HTTP/1.1 {status} X\r\nContent-Type: application/json\r\nContent-Length: {b.Length}\r\nConnection: close\r\n\r\n");
                            st.Write(h, 0, h.Length); st.Write(b, 0, b.Length); st.Flush();
                        }
                }
                catch (Exception) { }
            }
            private static string ReadLine(Stream st)
            {
                var sb = new StringBuilder();
                int b;
                while ((b = st.ReadByte()) >= 0 && b != '\n') if (b != '\r') sb.Append((char)b);
                return sb.ToString();
            }
            public void Dispose() => listener.Stop();
        }

        private static OAuthProvider Provider(FakeHttp srv, string key = OAuthProvider.Google) => new OAuthProvider
        {
            Key = key, Name = "Test", AuthUrl = srv.Base + "/authorize", TokenUrl = srv.Base + "/token",
            Scope = "openid email send", ProfileUrl = key == OAuthProvider.Microsoft ? srv.Base + "/me" : null,
            SendUrl = srv.Base + "/send", SendContentType = key == OAuthProvider.Microsoft ? "text/plain" : "message/rfc822",
            SendBase64 = key == OAuthProvider.Microsoft, MaxMessageBytes = 1_000_000,
            ClientId = "client-123", ClientSecret = key == OAuthProvider.Google ? "geheim" : "", RedirectHost = "127.0.0.1",
        };

        private static string IdToken(string email) =>
            "eyJhbGciOiJub25lIn0." + OAuth.Base64Url(Encoding.UTF8.GetBytes("{\"email\":\"" + email + "\",\"sub\":\"1\"}")) + ".sig";

        /// <summary>Spielt den Browser: ruft die Rückleitung mit Code und dem state aus der Anmelde-Adresse auf.</summary>
        private static Action<string> Browser(Func<Dictionary<string, string>, string> query, List<int> statuses = null) => url =>
        {
            var q = OAuth.ParseQuery(url);
            string redirect = q["redirect_uri"];
            Task.Run(() =>
            {
                Thread.Sleep(50);
                foreach (var target in new[] { redirect + "favicon.ico", redirect + "?" + query(q) })
                {
                    var req = (HttpWebRequest)WebRequest.Create(target);
                    req.Proxy = null;
                    try { using (var r = (HttpWebResponse)req.GetResponse()) statuses?.Add((int)r.StatusCode); }
                    catch (WebException wex) when (wex.Response is HttpWebResponse er) { statuses?.Add((int)er.StatusCode); er.Dispose(); }
                }
            });
        };

        // ---------------------------------------------------------------- Bausteine

        [Test]
        public static void PKCE_nach_RFC_7636()
        {
            // Beispiel aus RFC 7636, Anhang B
            Assert.Equal("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM", OAuth.Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"));
            string v = OAuth.NewVerifier();
            Assert.True(v.Length >= 43 && v.Length <= 128, "Länge " + v.Length);
            Assert.False(v.Contains("+") || v.Contains("/") || v.Contains("="), "Base64url ohne Auffüllung");
            Assert.False(v == OAuth.NewVerifier(), "zufällig");
        }

        [Test]
        public static void Anmelde_Adresse_und_Rueckleitung_auswerten()
        {
            var p = OAuthProvider.For(new MailSettings { Provider = OAuthProvider.Microsoft, ClientId = "abc" });
            string url = OAuth.AuthUrl(p, "http://localhost:5000/", "st&1", "ch", "max@firma.de");
            var q = OAuth.ParseQuery("GET " + url.Substring(url.IndexOf('?')) + " HTTP/1.1");
            Assert.Equal("code", q["response_type"]);
            Assert.Equal("abc", q["client_id"]);
            Assert.Equal("http://localhost:5000/", q["redirect_uri"]);
            Assert.Equal("st&1", q["state"], "Sonderzeichen kodiert");
            Assert.Equal("S256", q["code_challenge_method"]);
            Assert.Equal("max@firma.de", q["login_hint"]);
            Assert.True(q["scope"].Contains("Mail.Send") && q["scope"].Contains("offline_access"));
            Assert.True(url.StartsWith("https://login.microsoftonline.com/common/"), "Geschäfts- und Privatkonten");

            var g = OAuthProvider.For(new MailSettings { Provider = OAuthProvider.Google, ClientId = "g", ClientSecret = "s" });
            Assert.True(g.Scope.Contains("gmail.send") && !g.Scope.Contains("mail.google.com"), "nur Senden, kein Vollzugriff");
            Assert.Equal("127.0.0.1", g.RedirectHost);
            Assert.Equal("s", g.ClientSecret);
            Assert.True(OAuth.AuthUrl(g, "http://127.0.0.1:1/", "s", "c").Contains("access_type=offline"), "dauerhafte Freigabe");
            Assert.Equal(0, OAuth.ParseQuery("GET / HTTP/1.1").Count);
            Assert.Equal("a b", OAuth.ParseQuery("/?x=a+b")["x"]);
        }

        [Test]
        public static void Token_Antworten_und_Fehlertexte()
        {
            var t = OAuth.ParseToken(@"{""access_token"":""AT"",""refresh_token"":""RT"",""expires_in"":3599,""token_type"":""Bearer""}", 200);
            Assert.True(t.Ok);
            Assert.Equal("RT", t.RefreshToken);
            Assert.Equal(3599, t.ExpiresIn);
            var e = OAuth.ParseToken(@"{""error"":""invalid_grant"",""error_description"":""AADSTS70000: token expired\r\nTrace ID: x""}", 400);
            Assert.False(e.Ok);
            string d = OAuth.Describe(e.Error, e.ErrorDescription);
            Assert.True(d.Contains("erneut anmelden") && d.Contains("AADSTS70000") && !d.Contains("Trace"), d);
            Assert.False(OAuth.ParseToken("<html>", 502).Ok);
            Assert.True(OAuth.Describe("invalid_request", "AADSTS65001: consent").Contains("Administrator"));
            Assert.Equal("max@firma.de", OAuth.JwtClaims(IdToken("max@firma.de"))["email"]);
            Assert.True(OAuth.ApiError(@"{""error"":{""code"":""ErrorAccessDenied"",""message"":""Access is denied.""}}", 403,
                                       new OAuthProvider { Key = OAuthProvider.Microsoft }).Contains("Access is denied."));
            Assert.True(OAuth.ApiError("", 401).Contains("erneut anmelden"));
        }

        [Test]
        public static void Einstellungen_mit_Anbieter()
        {
            Assert.Equal(OAuthProvider.Smtp, new MailSettings().Provider);
            Assert.Equal(OAuthProvider.Smtp, MailSettings.Load(WriteTemp(@"{""Server"":""smtp.x.de""}")).Provider, "ältere Datei: SMTP");
            Assert.Equal(OAuthProvider.Smtp, MailSettings.Load(WriteTemp(@"{""Provider"":""Unsinn""}")).Provider);
            var s = new MailSettings { Provider = OAuthProvider.Microsoft, ClientId = "abc", From = "alt@firma.de" };
            Assert.False(s.Configured, "noch nicht angemeldet");
            Assert.True(s.Validate().Contains("anmelden"), s.Validate());
            s.Account = "max@firma.de";
            Assert.True(s.Configured);
            Assert.True(s.Validate() == null, s.Validate());
            Assert.Equal("max@firma.de", s.SenderAddress, "Absender ist das angemeldete Konto");
            using (var m = Mailer.Build(s, new[] { "chef@firma.de" }, "B", "T", null)) Assert.Equal("max@firma.de", m.From.Address);
            Assert.Equal(2L * 1024 * 1024, Mailer.AttachmentLimit(s), "Graph: kleine Anhänge");
            Assert.Equal(Mailer.MaxAttachmentBytes, Mailer.AttachmentLimit(new MailSettings()));
            // mitgelieferte Registrierungen von highlight-pc
            Assert.True(Guid.TryParse(OAuthApps.MicrosoftClientId, out _), "Microsoft: App-ID ist eine GUID");
            if (OAuthApps.GoogleClientId.Length > 0)        // nur, wenn beim Bauen angegeben (HPC_GOOGLE_CLIENT_ID)
            {
                Assert.True(OAuthApps.GoogleClientId.EndsWith(".apps.googleusercontent.com"), "Google: Client-ID");
                Assert.True(OAuthApps.GoogleClientSecret.Length > 0, "Google verlangt den Clientschlüssel");
            }
            Assert.True(new MailSettings { Provider = OAuthProvider.Microsoft, Account = "a@b.de" }.Validate() == null, "ohne eigene App-ID");
            Assert.Equal(OAuthApps.MicrosoftClientId, OAuthProvider.For(new MailSettings { Provider = OAuthProvider.Microsoft }).ClientId);
            var own = OAuthProvider.For(new MailSettings { Provider = OAuthProvider.Google, ClientId = "eigene", ClientSecret = "s2" });
            Assert.Equal("eigene", own.ClientId, "eigene App-ID geht vor");
            Assert.Equal("s2", own.ClientSecret);
        }

        private static string WriteTemp(string text)
        {
            string f = Path.Combine(Path.GetTempPath(), "hpc-mail-" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(f, text);
            return f;
        }

        [Test]
        public static void Nachricht_als_MIME()
        {
            string att = Path.Combine(Path.GetTempPath(), "Bericht-" + Guid.NewGuid().ToString("N") + ".html");
            File.WriteAllText(att, "<html>Bericht</html>");
            try
            {
                var s = new MailSettings { Provider = OAuthProvider.Google, Account = "max@gmail.com", FromName = "Sicherung Büro" };
                using (var m = Mailer.Build(s, new[] { "chef@firma.de" }, "Nachtsicherung: erfolgreich – PC", "Text äöü", new[] { att }))
                {
                    string mime = Encoding.ASCII.GetString(OAuth.Mime(m));
                    Assert.False(mime.StartsWith("X-Sender") || mime.Contains("X-Receiver:"), "ohne Umschlag der Ablage");
                    Assert.True(mime.Contains("max@gmail.com"), "Absender");
                    Assert.True(mime.Contains("chef@firma.de"), "Empfänger");
                    Assert.True(mime.Contains("Subject:"));
                    Assert.True(mime.Contains(Path.GetFileName(att)), "Anhang");
                    Assert.True(mime.Contains("\r\n"), "CRLF");
                }
            }
            finally { File.Delete(att); }
        }

        // ---------------------------------------------------------------- Anmeldung im Browser (gespielt)

        [Test]
        public static void Anmeldung_mit_Rueckleitung_und_Codetausch()
        {
            using (var srv = new FakeHttp())
            {
                srv.Handler = r => r.Path == "/token" ? (200, "{\"access_token\":\"AT1\",\"refresh_token\":\"RT1\",\"id_token\":\"" + IdToken("max@gmail.com") + "\"}") : (404, "");
                var statuses = new List<int>();
                var p = Provider(srv);
                string challenge = null;
                var browser = Browser(q => "state=" + Uri.EscapeDataString(q["state"]) + "&code=CODE42&scope=x", statuses);
                var (tok, account) = OAuth.SignInAsync(p, u => { challenge = OAuth.ParseQuery(u)["code_challenge"]; browser(u); },
                                                       CancellationToken.None, TimeSpan.FromSeconds(20)).GetAwaiter().GetResult();
                Assert.Equal("max@gmail.com", account);
                Assert.Equal("RT1", tok.RefreshToken);
                var f = srv.Requests.Single(r => r.Path == "/token").Form;
                Assert.Equal("authorization_code", f["grant_type"]);
                Assert.Equal("CODE42", f["code"]);
                Assert.Equal("client-123", f["client_id"]);
                Assert.Equal("geheim", f["client_secret"]);
                Assert.True(f["redirect_uri"].StartsWith("http://127.0.0.1:"), f["redirect_uri"]);
                Assert.Equal(challenge, OAuth.Challenge(f["code_verifier"]), "PKCE: Prüfwert passt zum Verifier");
                Thread.Sleep(200);
                Assert.True(statuses.Contains(404) && statuses.Contains(200), "favicon abgewiesen, Rückleitung bestätigt: " + string.Join(",", statuses));
            }
        }

        [Test]
        public static void Anmeldung_Microsoft_ermittelt_Adresse_ueber_Profil()
        {
            using (var srv = new FakeHttp())
            {
                srv.Handler = r =>
                    r.Path == "/token" ? (200, "{\"access_token\":\"AT1\",\"refresh_token\":\"RT1\"}") :
                    r.Path == "/me" && r.Headers["Authorization"] == "Bearer AT1" ? (200, "{\"mail\":null,\"userPrincipalName\":\"geisler@highlight-pc.de\"}") : (401, "");
                var p = Provider(srv, OAuthProvider.Microsoft);
                var (_, account) = OAuth.SignInAsync(p, Browser(q => "code=C&state=" + Uri.EscapeDataString(q["state"])), CancellationToken.None, TimeSpan.FromSeconds(20))
                                        .GetAwaiter().GetResult();
                Assert.Equal("geisler@highlight-pc.de", account);
                Assert.True(srv.Requests.Single(r => r.Path == "/token").Form.ContainsKey("scope"), "Microsoft verlangt scope");
            }
        }

        [Test]
        public static void Anmeldung_abgelehnt_falscher_state_Abbruch_Zeitlimit()
        {
            using (var srv = new FakeHttp())
            {
                var p = Provider(srv);
                // abgelehnt
                var ex = Assert.Throws<InvalidOperationException>(() => OAuth.SignInAsync(p,
                    Browser(q => "error=access_denied&state=" + Uri.EscapeDataString(q["state"])), CancellationToken.None, TimeSpan.FromSeconds(20)).GetAwaiter().GetResult());
                Assert.True(ex.Message.Contains("abgebrochen"), ex.Message);
                // falscher state wird nicht angenommen – Zeitlimit
                Assert.Throws<TimeoutException>(() => OAuth.SignInAsync(p, Browser(q => "code=X&state=falsch"), CancellationToken.None, TimeSpan.FromSeconds(2))
                                                          .GetAwaiter().GetResult());
                // Abbruch durch den Benutzer
                using (var cts = new CancellationTokenSource(500))
                    Assert.Throws<OperationCanceledException>(() => OAuth.SignInAsync(p, u => { }, cts.Token, TimeSpan.FromSeconds(20)).GetAwaiter().GetResult());
                Assert.Equal(0, srv.Requests.Count(r => r.Path == "/token"), "kein Codetausch");
                // ohne App-ID gar nicht erst starten
                p.ClientId = "";
                Assert.Throws<InvalidOperationException>(() => OAuth.SignInAsync(p, u => { }, CancellationToken.None).GetAwaiter().GetResult());
            }
        }

        // ---------------------------------------------------------------- Ablage und Versand

        private static void WithStore(Action body)
        {
            string dir = Path.Combine(Path.GetTempPath(), "hpc-token-" + Guid.NewGuid().ToString("N"));
            MailTokenStore.TestDir = dir;
            MailTokenStore.TestProtect = b => b.Select(x => (byte)(x ^ 0x5A)).ToArray();
            MailTokenStore.TestUnprotect = MailTokenStore.TestProtect;
            try { body(); }
            finally
            {
                MailTokenStore.TestDir = null; MailTokenStore.TestProtect = MailTokenStore.TestUnprotect = null;
                OAuthProvider.TestOverride = null;
                try { Directory.Delete(dir, true); } catch (Exception) { }
            }
        }

        [Test]
        public static void Token_Ablage_je_Anbieter_verschluesselt()
        {
            WithStore(() =>
            {
                MailTokenStore.Save(OAuthProvider.Microsoft, "max@firma.de", "RT-geheim");
                MailTokenStore.Save(OAuthProvider.Microsoft, "max@firma.de", "RT-neu");           // ersetzen
                Assert.False(File.ReadAllText(MailTokenStore.PathFor(OAuthProvider.Microsoft)).Contains("RT-neu"), "nicht im Klartext");
                Assert.Equal("RT-neu", MailTokenStore.Load(OAuthProvider.Microsoft).RefreshToken);
                Assert.Equal("max@firma.de", MailTokenStore.Load(OAuthProvider.Microsoft).Account);
                Assert.True(MailTokenStore.Load(OAuthProvider.Google) == null, "je Anbieter getrennt");
                File.WriteAllBytes(MailTokenStore.PathFor(OAuthProvider.Google), new byte[] { 1, 2, 3 });
                Assert.True(MailTokenStore.Load(OAuthProvider.Google) == null, "unlesbar: nicht angemeldet");
                MailTokenStore.Delete(OAuthProvider.Microsoft);
                Assert.True(MailTokenStore.Load(OAuthProvider.Microsoft) == null);
            });
        }

        [Test]
        public static void Versand_Microsoft_Graph_mit_Erneuerung()
        {
            WithStore(() =>
            {
                using (var srv = new FakeHttp())
                {
                    srv.Handler = r =>
                        r.Path == "/token" ? (200, "{\"access_token\":\"AT2\",\"refresh_token\":\"RT2\"}") :
                        r.Path == "/send" ? (r.Headers["Authorization"] == "Bearer AT2" ? (202, "") : (401, "")) : (404, "");
                    OAuthProvider.TestOverride = (k, s) => Provider(srv, OAuthProvider.Microsoft);
                    var ms = new MailSettings { Provider = OAuthProvider.Microsoft, Account = "max@firma.de", ClientId = "x" };
                    Assert.True(Mailer.Send(ms, null, Mailer.Build(ms, new[] { "chef@firma.de" }, "B", "T", null)).Contains("Nicht bei"), "ohne Anmeldung");
                    MailTokenStore.Save(OAuthProvider.Microsoft, "max@firma.de", "RT1");
                    string err;
                    using (var m = Mailer.Build(ms, new[] { "chef@firma.de" }, "Nachtsicherung: erfolgreich", "Text", null)) err = Mailer.Send(ms, null, m);
                    Assert.True(err == null, "Fehler: " + err);
                    var tok = srv.Requests.Last(r => r.Path == "/token").Form;
                    Assert.Equal("refresh_token", tok["grant_type"]);
                    Assert.Equal("RT1", tok["refresh_token"]);
                    var send = srv.Requests.Single(r => r.Path == "/send");
                    Assert.Equal("text/plain", send.Headers["Content-Type"]);
                    string mime = Encoding.ASCII.GetString(Convert.FromBase64String(send.Body));
                    Assert.True(mime.Contains("max@firma.de") && mime.Contains("chef@firma.de"), mime);
                    Assert.Equal("RT2", MailTokenStore.Load(OAuthProvider.Microsoft).RefreshToken, "neues Token abgelegt");
                }
            });
        }

        [Test]
        public static void Versand_Gmail_und_Fehler_des_Anbieters()
        {
            WithStore(() =>
            {
                using (var srv = new FakeHttp())
                {
                    bool expired = false;
                    srv.Handler = r =>
                        r.Path == "/token" ? (expired ? (400, "{\"error\":\"invalid_grant\",\"error_description\":\"Token has been expired or revoked.\"}")
                                                      : (200, "{\"access_token\":\"AT\"}")) :
                        r.Path == "/send" ? (200, "{\"id\":\"1\"}") : (404, "");
                    OAuthProvider.TestOverride = (k, s) => Provider(srv, OAuthProvider.Google);
                    var gs = new MailSettings { Provider = OAuthProvider.Google, Account = "max@gmail.com", ClientId = "x" };
                    MailTokenStore.Save(OAuthProvider.Google, "max@gmail.com", "RT");
                    using (var m = Mailer.Build(gs, new[] { "chef@firma.de" }, "B", "T", null)) Assert.True(Mailer.Send(gs, null, m) == null);
                    var send = srv.Requests.Single(r => r.Path == "/send");
                    Assert.Equal("message/rfc822", send.Headers["Content-Type"]);
                    Assert.True(send.Body.Contains("Subject:"), "roh, nicht Base64");
                    Assert.Equal("RT", MailTokenStore.Load(OAuthProvider.Google).RefreshToken, "Google: Token bleibt");
                    expired = true;
                    string err;
                    using (var m = Mailer.Build(gs, new[] { "chef@firma.de" }, "B", "T", null)) err = Mailer.Send(gs, null, m);
                    Assert.True(err != null && err.Contains("erneut anmelden") && err.Contains("expired"), err);
                }
            });
        }
    }
}
