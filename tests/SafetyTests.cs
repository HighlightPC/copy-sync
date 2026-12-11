using System;
using System.Collections.Generic;
using System.Linq;

namespace RobocopyUI.Tests
{
    /// <summary>Alles, was über Löschen entscheidet: Löschbremse, Abgleich in beide Richtungen, robocopy-Schalter.</summary>
    public static class SafetyTests
    {
        private static Settings Defaults(string mode = "Copy")
        {
            var s = new Settings();
            s.SetDefaults();
            s.Source = @"C:\Quelle"; s.Destination = @"D:\Ziel"; s.Mode = mode;
            return s;
        }

        // ---------------------------------------------------------------- Löschbremse

        [Test]
        public static void Loeschbremse_greift_bei_leerer_Quelle()
        {
            var g = DeleteGuard.Check(deletes: 3, basis: 3, sourceFiles: 0, limit: 50);
            Assert.True(g.Hit && g.SourceEmpty, "leere Quelle, auch bei wenigen Dateien");
        }

        [Test]
        public static void Loeschbremse_greift_ab_Schwelle_und_Mindestanzahl()
        {
            Assert.True(DeleteGuard.Check(50, 100, 100, 50).Hit, "genau 50 %");
            Assert.False(DeleteGuard.Check(49, 100, 100, 50).Hit, "knapp darunter");
            Assert.False(DeleteGuard.Check(9, 10, 10, 50).Hit, "unter 10 Dateien kein Alarm");
            Assert.True(DeleteGuard.Check(10, 10, 10, 50).Hit, "ab 10 Dateien");
            Assert.False(DeleteGuard.Check(0, 100, 0, 50).Hit, "nichts zu löschen");
        }

        [Test]
        public static void Loeschbremse_ungueltige_Schwelle_wird_50()
        {
            Assert.Equal(50, DeleteGuard.Check(10, 100, 100, 0).Limit);
            Assert.Equal(50, DeleteGuard.Check(10, 100, 100, 101).Limit);
        }

        [Test]
        public static void Loeschbremse_aus_der_Zusammenfassung()
        {
            // 3 Dateien in der Quelle, 1 Extra: 25 % – unter 10 Dateien kein Alarm
            var sum = RoboSummary.Parse(RoboOutput.Lines(RoboOutput.SummaryEn));
            var g = DeleteGuard.Check(sum, 20);
            Assert.False(g.Hit);
            Assert.Equal(1L, g.Deletes);
            Assert.False(DeleteGuard.Check((RoboSummary)null, 50).Hit, "ohne Analyse kein Alarm");
        }

        [Test]
        public static void Loeschbremse_Text()
        {
            var g = DeleteGuard.Check(30, 60, 60, 50);
            Assert.True(DeleteGuard.Describe(g, false).StartsWith("Im Ziel würden"));
            Assert.True(DeleteGuard.Describe(g, true).StartsWith("In der Quelle würden"));
            Assert.True(DeleteGuard.Describe(DeleteGuard.Check(1, 1, 0, 50), false).Contains("Die Quelle enthält keine Dateien"));
        }

        // ---------------------------------------------------------------- Abgleich in beide Richtungen

        private static SyncScan Scan(params (string rel, long size, int sec)[] files)
        {
            var sc = new SyncScan();
            foreach (var f in files) sc.Files[f.rel] = new SyncEntry { Size = f.size, Ticks = new DateTime(2026, 12, 1, 12, 0, f.sec, DateTimeKind.Utc).Ticks };
            return sc;
        }

        [Test]
        public static void Abgleich_gleich_mit_Toleranz_und_Sommerzeit()
        {
            var a = new SyncEntry { Size = 10, Ticks = new DateTime(2026, 12, 1, 12, 0, 0).Ticks };
            Assert.True(SyncState.Same(a, new SyncEntry { Size = 10, Ticks = a.Ticks + 2 * TimeSpan.TicksPerSecond }, false), "2 s Toleranz");
            Assert.False(SyncState.Same(a, new SyncEntry { Size = 10, Ticks = a.Ticks + 3 * TimeSpan.TicksPerSecond }, false));
            Assert.False(SyncState.Same(a, new SyncEntry { Size = 11, Ticks = a.Ticks }, false), "andere Größe");
            var hour = new SyncEntry { Size = 10, Ticks = a.Ticks + TimeSpan.TicksPerHour };
            Assert.False(SyncState.Same(a, hour, false));
            Assert.True(SyncState.Same(a, hour, true), "/DST: eine Stunde");
        }

