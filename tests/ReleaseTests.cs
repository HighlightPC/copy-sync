using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace RobocopyUI.Tests
{
    /// <summary>Was vor jedem Release stimmen muss: dieselbe Versionsnummer überall.</summary>
    public static class ReleaseTests
    {
        /// <summary>Wurzel des Repos (dort liegt src/RobocopyUI.csproj) – gesucht ab dem Ordner der Tests.</summary>
        internal static string Root
        {
            get
            {
                var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                while (d != null && !File.Exists(Path.Combine(d.FullName, "src", "RobocopyUI.csproj"))) d = d.Parent;
                if (d == null) throw new TestFailure("Repo-Ordner nicht gefunden");
                return d.FullName;
            }
        }

        private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root }.Concat(parts).ToArray()));

        private static string Find(string text, string pattern, string file)
        {
            var m = Regex.Match(text, pattern);
            if (!m.Success) throw new TestFailure($"Versionsnummer nicht gefunden in {file}");
            return m.Groups[1].Value;
        }

        internal static string Version => Find(Read("src", "RobocopyUI.csproj"), @"<Version>([^<]+)</Version>", "src/RobocopyUI.csproj");

        [Test]
        public static void Versionsnummer_ist_ueberall_gleich()
        {
            string v = Version;
            Assert.Equal(v, Find(Read("setup", "Setup.csproj"), @"<Version>([^<]+)</Version>", "setup"), "setup/Setup.csproj");
            Assert.Equal(v, Find(Read("setup", "SetupEngine.cs"), @"string Version = ""([^""]+)""", "SetupEngine"), "setup/SetupEngine.cs Version");
            Assert.Equal(v, Find(Read("setup", "SetupEngine.cs"), @"string FullVersion = ""([^""]+)""", "SetupEngine"), "setup/SetupEngine.cs FullVersion");
            Assert.Equal(v, Find(Read("src", "MainForm.cs"), @"AppVer = ""([^""]+)""", "MainForm"), "src/MainForm.cs AppVer");
            Assert.Equal(v, Find(Read("src", "Sprachen", "en.lang.json"), @"""Version"":\s*""([^""]+)""", "en.lang.json"), "src/Sprachen/en.lang.json");
            Assert.Equal(v, Find(Read("docs", "de", "Hilfe.md"), @"HPC-CopySync-Setup-([\d.]+)\.exe", "Hilfe.md"), "docs/de/Hilfe.md");
            Assert.Equal(v, Find(Read("docs", "en", "Help.md"), @"HPC-CopySync-Setup-([\d.]+)\.exe", "Help.md"), "docs/en/Help.md");
        }

        [Test]
        public static void Changelog_beschreibt_die_aktuelle_Version()
        {
            Assert.True(Read("CHANGELOG.md").Contains("\n## " + Version + "\n") || Read("CHANGELOG.md").Contains("\n## " + Version + "\r\n"),
                        "CHANGELOG.md braucht einen Abschnitt „## " + Version + "“");
        }
    }
}
