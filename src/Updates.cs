using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace RobocopyUI
{
    // =========================================================================
    //  Hinweis auf neue Versionen: fragt höchstens einmal pro Woche bei GitHub nach der neuesten Veröffentlichung.
    //  Übertragen wird nur die Anfrage selbst (mit der Programmversion als Kennung) – keine Einstellungen, Pfade oder Kennungen.
    //  Es wird nichts heruntergeladen oder installiert; das Programm bietet nur an, die Download-Seite zu öffnen.
    // =========================================================================
    public sealed class ReleaseInfo
    {
        public string Version;      // „2.0.2“ (ohne „v“)
        public string Url;          // Seite der Veröffentlichung
    }

    public static class UpdateCheck
    {
        public const string Api = "https://api.github.com/repos/HighlightPC/copy-sync/releases/latest";
        public const string Page = "https://github.com/HighlightPC/copy-sync/releases/latest";
        public static readonly TimeSpan Interval = TimeSpan.FromDays(7);

        /// <summary>Ist die automatische Prüfung wieder fällig? lastTicks = Zeitpunkt der letzten Prüfung (UTC-Ticks, 0 = nie).</summary>
        public static bool Due(long lastTicks, DateTime nowUtc) =>
            lastTicks <= 0 || lastTicks > nowUtc.Ticks || nowUtc - new DateTime(lastTicks, DateTimeKind.Utc) >= Interval;

        /// <summary>„v2.0.10“ / „2.0.10“ → Version; null, wenn es keine reine Versionsnummer ist (z. B. „v2.1.0-beta“).</summary>
        public static Version ParseVersion(string tag)
        {
            string t = (tag ?? "").Trim();
            if (t.StartsWith("v", StringComparison.OrdinalIgnoreCase)) t = t.Substring(1);
            return System.Version.TryParse(t, out var v) && v.Major >= 0 ? v : null;
        }

        /// <summary>Ist latest neuer als current? Unlesbare Angaben gelten nie als neuer.</summary>
        public static bool IsNewer(string latest, string current)
        {
            var l = ParseVersion(latest); var c = ParseVersion(current);
            if (l == null || c == null) return false;
            return Normalize(l) > Normalize(c);
        }

        private static Version Normalize(Version v) => new Version(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build), Math.Max(0, v.Revision));

        /// <summary>Antwort von GitHub auswerten; Entwürfe und Vorabversionen zählen nicht.</summary>
        public static ReleaseInfo Parse(string json)
        {
            if (!(MiniJson.Parse(json ?? "") is Dictionary<string, object> o)) return null;
            string Get(string k) => o.TryGetValue(k, out var v) ? v as string : null;
            if (Get("draft") == "true" || Get("prerelease") == "true") return null;
            var ver = ParseVersion(Get("tag_name"));
            if (ver == null) return null;
            string url = Get("html_url");
            if (string.IsNullOrEmpty(url) || !url.StartsWith("https://github.com/HighlightPC/", StringComparison.OrdinalIgnoreCase)) url = Page;
            return new ReleaseInfo { Version = ver.ToString(), Url = url };
        }

        /// <summary>Neueste Veröffentlichung abfragen. Wirft bei Netzwerkfehlern (Aufrufer zeigt oder protokolliert sie).</summary>
        public static Task<ReleaseInfo> FetchAsync(string appVersion, int timeoutMs = 10000) => Task.Run(() =>
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch (Exception dx) { Diag.Ignored(dx); }
            var req = (HttpWebRequest)WebRequest.Create(Api);
            req.UserAgent = "HPC-CopySync/" + appVersion;            // GitHub verlangt eine Kennung
            req.Accept = "application/vnd.github+json";
            req.Timeout = timeoutMs; req.ReadWriteTimeout = timeoutMs;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var st = resp.GetResponseStream())
            using (var rd = new StreamReader(st, Encoding.UTF8))
            {
                var buf = new char[256 * 1024];                       // Antwort ist wenige KB groß – mehr wird nicht gelesen
                int n = rd.ReadBlock(buf, 0, buf.Length);
                return Parse(new string(buf, 0, n));
            }
        });
    }
}