        [Test]
        public static void Abgleich_erster_Lauf_loescht_nichts()
        {
            var plan = SyncState.Plan(null, Scan(("a", 1, 0)), Scan(), false);
            Assert.Equal(0, plan.Deletes.Count);
        }

        [Test]
        public static void Abgleich_uebertraegt_Loeschung_unveraenderter_Dateien()
        {
            var state = Scan(("a.txt", 1, 0), ("b.txt", 2, 0), ("c.txt", 3, 0));
            var a = Scan(("a.txt", 1, 0), ("c.txt", 3, 0));           // b.txt in der Quelle gelöscht
            var b = Scan(("b.txt", 2, 0), ("c.txt", 3, 0));           // a.txt im Ziel gelöscht
            var plan = SyncState.Plan(state, a, b, false);
            Assert.Equal(2, plan.Deletes.Count);
            var inSource = plan.Deletes.Single(d => d.InSource);
            var inDest = plan.Deletes.Single(d => !d.InSource);
            Assert.Equal("a.txt", inSource.Rel, "im Ziel gelöscht → in der Quelle löschen");
            Assert.Equal("b.txt", inDest.Rel, "in der Quelle gelöscht → im Ziel löschen");
            Assert.Equal(0, plan.Conflicts.Count);
        }

        [Test]
        public static void Abgleich_geaenderte_Datei_bleibt_erhalten()
        {
            var state = Scan(("a.txt", 1, 0));
            var a = Scan();                                            // in der Quelle gelöscht …
            var b = Scan(("a.txt", 5, 30));                            // … im Ziel aber geändert
            var plan = SyncState.Plan(state, a, b, false);
            Assert.Equal(0, plan.Deletes.Count, "nichts löschen");
            Assert.Contains("a.txt", plan.Conflicts);
        }

        [Test]
        public static void Abgleich_Ordner_und_gemerkter_Stand()
        {
            var state = new SyncScan(); state.Dirs.Add("Alt"); state.Dirs.Add("Bleibt");
            var a = new SyncScan(); a.Dirs.Add("Alt"); a.Dirs.Add("Bleibt");
            var b = new SyncScan(); b.Dirs.Add("Bleibt");
            var plan = SyncState.Plan(state, a, b, false);
            Assert.Contains("Alt", plan.EmptyDirsSource, "im Ziel gelöschter Ordner wird in der Quelle entfernt, wenn leer");
            Assert.Equal(0, plan.EmptyDirsDest.Count);

            var common = SyncState.Common(Scan(("x", 1, 0), ("y", 2, 0)), Scan(("x", 1, 1), ("y", 3, 0)), false);
            Assert.True(common.Files.ContainsKey("x"));
            Assert.False(common.Files.ContainsKey("y"), "nur was auf beiden Seiten gleich ist");
        }

        [Test]
        public static void Abgleich_Namen_ohne_Gross_und_Kleinschreibung()
        {
            var state = Scan(("Foto.JPG", 1, 0));
            var plan = SyncState.Plan(state, Scan(("foto.jpg", 1, 0)), Scan(("FOTO.jpg", 1, 0)), false);
            Assert.Equal(0, plan.Deletes.Count, "Windows: gleiche Datei");
        }

        // ---------------------------------------------------------------- robocopy-Schalter

        [Test]
        public static void Schalter_je_Modus()
        {
            var copy = Robo.BuildArgs(Defaults("Copy"), false);
            Assert.Equal(@"C:\Quelle", copy[0]);
            Assert.Equal(@"D:\Ziel", copy[1]);
            Assert.Contains("/E", copy);
            Assert.Contains("/DCOPY:DAT", copy);
            Assert.Contains("/MT:8", copy);
            Assert.Contains("/R:3", copy);
            Assert.DoesNotContain("/MIR", copy);
            Assert.DoesNotContain("/L", copy);

            var mirror = Robo.BuildArgs(Defaults("Mirror"), true);
            Assert.Contains("/MIR", mirror);
            Assert.Contains("/L", mirror, "Testlauf");
            Assert.DoesNotContain("/E", mirror, "/MIR enthält /E");

            Assert.Contains("/MOVE", Robo.BuildArgs(Defaults("Move"), false));
            var two = Robo.BuildArgs(Defaults("TwoWay"), false);
            Assert.Contains("/XO", two, "Abgleichen: nur Neueres überschreibt");
            Assert.DoesNotContain("/MIR", two);
        }

