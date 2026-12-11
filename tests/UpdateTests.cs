using System;

namespace RobocopyUI.Tests
{
    /// <summary>Hinweis auf neue Versionen: Versionsvergleich, Antwort von GitHub, Abstand der Prüfungen.</summary>
    public static class UpdateTests
    {
        [Test]
        public static void Versionen_vergleichen()
        {
            Assert.True(UpdateCheck.IsNewer("v2.0.2", "2.0.1"));
            Assert.True(UpdateCheck.IsNewer("2.1", "2.0.9"), "2.1 = 2.1.0");
            Assert.True(UpdateCheck.IsNewer("v2.0.10", "2.0.9"), "zweistellig, nicht als Text vergleichen");
            Assert.False(UpdateCheck.IsNewer("v2.0.1", "2.0.1"), "gleich");
            Assert.False(UpdateCheck.IsNewer("2.0.1.0", "2.0.1"), "gleich mit vierter Stelle");
            Assert.False(UpdateCheck.IsNewer("v2.0.0", "2.0.1"), "älter");
            Assert.False(UpdateCheck.IsNewer("v2.1.0-beta", "2.0.1"), "Vorabversion zählt nicht");
            Assert.False(UpdateCheck.IsNewer("", "2.0.1"));
            Assert.False(UpdateCheck.IsNewer(null, "2.0.1"));
        }

        [Test]
        public static void Antwort_von_GitHub_auswerten()
        {
            string json = @"{""url"":""https://api.github.com/x"",""html_url"":""https://github.com/HighlightPC/copy-sync/releases/tag/v2.0.2"",
                ""tag_name"":""v2.0.2"",""name"":""HPC Copy&Sync 2.0.2"",""draft"":false,""prerelease"":false,""assets"":[{""name"":""a.exe"",""size"":123}],""body"":""Text \""mit\"" Zeichen\n""}";
            var r = UpdateCheck.Parse(json);
            Assert.True(r != null);
            Assert.Equal("2.0.2", r.Version);
            Assert.Equal("https://github.com/HighlightPC/copy-sync/releases/tag/v2.0.2", r.Url);
        }

        [Test]
        public static void Entwurf_Vorabversion_und_fremde_Links()
        {
            Assert.True(UpdateCheck.Parse(@"{""tag_name"":""v3.0.0"",""draft"":true}") == null, "Entwurf");
            Assert.True(UpdateCheck.Parse(@"{""tag_name"":""v3.0.0"",""prerelease"":true}") == null, "Vorabversion");
            Assert.True(UpdateCheck.Parse(@"{""tag_name"":""neu""}") == null, "keine Versionsnummer");
            Assert.Equal(UpdateCheck.Page, UpdateCheck.Parse(@"{""tag_name"":""v3.0.0"",""html_url"":""https://example.com/boese.exe""}").Url,
                         "nur Links auf das eigene Repo öffnen");
            Assert.True(UpdateCheck.Parse("<html>") == null, "keine JSON-Antwort (z. B. Anmeldeseite eines Proxys)");
        }

        [Test]
        public static void Pruefung_hoechstens_einmal_pro_Woche()
        {
            var now = new DateTime(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc);
            Assert.True(UpdateCheck.Due(0, now), "noch nie geprüft");
            Assert.False(UpdateCheck.Due(now.AddDays(-6).Ticks, now));
            Assert.True(UpdateCheck.Due(now.AddDays(-7).Ticks, now));
            Assert.True(UpdateCheck.Due(now.AddDays(30).Ticks, now), "Uhr verstellt: Zeitpunkt in der Zukunft");
        }
    
        [Test]
        public static void Abfrage_bei_GitHub_nur_mit_Netz()
        {
            // Nur mit HPC_COPYSYNC_NET_TESTS=1 – die normalen Tests brauchen kein Internet
            if (Environment.GetEnvironmentVariable("HPC_COPYSYNC_NET_TESTS") != "1") return;
            var r = UpdateCheck.FetchAsync("test").GetAwaiter().GetResult();
            Assert.True(r != null, "Antwort auswertbar");
            Assert.True(UpdateCheck.ParseVersion(r.Version) != null);
            Console.WriteLine("          neueste Version: " + r.Version + "  " + r.Url);
        }
    }
}
