namespace RobocopyUI.Tests
{
    /// <summary>Befehlszeile des Programms und Farben der Ausgabe.</summary>
    public static class CliTests
    {
        [Test]
        public static void Befehlszeile_Profil_und_Schalter()
        {
            var o = CliOptions.Parse(new[] { "Fotos.json", "/start", "/beenden", "/minimiert", "/protokoll:C:\\Logs\\f.log" });
            Assert.Equal(1, o.Profiles.Count);
            Assert.True(o.Start && o.Exit && o.Minimized);
            Assert.Equal(@"C:\Logs\f.log", o.LogFile);
            Assert.Equal(0, o.Errors.Count);
            Assert.True(o.Any);
        }

        [Test]
        public static void Befehlszeile_Testlauf_startet_und_englische_Schalter()
        {
            var o = CliOptions.Parse(new[] { "-dryrun", "/exit", "/watch" });
            Assert.True(o.DryRun && o.Start && o.Exit && o.Watch);
        }

        [Test]
        public static void Befehlszeile_Quelle_und_Ziel()
        {
            var o = CliOptions.Parse(new[] { "/quelle:D:", "/ziel", "E:\\Backup" });
            Assert.Equal(@"D:\", o.Source, "Laufwerk aus dem Explorer");
            Assert.Equal(@"E:\Backup", o.Dest);
        }

        [Test]
        public static void Befehlszeile_Fehler_werden_gemeldet()
        {
            var o = CliOptions.Parse(new[] { "/gibtsnicht", "/protokoll:", "/aufgabe" });
            Assert.Equal(3, o.Errors.Count);
            Assert.False(CliOptions.Parse(new string[0]).Any);
            Assert.True(CliOptions.Parse(new[] { "/?" }).Help);
        }

        [Test]
        public static void Ausgabe_Farben()
        {
            var c = new OutputClassifier();
            Assert.Equal(LineKind.Error, c.Classify("2026/12/11 07:00:01 ERROR 5 (0x00000005) Copying File C:\\x"));
            Assert.Equal(LineKind.Error, c.Classify("Access is denied."), "Folgezeile eines Fehlers");
            Assert.Equal(LineKind.Warn, c.Classify("Waiting 5 seconds... Retrying..."));
            Assert.Equal(LineKind.Delete, c.Classify("\t*EXTRA File  \t\t     700\talt.txt"));
            Assert.Equal(LineKind.File, c.Classify("\t    New File  \t\t    1000\ta.txt"));
            Assert.Equal(LineKind.Ok, c.Classify(">>> Robocopy beendet – Exitcode 1: Dateien wurden kopiert."));
            Assert.Equal(LineKind.Error, c.Classify(">>> Robocopy beendet – Exitcode 8: einige Dateien konnten NICHT kopiert werden."));
            Assert.Equal(LineKind.Error, c.Classify("   Files :         3         2         0         0         1         0"), "FEHLER-Spalte > 0");
            Assert.Equal(LineKind.Normal, c.Classify("   Files :         3         3         0         0         0         0"));
        }
    }
}
