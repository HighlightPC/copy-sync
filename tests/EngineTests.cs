using System.Linq;

namespace RobocopyUI.Tests
{
    /// <summary>Auswertung der robocopy-Ausgabe: Größen, Zusammenfassung, Live-Fortschritt.</summary>
    public static class EngineTests
    {
        // ---------------------------------------------------------------- Größen

        [Test]
        public static void ParseSize_versteht_Zahlen_Einheiten_und_Tausenderpunkte()
        {
            Assert.Equal(0L, RoboSummary.ParseSize(""));
            Assert.Equal(0L, RoboSummary.ParseSize(null));
            Assert.Equal(12345L, RoboSummary.ParseSize("12345"));
            Assert.Equal(1234L, RoboSummary.ParseSize("1.234"), "Tausenderpunkt (deutsch)");
            Assert.Equal(1234L, RoboSummary.ParseSize("1,234"), "Tausenderkomma (englisch)");
            Assert.Equal(1024L, RoboSummary.ParseSize("1 k"));
            Assert.Equal((long)(4.2 * 1024 * 1024), RoboSummary.ParseSize("4.2 m"));
            Assert.Equal((long)(4.2 * 1024 * 1024), RoboSummary.ParseSize("4,2 m"), "Dezimalkomma");
            Assert.Equal((long)(1.5 * 1024 * 1024 * 1024), RoboSummary.ParseSize("1.5 g"));
            Assert.Equal(2L * 1024 * 1024 * 1024 * 1024, RoboSummary.ParseSize("2 t"));
            Assert.Equal(1024L * 1024, RoboSummary.ParseSize("1 M"), "Großbuchstabe");
        }

        // ---------------------------------------------------------------- Zusammenfassung

        [Test]
        public static void Zusammenfassung_englisch_mit_BYTES()
        {
            var s = RoboSummary.Parse(RoboOutput.Lines(RoboOutput.HeaderEn + RoboOutput.SummaryEn));
            Assert.True(s.Valid);
            Assert.Equal(3L, s.FilesTotal);
            Assert.Equal(3L, s.FilesCopied);
            Assert.Equal(0L, s.FilesSkipped);
            Assert.Equal(1L, s.FilesExtra);
            Assert.Equal(4500L, s.BytesCopied);
            Assert.Equal(0L, s.DirsFailed);
        }

        [Test]
        public static void Zusammenfassung_deutsch_mit_Einheiten()
        {
            var s = RoboSummary.Parse(RoboOutput.Lines(RoboOutput.SummaryDe));
            Assert.True(s.Valid);
            Assert.Equal(1204L, s.FilesTotal);
            Assert.Equal(200L, s.FilesCopied);
            Assert.Equal(1004L, s.FilesSkipped);
            Assert.Equal(2L, s.FilesFailed);
            Assert.Equal(5L, s.FilesExtra);
            Assert.Equal((long)(200.5 * 1024 * 1024), s.BytesCopied);
        }

        [Test]
        public static void Zusammenfassung_nur_der_letzte_Block_zaehlt()
        {
            // z. B. Analyse und Kopierlauf in einer Ausgabe: der zweite Block gilt
            string first = RoboOutput.SummaryDe;
            var s = RoboSummary.Parse(RoboOutput.Lines(first + RoboOutput.SummaryEn));
            Assert.Equal(3L, s.FilesTotal);
            Assert.Equal(4500L, s.BytesCopied);
        }

        [Test]
        public static void Zusammenfassung_fehlt_ist_ungueltig()
        {
            var s = RoboSummary.Parse(RoboOutput.Lines(RoboOutput.HeaderEn + RoboOutput.CopySingleThread));
            Assert.False(s.Valid);
            Assert.Equal(0L, s.FilesCopied);
        }

        [Test]
        public static void Datei_und_Ordnerzeilen_sind_keine_Zusammenfassung()
        {
            foreach (var line in RoboOutput.Lines(RoboOutput.CopySingleThread + RoboOutput.CopyMultiThread))
                Assert.False(RoboSummary.TryParseRow(line, out _), "keine Zusammenfassung: " + line);
            Assert.False(RoboSummary.TryParseRow("   Zeiten:   0:01:02   0:00:40                       0:00:00   0:00:22", out _), "Zeitzeile");
            Assert.True(RoboSummary.TryParseRow("   Files :         3         3         0         0         0         1", out var v));
            Assert.Equal(1L, v[5]);
        }

        // ---------------------------------------------------------------- Live-Fortschritt

        private static RunTracker Feed(string text, bool linesBeforeCopy, long totalFiles = 3, long totalBytes = 4500)
        {
            var t = new RunTracker(@"C:\Quelle", totalFiles, totalBytes) { LinesBeforeCopy = linesBeforeCopy };
            foreach (var l in RoboOutput.Lines(text)) t.Feed(l);
            return t;
        }

