using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RobocopyUI
{
    // =========================================================================
    //  E-Mail über Microsoft 365 / Outlook.com und Gmail mit moderner Anmeldung (OAuth 2.0).
    //  Der Benutzer meldet sich einmal im Browser beim Anbieter an (mit Mehrfaktor-Anmeldung, falls eingerichtet).
    //  Copy&Sync erhält dabei nur das Recht, E-Mails in seinem Namen zu senden, und bekommt nie das Kennwort zu sehen.
    //  Ablauf: Autorisierungscode mit PKCE, Rückleitung an einen kurzzeitigen Empfänger auf 127.0.0.1 / localhost
    //  (RFC 8252). Das Aktualisierungs-Token liegt mit DPAPI verschlüsselt im Datenordner – nur dasselbe
    //  Windows-Konto kann es lesen. Versand über die HTTP-Schnittstellen (Microsoft Graph, Gmail API),
    //  nicht über SMTP: Dort schaltet Microsoft die Anmeldung mit Kennwort ab, und SMTP AUTH ist in vielen
    //  Microsoft-365-Mandanten ohnehin gesperrt.
    // =========================================================================

    /// <summary>
    /// Anwendungs-Registrierungen von highlight-pc für die Anmeldung (Anleitung: docs/EMAIL-OAUTH.md).
    /// Die Microsoft-App-ID steht hier. Die Google-Angaben kommen beim Bauen aus den Umgebungsvariablen
    /// HPC_GOOGLE_CLIENT_ID und HPC_GOOGLE_CLIENT_SECRET (auf GitHub: Actions-Secrets gleichen Namens) –
    /// GitHub lässt Google-Client-IDs nicht in ein öffentliches Repository. Bei Desktop-Programmen ist der
    /// Google-„Clientschlüssel“ kein Geheimnis (Google: „installed apps … cannot keep secrets“).
    /// Im Dialog lässt sich stattdessen eine eigene App-ID eintragen, z. B. für eine Registrierung im eigenen Mandanten.
    /// </summary>
    public static class OAuthApps
    {
        public const string MicrosoftClientId = "34a87454-a48e-4e28-9d20-d3aef67cfa8b";      // Entra: alle Organisationen + private Konten
        public static readonly string GoogleClientId = Metadata("HpcGoogleClientId");
        public static readonly string GoogleClientSecret = Metadata("HpcGoogleClientSecret");

        private static string Metadata(string key) =>
            (typeof(OAuthApps).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
                .Cast<System.Reflection.AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value ?? "").Trim();
    }

    public sealed class OAuthProvider
    {
        public string Key, Name, AuthUrl, TokenUrl, Scope, ProfileUrl, SendUrl, SendContentType;
        public string ClientId, ClientSecret;
        /// <summary>Host der Rückleitung: Microsoft verlangt „localhost“, Google empfiehlt „127.0.0.1“.</summary>
        public string RedirectHost;
        /// <summary>Microsoft Graph erwartet die Nachricht Base64-kodiert, Gmail roh (message/rfc822).</summary>
        public bool SendBase64;
        /// <summary>Größte Nachricht, die der Anbieter in einem Aufruf annimmt (Graph: 4 MB je Anfrage, nach Base64).</summary>
        public long MaxMessageBytes;
        /// <summary>Zusätzliche Parameter der Anmeldeseite.</summary>
        public string AuthExtra = "";

        public const string Smtp = "Smtp", Microsoft = "Microsoft", Google = "Google";

        /// <summary>Nur für Tests: eigene Endpunkte statt der echten.</summary>
        internal static Func<string, MailSettings, OAuthProvider> TestOverride;

        public static bool IsOAuth(string key) => key == Microsoft || key == Google;

        public static OAuthProvider For(MailSettings s)
        {
            var o = TestOverride?.Invoke(s.Provider, s);
            if (o != null) return o;
            string id = (s.ClientId ?? "").Trim(), secret = (s.ClientSecret ?? "").Trim();
            if (s.Provider == Microsoft)
                return new OAuthProvider
                {
                    Key = Microsoft, Name = "Microsoft 365 / Outlook.com",
                    // „common“: Geschäfts- und Schulkonten aller Mandanten sowie private Microsoft-Konten (outlook.com, hotmail.de)
                    AuthUrl = "https://login.microsoftonline.com/common/oauth2/v2.0/authorize",
                    TokenUrl = "https://login.microsoftonline.com/common/oauth2/v2.0/token",
                    Scope = "offline_access https://graph.microsoft.com/Mail.Send https://graph.microsoft.com/User.Read",
                    ProfileUrl = "https://graph.microsoft.com/v1.0/me?$select=mail,userPrincipalName",
                    SendUrl = "https://graph.microsoft.com/v1.0/me/sendMail",
                    SendContentType = "text/plain", SendBase64 = true,
                    MaxMessageBytes = 2_900_000,
                    ClientId = id.Length > 0 ? id : OAuthApps.MicrosoftClientId, ClientSecret = "",
                    RedirectHost = "localhost", AuthExtra = "&prompt=select_account",
                };
            if (s.Provider == Google)
                return new OAuthProvider
                {
                    Key = Google, Name = "Gmail / Google Workspace",
                    AuthUrl = "https://accounts.google.com/o/oauth2/v2/auth",
                    TokenUrl = "https://oauth2.googleapis.com/token",
                    Scope = "openid email https://www.googleapis.com/auth/gmail.send",
                    SendUrl = "https://gmail.googleapis.com/upload/gmail/v1/users/me/messages/send?uploadType=media",
                    SendContentType = "message/rfc822", SendBase64 = false,
                    MaxMessageBytes = 30L * 1024 * 1024,
                    ClientId = id.Length > 0 ? id : OAuthApps.GoogleClientId,
                    ClientSecret = id.Length > 0 ? secret : OAuthApps.GoogleClientSecret,
                    RedirectHost = "127.0.0.1", AuthExtra = "&access_type=offline&prompt=consent%20select_account",
                };
            return null;
        }

        public static string DisplayName(string key) =>
            key == Microsoft ? "Microsoft 365 / Outlook.com" : key == Google ? "Gmail / Google Workspace" : "SMTP-Server";
    }

    public sealed class TokenResult
    {
        public string AccessToken, RefreshToken, IdToken, Error, ErrorDescription;
        public int ExpiresIn;
        public bool Ok => Error == null && !string.IsNullOrEmpty(AccessToken);
    }

    public static class OAuth
    {
        public static readonly TimeSpan SignInTimeout = TimeSpan.FromMinutes(5);
        private const int HttpTimeoutMs = 60_000;

        // ------------------------------------------------------------ PKCE (RFC 7636)

        public static string NewVerifier() => Base64Url(RandomBytes(32));                  // 43 Zeichen
        public static string Challenge(string verifier)
        {
            using (var sha = SHA256.Create()) return Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        }
        public static string NewState() => Base64Url(RandomBytes(16));

        private static byte[] RandomBytes(int n)
        {
            var b = new byte[n];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return b;
        }

        public static string Base64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        public static byte[] FromBase64Url(string s)
        {
            s = s.Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4) { case 2: s += "=="; break; case 3: s += "="; break; }
            return Convert.FromBase64String(s);
        }

        public static string AuthUrl(OAuthProvider p, string redirect, string state, string challenge, string loginHint = null) =>
            p.AuthUrl + "?response_type=code" +
            "&client_id=" + Uri.EscapeDataString(p.ClientId) +
            "&redirect_uri=" + Uri.EscapeDataString(redirect) +
            "&scope=" + Uri.EscapeDataString(p.Scope) +
            "&state=" + Uri.EscapeDataString(state) +
            "&code_challenge=" + Uri.EscapeDataString(challenge) + "&code_challenge_method=S256" +
            (string.IsNullOrEmpty(loginHint) ? "" : "&login_hint=" + Uri.EscapeDataString(loginHint)) +
            p.AuthExtra;

        /// <summary>Parameter aus „GET /?code=…&amp;state=… HTTP/1.1“.</summary>
        public static Dictionary<string, string> ParseQuery(string requestLine)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(requestLine)) return d;
            var parts = requestLine.Split(' ');
            string target = parts.Length >= 2 ? parts[1] : parts[0];
            int q = target.IndexOf('?');
            if (q < 0) return d;
            foreach (var kv in target.Substring(q + 1).Split('&'))
            {
                if (kv.Length == 0) continue;
                int e = kv.IndexOf('=');
                string k = Unescape(e < 0 ? kv : kv.Substring(0, e)), v = e < 0 ? "" : Unescape(kv.Substring(e + 1));
                if (!d.ContainsKey(k)) d[k] = v;
            }
            return d;
        }

        private static string Unescape(string s) => Uri.UnescapeDataString(s.Replace('+', ' '));

        // ------------------------------------------------------------ Anmeldung im Browser

        /// <summary>
        /// Anmeldung: Empfänger auf der Loopback-Adresse starten, Anmeldeseite öffnen, auf die Rückleitung warten,
        /// Code gegen Tokens tauschen und die Absenderadresse ermitteln. Liefert das Konto oder wirft mit verständlichem Grund.
        /// </summary>
        public static async Task<(TokenResult token, string account)> SignInAsync(OAuthProvider p, Action<string> openBrowser,
                                                                                  CancellationToken ct, TimeSpan? timeout = null, string loginHint = null)
        {
            if (string.IsNullOrEmpty(p.ClientId)) throw new InvalidOperationException(L.T("Für die Anmeldung fehlt die App-ID."));
            var v4 = new TcpListener(IPAddress.Loopback, 0);
            v4.Start();
            int port = ((IPEndPoint)v4.LocalEndpoint).Port;
            TcpListener v6 = null;
            if (p.RedirectHost == "localhost")                         // „localhost“ kann der Browser auch als ::1 auflösen
                try { v6 = new TcpListener(IPAddress.IPv6Loopback, port); v6.Start(); }
                catch (Exception dx) { Diag.Ignored(dx, "IPv6-Loopback"); v6 = null; }
            string redirect = $"http://{p.RedirectHost}:{port}/";
            string verifier = NewVerifier(), state = NewState();
            Dictionary<string, string> answer;
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                cts.CancelAfter(timeout ?? SignInTimeout);
                using (cts.Token.Register(() => { try { v4.Stop(); } catch { } try { v6?.Stop(); } catch { } }))
                {
                    try
                    {
                        openBrowser(AuthUrl(p, redirect, state, Challenge(verifier), loginHint));
                        answer = await WaitForRedirect(v4, v6, state, cts.Token).ConfigureAwait(false);
                    }
                    catch (Exception) when (cts.IsCancellationRequested)
                    {
                        if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                        throw new TimeoutException(L.T("Die Anmeldung wurde nicht rechtzeitig abgeschlossen. Bitte erneut versuchen."));
                    }
                    finally { try { v4.Stop(); } catch { } try { v6?.Stop(); } catch { } }
                }
            }
            if (answer.TryGetValue("error", out var err))
                throw new InvalidOperationException(Describe(err, answer.TryGetValue("error_description", out var ed) ? ed : null));
            var tok = await Task.Run(() => Exchange(p, answer["code"], verifier, redirect)).ConfigureAwait(false);
            if (!tok.Ok) throw new InvalidOperationException(Describe(tok.Error, tok.ErrorDescription));
            if (string.IsNullOrEmpty(tok.RefreshToken))
                throw new InvalidOperationException(L.T("Der Anbieter hat keine dauerhafte Freigabe erteilt. Bitte erneut anmelden."));
            string account = await Task.Run(() => Account(p, tok)).ConfigureAwait(false);
            if (!Mailer.IsAddress(account)) throw new InvalidOperationException(L.T("Die E-Mail-Adresse des Kontos ließ sich nicht ermitteln."));
            return (tok, account);
        }

        private static async Task<Dictionary<string, string>> WaitForRedirect(TcpListener v4, TcpListener v6, string state, CancellationToken ct)
        {
            Task<TcpClient> a4 = v4.AcceptTcpClientAsync(), a6 = v6?.AcceptTcpClientAsync();
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var done = a6 == null ? await Task.WhenAny(a4).ConfigureAwait(false) : await Task.WhenAny(a4, a6).ConfigureAwait(false);
                var client = await done.ConfigureAwait(false);
                if (done == a4) a4 = v4.AcceptTcpClientAsync(); else a6 = v6.AcceptTcpClientAsync();
                using (client)
                {
                    client.ReceiveTimeout = 10_000; client.SendTimeout = 10_000;
                    var st = client.GetStream();
                    string line;
                    try { line = ReadRequestHead(st); } catch (Exception dx) { Diag.Ignored(dx, "Rückleitung"); continue; }
                    var q = ParseQuery(line);
                    bool relevant = line.StartsWith("GET / ", StringComparison.Ordinal) || line.StartsWith("GET /?", StringComparison.Ordinal);
                    if (!relevant || (!q.ContainsKey("code") && !q.ContainsKey("error")))
                    { Respond(st, 404, "Not found"); continue; }                       // z. B. /favicon.ico
                    if (!q.TryGetValue("state", out var s) || s != state)
                    { Respond(st, 400, Page(false, L.T("Ungültige Antwort – bitte die Anmeldung in HPC Copy&Sync neu starten."))); continue; }
                    bool ok = q.ContainsKey("code") && !q.ContainsKey("error");
                    Respond(st, 200, Page(ok, ok ? L.T("Sie können dieses Fenster schließen und zu HPC Copy&Sync zurückkehren.")
                                                 : L.T("Die Anmeldung wurde abgebrochen oder abgelehnt.")));
                    return q;
                }
            }
        }

        /// <summary>Kopf der HTTP-Anfrage lesen (bis zur Leerzeile); liefert die erste Zeile.</summary>
        private static string ReadRequestHead(Stream st)
        {
            var sb = new StringBuilder();
            int b;
            while (sb.Length < 16 * 1024 && (b = st.ReadByte()) >= 0)
            {
                sb.Append((char)b);
                if (sb.Length >= 4 && sb[sb.Length - 1] == '\n' && sb.ToString(sb.Length - 4, 4) == "\r\n\r\n") break;
            }
            string head = sb.ToString();
            int e = head.IndexOf("\r\n", StringComparison.Ordinal);
            return e < 0 ? head : head.Substring(0, e);
        }

        private static void Respond(Stream st, int code, string html)
        {
            var body = Encoding.UTF8.GetBytes(html);
            string reason = code == 200 ? "OK" : code == 400 ? "Bad Request" : "Not Found";
            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {code} {reason}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\n" +
                                              "Cache-Control: no-store\r\nConnection: close\r\n\r\n");
            st.Write(head, 0, head.Length);
            st.Write(body, 0, body.Length);
            st.Flush();
        }

        private static string Page(bool ok, string text)
        {
            string title = ok ? L.T("Anmeldung abgeschlossen") : L.T("Anmeldung nicht abgeschlossen");
            string color = ok ? "#2f9e83" : "#c0392b";
            return "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>HPC Copy&amp;Sync</title></head>" +
                   "<body style=\"font-family:Segoe UI,Arial,sans-serif;background:#f4f6f6;margin:0\">" +
                   "<div style=\"max-width:520px;margin:80px auto;background:#fff;border-radius:10px;padding:32px;box-shadow:0 2px 12px rgba(0,0,0,.08)\">" +
                   $"<div style=\"color:#0b4f45;font-weight:600\">HPC Copy&amp;Sync</div><h2 style=\"color:{color}\">{WebUtility.HtmlEncode(title)}</h2>" +
                   $"<p>{WebUtility.HtmlEncode(text)}</p></div></body></html>";
        }

        // ------------------------------------------------------------ Tokens

        public static TokenResult Exchange(OAuthProvider p, string code, string verifier, string redirect)
        {
            var f = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("grant_type", "authorization_code"),
                new KeyValuePair<string, string>("code", code),
                new KeyValuePair<string, string>("redirect_uri", redirect),
                new KeyValuePair<string, string>("code_verifier", verifier),
            };
            return TokenCall(p, f);
        }

        public static TokenResult Refresh(OAuthProvider p, string refreshToken) =>
            TokenCall(p, new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("grant_type", "refresh_token"),
                new KeyValuePair<string, string>("refresh_token", refreshToken),
            });

        private static TokenResult TokenCall(OAuthProvider p, List<KeyValuePair<string, string>> f)
        {
            f.Add(new KeyValuePair<string, string>("client_id", p.ClientId));
            if (!string.IsNullOrEmpty(p.ClientSecret)) f.Add(new KeyValuePair<string, string>("client_secret", p.ClientSecret));
            if (p.Key == OAuthProvider.Microsoft) f.Add(new KeyValuePair<string, string>("scope", p.Scope));
            string form = string.Join("&", f.Select(kv => kv.Key + "=" + Uri.EscapeDataString(kv.Value ?? "")));
            string text;
            int status;
            try { text = Http("POST", p.TokenUrl, null, "application/x-www-form-urlencoded", Encoding.ASCII.GetBytes(form), out status); }
            catch (Exception ex) { return new TokenResult { Error = "network", ErrorDescription = ex.Message }; }
            return ParseToken(text, status);
        }

        public static TokenResult ParseToken(string json, int status)
        {
            object parsed;
            try { parsed = MiniJson.Parse(json ?? ""); } catch (Exception) { parsed = null; }
            var o = parsed as Dictionary<string, object>;
            if (o == null) return new TokenResult { Error = "invalid_response", ErrorDescription = $"HTTP {status}" };
            string S(string k) => o.TryGetValue(k, out var v) ? v as string : null;
            var r = new TokenResult
            {
                AccessToken = S("access_token"), RefreshToken = S("refresh_token"), IdToken = S("id_token"),
                Error = S("error"), ErrorDescription = S("error_description"),
            };
            if (o.TryGetValue("expires_in", out var e)) int.TryParse(Convert.ToString(e, System.Globalization.CultureInfo.InvariantCulture), out r.ExpiresIn);
            if (r.Error == null && string.IsNullOrEmpty(r.AccessToken)) { r.Error = "invalid_response"; r.ErrorDescription = $"HTTP {status}"; }
            return r;
        }

        /// <summary>Absenderadresse des angemeldeten Kontos.</summary>
        public static string Account(OAuthProvider p, TokenResult tok)
        {
            if (!string.IsNullOrEmpty(tok.IdToken))
            {
                var claims = JwtClaims(tok.IdToken);
                if (claims != null && claims.TryGetValue("email", out var em) && em is string es && Mailer.IsAddress(es)) return es;
            }
            if (string.IsNullOrEmpty(p.ProfileUrl)) return null;
            string text = Http("GET", p.ProfileUrl, "Bearer " + tok.AccessToken, null, null, out int status);
            if (status >= 300) throw new InvalidOperationException(ApiError(text, status));
            if (!(MiniJson.Parse(text) is Dictionary<string, object> o)) return null;
            string mail = o.TryGetValue("mail", out var m) ? m as string : null;
            string upn = o.TryGetValue("userPrincipalName", out var u) ? u as string : null;
            return Mailer.IsAddress(mail) ? mail : upn;
        }

        /// <summary>Nutzdaten eines ID-Tokens (ohne Signaturprüfung – es kommt direkt per TLS vom Anbieter).</summary>
        public static Dictionary<string, object> JwtClaims(string jwt)
        {
            try
            {
                var parts = jwt.Split('.');
                if (parts.Length < 2) return null;
                return MiniJson.Parse(Encoding.UTF8.GetString(FromBase64Url(parts[1]))) as Dictionary<string, object>;
            }
            catch (Exception dx) { Diag.Ignored(dx); return null; }
        }

        // ------------------------------------------------------------ Versand

        /// <summary>Gültiges Zugriffs-Token für den Versand; erneuert es mit dem abgelegten Aktualisierungs-Token. null + err bei Fehler.</summary>
        public static string AccessToken(MailSettings s, out string err)
        {
            var p = OAuthProvider.For(s);
            err = null;
            var stored = MailTokenStore.Load(s.Provider);
            if (stored == null || string.IsNullOrEmpty(stored.RefreshToken))
            {
                err = L.T($"Nicht bei {OAuthProvider.DisplayName(s.Provider)} angemeldet (Extras › Einstellungen › E-Mail-Versand). " +
                          "Läuft die Aufgabe unter einem anderen Windows-Konto, muss die Anmeldung unter diesem Konto erfolgen.");
                return null;
            }
            if (string.IsNullOrEmpty(p.ClientId)) { err = L.T("Für die Anmeldung fehlt die App-ID."); return null; }
            var tok = Refresh(p, stored.RefreshToken);
            if (!tok.Ok) { err = Describe(tok.Error, tok.ErrorDescription); return null; }
            if (!string.IsNullOrEmpty(tok.RefreshToken) && tok.RefreshToken != stored.RefreshToken)   // Microsoft gibt bei jeder Erneuerung ein neues aus
                try { MailTokenStore.Save(s.Provider, stored.Account, tok.RefreshToken); } catch (Exception dx) { Diag.Ignored(dx, "Token ablegen"); }
            return tok.AccessToken;
        }

        public static string Send(MailSettings s, MailMessage message)
        {
            var p = OAuthProvider.For(s);
            if (p == null) return L.T("Unbekannter E-Mail-Anbieter.");
            byte[] mime;
            try { mime = Mime(message); }
            catch (Exception ex) { return L.T("Die Nachricht ließ sich nicht zusammenstellen: ") + ex.Message; }
            byte[] payload = p.SendBase64 ? Encoding.ASCII.GetBytes(Convert.ToBase64String(mime)) : mime;
            if (mime.Length > p.MaxMessageBytes)
                return L.T($"Die Nachricht ist zu groß für {p.Name} ({Fmt.Bytes(mime.Length)}).");
            string access = AccessToken(s, out string err);
            if (access == null) return err;
            try
            {
                string text = Http("POST", p.SendUrl, "Bearer " + access, p.SendContentType, payload, out int status);
                return status >= 200 && status < 300 ? null : ApiError(text, status, p);
            }
            catch (Exception ex) { return ex.Message; }
        }

        /// <summary>Nachricht als MIME-Text (RFC 5322) – über das Ablageverzeichnis von SmtpClient, ohne eigene Kodierung.</summary>
        public static byte[] Mime(MailMessage m)
        {
            string dir = Path.Combine(Path.GetTempPath(), "HPC-CopySync-Mime-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                using (var c = new SmtpClient("localhost") { DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory, PickupDirectoryLocation = dir })
                    c.Send(m);
                string f = Directory.GetFiles(dir, "*.eml").Single();
                string text = File.ReadAllText(f, Encoding.ASCII);
                // Umschlag-Kopfzeilen der Ablage gehören nicht zur Nachricht
                var lines = text.Split(new[] { "\r\n" }, StringSplitOptions.None).ToList();
                while (lines.Count > 0 && (lines[0].StartsWith("X-Sender:", StringComparison.OrdinalIgnoreCase) ||
                                           lines[0].StartsWith("X-Receiver:", StringComparison.OrdinalIgnoreCase)))
                    lines.RemoveAt(0);
                return Encoding.ASCII.GetBytes(string.Join("\r\n", lines));
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception dx) { Diag.Ignored(dx); } }
        }

        // ------------------------------------------------------------ HTTP und Fehlertexte

        internal static string Http(string method, string url, string auth, string contentType, byte[] body, out int status)
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch (Exception dx) { Diag.Ignored(dx); }
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.UserAgent = "HPC-CopySync/" + (typeof(OAuth).Assembly.GetName().Version?.ToString(3) ?? "");
            req.Accept = "application/json";
            req.Timeout = HttpTimeoutMs; req.ReadWriteTimeout = HttpTimeoutMs;
            if (auth != null) req.Headers[HttpRequestHeader.Authorization] = auth;
            if (body != null)
            {
                req.ContentType = contentType;
                req.ContentLength = body.Length;
                using (var rs = req.GetRequestStream()) rs.Write(body, 0, body.Length);
            }
            HttpWebResponse resp;
            try { resp = (HttpWebResponse)req.GetResponse(); }
            catch (WebException wex) when (wex.Response is HttpWebResponse er) { resp = er; }
            using (resp)
            using (var st = resp.GetResponseStream())
            using (var rd = new StreamReader(st ?? Stream.Null, Encoding.UTF8))
            {
                status = (int)resp.StatusCode;
                var buf = new char[256 * 1024];
                int n = rd.ReadBlock(buf, 0, buf.Length);
                return new string(buf, 0, n);
            }
        }

        /// <summary>Fehlermeldung aus der Antwort von Graph bzw. Gmail (error.message), mit Hinweis für häufige Fälle.</summary>
        public static string ApiError(string json, int status, OAuthProvider p = null)
        {
            string msg = null, code = null;
            try
            {
                if (MiniJson.Parse(json ?? "") is Dictionary<string, object> o && o.TryGetValue("error", out var e))
                {
                    if (e is Dictionary<string, object> ed)
                    {
                        msg = ed.TryGetValue("message", out var m) ? m as string : null;
                        code = ed.TryGetValue("code", out var c) ? Convert.ToString(c) : null;
                    }
                    else msg = e as string;
                }
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            string text = $"HTTP {status}" + (code != null ? " " + code : "") + (msg != null ? ": " + msg : "");
            if (status == 401) text += "\n" + L.T("Tipp: Unter Extras › Einstellungen › E-Mail-Versand erneut anmelden.");
            else if (status == 403 && p?.Key == OAuthProvider.Microsoft)
                text += "\n" + L.T("Tipp: Das Postfach braucht eine Exchange-Online-Lizenz; der Administrator muss die App eventuell freigeben.");
            else if (status == 403 && p?.Key == OAuthProvider.Google)
                text += "\n" + L.T("Tipp: Bei der Anmeldung das Senden von E-Mails erlauben (Häkchen setzen) und erneut anmelden.");
            return text;
        }

        /// <summary>Verständlicher Text zu OAuth-Fehlern (RFC 6749 bzw. Microsoft-AADSTS-Meldungen).</summary>
        public static string Describe(string error, string description)
        {
            string first = (description ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            string tip = null;
            if (error == "invalid_grant")
                tip = L.T("Die Anmeldung ist abgelaufen oder wurde widerrufen. Bitte unter Extras › Einstellungen › E-Mail-Versand erneut anmelden.");
            else if (error == "access_denied")
                tip = L.T("Die Anmeldung wurde abgebrochen oder die Berechtigung nicht erteilt.");
            else if (error == "consent_required" || first.Contains("AADSTS65001") || first.Contains("AADSTS90094"))
                tip = L.T("Die App muss im Unternehmen erst von einem Administrator freigegeben werden.");
            else if (error == "invalid_client" || error == "unauthorized_client" || first.Contains("AADSTS700016"))
                tip = L.T("Die App-ID ist ungültig oder für diesen Kontotyp nicht freigegeben.");
            else if (error == "network")
                tip = L.T("Keine Verbindung zum Anmeldedienst.");
            string detail = string.IsNullOrEmpty(first) ? error : first;
            return tip == null ? detail : tip + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")");
        }
    }

    /// <summary>
    /// Ablage des Aktualisierungs-Tokens je Anbieter: DPAPI-verschlüsselt (aktuelles Windows-Konto) im Datenordner.
    /// Nicht in der Anmeldeinformationsverwaltung, weil Microsoft-Tokens deren Größengrenze (2 560 Byte) überschreiten können.
    /// </summary>
    public static class MailTokenStore
    {
        [DataContract]
        public sealed class Entry
        {
            [DataMember] public string Provider;
            [DataMember] public string Account;
            [DataMember] public string RefreshToken;
            [DataMember] public DateTime Saved;
        }

        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("HPC Copy&Sync E-Mail-Anmeldung");

        /// <summary>Nur für Tests: anderer Ordner und Verschlüsselung ohne Windows.</summary>
        internal static string TestDir;
        internal static Func<byte[], byte[]> TestProtect, TestUnprotect;

        public static string PathFor(string provider) =>
            Path.Combine(TestDir ?? AppPaths.Data, "email-token-" + (provider ?? "").ToLowerInvariant() + ".dat");

        public static void Save(string provider, string account, string refreshToken)
        {
            var e = new Entry { Provider = provider, Account = account, RefreshToken = refreshToken, Saved = DateTime.UtcNow };
            byte[] plain;
            using (var ms = new MemoryStream()) { new DataContractJsonSerializer(typeof(Entry)).WriteObject(ms, e); plain = ms.ToArray(); }
            byte[] enc = TestProtect != null ? TestProtect(plain) : ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
            string f = PathFor(provider);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            string tmp = f + ".neu";
            File.WriteAllBytes(tmp, enc);
            if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f);
        }

        public static Entry Load(string provider)
        {
            try
            {
                string f = PathFor(provider);
                if (!File.Exists(f)) return null;
                byte[] enc = File.ReadAllBytes(f);
                byte[] plain = TestUnprotect != null ? TestUnprotect(enc) : ProtectedData.Unprotect(enc, Entropy, DataProtectionScope.CurrentUser);
                using (var ms = new MemoryStream(plain))
                {
                    var e = (Entry)new DataContractJsonSerializer(typeof(Entry)).ReadObject(ms);
                    return e != null && e.Provider == provider ? e : null;
                }
            }
            catch (Exception dx) { Diag.Ignored(dx, "Token lesen (anderes Windows-Konto?)"); return null; }
        }

        public static void Delete(string provider)
        {
            try { string f = PathFor(provider); if (File.Exists(f)) File.Delete(f); }
            catch (Exception dx) { Diag.Ignored(dx); }
        }
    }
}