        [Test]
        public static void Versionsordner_wird_nie_geloescht()
        {
            var s = Defaults("Mirror"); s.Versioning = true;
            var a = Robo.BuildArgs(s, false);
            int xd = a.IndexOf("/XD");
            Assert.True(xd > 0, "/XD vorhanden");
            Assert.Contains(s.VersionRoot(), a.Skip(xd + 1));
        }

        [Test]
        public static void Loeschende_Schalter_unter_weiteren_Parametern_werden_erkannt()
        {
            var s = Defaults("Copy");
            Assert.False(Robo.PurgesDestination(s));
            s.ExtraArgs = "/purge";
            Assert.True(Robo.PurgesDestination(s), "/PURGE klein geschrieben");
            s.ExtraArgs = "/MOV";
            Assert.True(Robo.DeletesSource(s));
            Assert.True(Robo.PurgesDestination(Defaults("Mirror")));
            Assert.True(Robo.DeletesSource(Defaults("Move")));
        }

        [Test]
        public static void Analyse_ohne_Protokoll_und_Bremse()
        {
            var s = Defaults("Copy");
            s.LogFile = @"C:\log.txt"; s.RunHours = "2200-0600"; s.Ipg = 50;
            var a = Robo.BuildScanArgs(s);
            Assert.Contains("/L", a);
            Assert.Contains("/BYTES", a, "exakte Bytes statt „1,5 g“");
            Assert.False(a.Any(x => x.StartsWith("/UNILOG") || x.StartsWith("/RH:") || x.StartsWith("/IPG:")), "Analyse ohne Protokoll, Zeitfenster, Bremse");
            Assert.Contains("/MT:8", a, "gebremst: Analyse trotzdem schnell");
        }

        [Test]
        public static void Pfade_und_Anfuehrungszeichen()
        {
            Assert.Equal(@"D:\", Robo.NormalizePath("D:"));
            Assert.Equal(@"D:\", Robo.NormalizePath(@"""D:\"""));
            Assert.Equal(@"C:\A B", Robo.NormalizePath(@" ""C:\A B\"" "));
            Assert.True(Robo.IsRootPath(@"D:\"));
            Assert.True(Robo.IsRootPath(@"\\nas\share"));
            Assert.False(Robo.IsRootPath(@"\\nas\share\ordner"));
            Assert.Equal("\"C:\\A B\"", Robo.Quote(@"C:\A B"));
            Assert.Equal("/MT:8", Robo.Quote("/MT:8"));
        }

        [Test]
        public static void Befehl_einlesen_und_wieder_ausgeben()
        {
            var notes = new List<string>();
            var b = new Settings(); b.SetDefaults();
            var s = CommandParser.Parse(@"robocopy ""C:\Meine Fotos"" \\nas\backup\fotos *.jpg /MIR /MT:16 /R:2 /W:10 /DCOPY:DAT /XF *.tmp /XD Cache", b, notes);
            Assert.Equal(@"C:\Meine Fotos", s.Source);
            Assert.Equal(@"\\nas\backup\fotos", s.Destination);
            Assert.Equal("Mirror", s.Mode);
            Assert.Equal(16, s.Threads);
            Assert.Equal(2, s.Retries);
            Assert.Equal(10, s.Wait);
            Assert.Equal("*.jpg", s.FileFilter);
            Assert.True(s.DirTimes);
            var again = Robo.BuildArgs(s, false);
            Assert.Contains("/MIR", again);
            Assert.Contains("*.jpg", again);
            Assert.Contains("/MT:16", again);
            Assert.Contains("*.tmp", again);
            Assert.Contains("Cache", again);
            Assert.Throws<FormatException>(() => CommandParser.Parse("robocopy /MIR", b, notes));
        }

        [Test]
        public static void Befehl_Windows_Regeln_fuer_Anfuehrungszeichen()
        {
            var a = CommandParser.SplitArgs(@"robocopy ""C:\A B\\"" D:\Z /XF ""x y.txt""");
            Assert.Equal(5, a.Count);
            Assert.Equal(@"C:\A B\", a[1]);
            Assert.Equal("x y.txt", a[4]);
        }
    }
}