        [Test]
        public static void Fortschritt_ohne_MT_zaehlt_Dateien_und_Bytes()
        {
            var t = Feed(RoboOutput.CopySingleThread, true);
            var (files, bytes, extras, errors) = t.Snapshot();
            Assert.Equal(3L, files);
            Assert.Equal(4500L, bytes, "letzte Datei bei 100 %");
            Assert.Equal(0L, extras);
            Assert.Equal(0L, errors);
            var rel = t.CopiedSnapshot().Select(c => c.Rel).ToList();
            Assert.Contains("a.txt", rel);
            Assert.Contains("Sub" + Robo.Sep + "c.txt", rel, "Unterordner aus der Ordnerzeile");
        }

        [Test]
        public static void Fortschritt_ohne_MT_rechnet_innerhalb_der_Datei()
        {
            // b.bin (3000 Bytes) ist bei 50 %: 1000 (a.txt) + 1500
            var t = Feed("\t    New File  \t\t    1000\ta.txt\n100%  \n\t    New File  \t\t    3000\tb.bin\n  0%  \n 50%  \n", true);
            Assert.Equal(2500L, t.Snapshot().bytes);
        }

        [Test]
        public static void Fortschritt_ohne_MT_und_ohne_Prozentzeilen_zaehlt_laufende_Datei_nicht()
        {
            // /NP: keine Prozentzeilen – die gerade genannte Datei gilt als noch nicht kopiert
            var t = Feed("\t    New File  \t\t    1000\ta.txt\n\t    New File  \t\t    3000\tb.bin\n", true);
            Assert.Equal(1000L, t.Snapshot().bytes);
        }

        [Test]
        public static void Fortschritt_mit_MT_zaehlt_fertige_Dateien_und_Extras()
        {
            var t = Feed(RoboOutput.CopyMultiThread, false);
            var (files, bytes, extras, _) = t.Snapshot();
            Assert.Equal(2L, files);
            Assert.Equal(1500L, bytes);
            Assert.Equal(1L, extras, "*EXTRA File");
            Assert.DoesNotContain("alt.txt", t.CopiedSnapshot().Select(c => c.Rel), "Extras sind keine kopierten Dateien");
        }

        [Test]
        public static void Fortschritt_zaehlt_Fehlerzeilen()
        {
            var t = Feed("2026/12/11 07:00:01 ERROR 5 (0x00000005) Copying File C:\\Quelle\\x.txt\nAccess is denied.\n" +
                         "2026/12/11 07:00:02 FEHLER 32 (0x00000020) Datei wird kopiert C:\\Quelle\\y.txt\n", false);
            Assert.Equal(2L, t.Snapshot().errors);
            Assert.Equal(2, t.Errors.Count);
        }

        [Test]
        public static void Prozentzeilen_werden_erkannt()
        {
            Assert.True(RunTracker.IsProgressLine("  0%  "));
            Assert.True(RunTracker.IsProgressLine(" 12.5%"));
            Assert.True(RunTracker.IsProgressLine("100%"));
            Assert.True(RunTracker.IsProgressLine("  7,5%  "), "Dezimalkomma");
            Assert.False(RunTracker.IsProgressLine("50% fertig"));
            Assert.False(RunTracker.IsProgressLine(null));
        }

        [Test]
        public static void Pretty_macht_Dateizeilen_kompakt()
        {
            Assert.Equal("  New File             1000  a.txt", RunTracker.Pretty("\t    New File  \t\t    1000\ta.txt"));
            Assert.Equal("ohne Tab", RunTracker.Pretty("ohne Tab"));
        }

        // ---------------------------------------------------------------- Formatierung, Exitcodes

        [Test]
        public static void Fmt_Bytes_und_Dauer()
        {
            Assert.Equal((999).ToString("N0") + " B", Fmt.Bytes(999));
            Assert.Equal((1.0).ToString("N1") + " KB", Fmt.Bytes(1024));
            Assert.Equal((1.5).ToString("N1") + " GB", Fmt.Bytes(1536L * 1024 * 1024));
            Assert.Equal("1:05 min", Fmt.Duration(System.TimeSpan.FromSeconds(65)));
            Assert.Equal("2:00:05 h", Fmt.Duration(System.TimeSpan.FromSeconds(7205)));
        }

        [Test]
        public static void Exitcode_fuer_Windows()
        {
            Assert.Equal(16, CliOptions.ExitCodeFor(-1, false, 0), "abgebrochen vor dem Start");
            Assert.Equal(1, CliOptions.ExitCodeFor(1, false, 0));
            Assert.Equal(8, CliOptions.ExitCodeFor(1, true, 0), "angehalten");
            Assert.Equal(8, CliOptions.ExitCodeFor(3, false, 2), "Prüfung mit Abweichungen");
            Assert.Equal(9, CliOptions.ExitCodeFor(9, false, 0), "robocopy-Fehler bleibt");
        }

        [Test]
        public static void Exitcode_Text_von_robocopy()
        {
            Assert.True(Robo.ExitCodeText(0).StartsWith("Keine Änderungen"));
            Assert.True(Robo.ExitCodeText(16).StartsWith("Schwerer Fehler"));
            Assert.True(Robo.ExitCodeText(9).Contains("Dateien wurden kopiert") && Robo.ExitCodeText(9).Contains("NICHT kopiert"));
        }
    }
}
