using System.Linq;

namespace RobocopyUI.Tests
{
    /// <summary>
    /// Fortschrittsanzeige (Kernmerkmal): geschriebene Bytes des robocopy-Prozesses, Wiederholungen nach Fehlern,
    /// gescheiterte Dateien und Zwischenstände der Analyse.
    /// </summary>
    public static class ProgressTests
    {
        private static RunTracker Tracker(bool linesBeforeCopy, long totalBytes = 10_000)
            => new RunTracker(@"C:\Quelle", 3, totalBytes) { LinesBeforeCopy = linesBeforeCopy };

        private static void Feed(RunTracker t, string text) { foreach (var l in RoboOutput.Lines(text)) t.Feed(l); }

        [Test]
        public static void Geschriebene_Bytes_zeigen_Fortschritt_innerhalb_einer_Datei_mit_MT()
        {
            // Mit /MT nennt robocopy eine Datei erst am Ende – die Schreib-Bytes zeigen trotzdem den Fortschritt
            var t = Tracker(false);
            Assert.Equal(0L, t.Progress(-1, 1), "noch nichts gelesen");
            Assert.Equal(4000L, t.Progress(4000, 1));
            Assert.Equal(8000L, t.Progress(8000, 1));
        }

        [Test]
        public static void Ausgabe_von_robocopy_wird_abgezogen()
        {
            var t = Tracker(false);
            Feed(t, "Zeile mit 18 Zeich");                   // 18 Zeichen + Zeilenende = 20
            Assert.Equal(1000L - 20, t.Progress(1000, 1), "Fenster");
            var u = Tracker(false);
            Feed(u, "Zeile mit 18 Zeich");
            Assert.Equal(1000L - 60, u.Progress(1000, 3), "Fenster und Unicode-Protokoll");
        }

        [Test]
        public static void Anzeige_laeuft_nie_rueckwaerts()
        {
            var t = Tracker(false);
            Assert.Equal(5000L, t.Progress(5000, 0));
            Assert.Equal(5000L, t.Progress(-1, 0), "Prozess beendet: letzter Wert gilt");
            Assert.Equal(5000L, t.Progress(3000, 0), "kleinerer Wert ändert nichts");
        }

        [Test]
        public static void Wiederholung_ohne_MT_zaehlt_den_gescheiterten_Versuch_nicht()
        {
            var t = Tracker(true);
            Feed(t, "\t    New File  \t\t    1000\ta.txt\n100%  \n\t    New File  \t\t    4000\tb.bin\n 50%  \n");
            Assert.Equal(3000L, t.Progress(3000, 0), "a.txt + halbe b.bin");
            // Netzwerkfehler mitten in b.bin: robocopy wartet und beginnt b.bin von vorn
            Feed(t, "2026/12/11 07:00:01 ERROR 64 (0x00000040) Copying File C:\\Quelle\\b.bin\n" +
                    "The specified network name is no longer available.\nWaiting 5 seconds... Retrying...\n");
            Assert.Equal(3000L, t.Progress(3000, 0), "angezeigter Stand bleibt stehen");
            // zweiter Versuch: wieder 2000 Bytes geschrieben → erst 1000 + 2000 = 3000 erreicht
            Feed(t, "  0%  \n 50%  \n");
            Assert.Equal(3000L, t.Progress(5000, 0), "nicht 5000: die ersten 2000 Bytes waren verloren");
            Feed(t, "100%  \n");
            Assert.Equal(5000L, t.Progress(7000, 0), "fertig: 1000 + 4000");
            Assert.Equal(2L, t.Snapshot().files);
            Assert.Equal(0L, t.FailedFiles);
        }

        [Test]
        public static void Wiederholung_mit_MT_ueberholt_nicht()
        {
            var t = Tracker(false);
            Feed(t, "\t    New File  \t\t    1000\tC:\\Quelle\\a.txt\n");
            Assert.Equal(3000L, t.Progress(3000, 0), "a.txt fertig, 2000 Bytes anderer Dateien unterwegs");
            Feed(t, "2026/12/11 07:00:01 ERROR 64 (0x00000040) Copying File C:\\Quelle\\b.bin\n");
            t.Progress(3000, 0);
            // danach schreibt robocopy weiter – die Anzeige wartet, bis der Fortschritt wieder echt ist
            Assert.Equal(3000L, t.Progress(4000, 0));
            Assert.Equal(4000L, t.Progress(6000, 0));
        }

        [Test]
        public static void Gescheiterte_Datei_ohne_MT_wird_nicht_als_kopiert_gezaehlt()
        {
            var t = Tracker(true);
            Feed(t, "\t    New File  \t\t    1000\ta.txt\n100%  \n" +
                    "\t    New File  \t\t    4000\tgesperrt.pst\n  0%  \n" +
                    "2026/12/11 07:00:01 ERROR 32 (0x00000020) Copying File C:\\Quelle\\gesperrt.pst\n" +
                    "The process cannot access the file because it is being used by another process.\n" +
                    "ERROR: RETRY LIMIT EXCEEDED.\n" +
                    "\t    New File  \t\t     500\tc.txt\n100%  \n");
            t.Finish();
            var (files, bytes, _, errors) = t.Snapshot();
            Assert.Equal(2L, files, "a.txt und c.txt");
            Assert.Equal(1500L, bytes);
            Assert.Equal(1L, t.FailedFiles);
            Assert.Equal(1L, errors);
        }

        [Test]
        public static void Letzte_Datei_gescheitert()
        {
            var t = Tracker(true);
            Feed(t, "\t    New File  \t\t    4000\tx.bin\n 10%  \n2026/12/11 07:00:01 FEHLER 32 (0x00000020) Datei wird kopiert C:\\Quelle\\x.bin\n");
            t.Finish();
            Assert.Equal(0L, t.Snapshot().bytes);
            Assert.Equal(0L, t.Snapshot().files);
            Assert.Equal(1L, t.FailedFiles);
        }

        [Test]
        public static void Ohne_Prozentzeilen_bleibt_die_Zaehlung_wie_bisher()
        {
            // /NP: Erfolg nach einer Wiederholung ist nicht erkennbar – die Datei zählt weiter (die Zusammenfassung korrigiert)
            var t = Tracker(true);
            Feed(t, "\t    New File  \t\t    4000\tx.bin\n2026/12/11 07:00:01 ERROR 64 (0x00000040) Copying File C:\\Quelle\\x.bin\n\t    New File  \t\t     500\ty.txt\n");
            t.Finish();
            Assert.Equal(2L, t.Snapshot().files);
            Assert.Equal(0L, t.FailedFiles);
        }

        [Test]
        public static void Fehler_nach_fertiger_Datei_betrifft_sie_nicht()
        {
            // z. B. ein Ordner lässt sich nicht lesen, nachdem a.txt fertig ist
            var t = Tracker(true);
            Feed(t, "\t    New File  \t\t    1000\ta.txt\n100%  \n2026/12/11 07:00:01 ERROR 5 (0x00000005) Scanning Source Directory C:\\Quelle\\Privat\\\n");
            t.Finish();
            Assert.Equal(1L, t.Snapshot().files);
            Assert.Equal(1000L, t.Snapshot().bytes);
            Assert.Equal(0L, t.FailedFiles);
        }

        // ---------------------------------------------------------------- Analyse

        [Test]
        public static void Analyse_zaehlt_Ordner_und_Dateien_aus_den_Ordnerzeilen()
        {
            var sp = new ScanProgress();
            Assert.True(sp.Feed("\t                  12\tC:\\Quelle\\"));
            Assert.True(sp.Feed("\t  New Dir          3\tC:\\Quelle\\Neu\\"));
            Assert.True(sp.Feed("\t  Neues Verz.          5\tC:\\Quelle\\Neu2\\"), "deutsch");
            Assert.True(sp.Feed("\t*EXTRA Dir        -1\tD:\\Ziel\\Alt\\"), "Extra-Ordner: Zeile wird nicht gebraucht …");
            Assert.False(sp.Feed("\t    New File  \t\t    1000\ta.txt"), "Dateizeile");
            Assert.False(sp.Feed("   Files :         3         3         0         0         0         1"), "Zusammenfassung");
            Assert.False(sp.Feed(null));
            var (dirs, files) = sp.Counts;
            Assert.Equal(3L, dirs, "… und zählt nicht mit");
            Assert.Equal(20L, files);
        }

        [Test]
        public static void Analyse_Zusammenfassung_bleibt_auswertbar()
        {
            // Die Analyse gibt jetzt Ordnerzeilen aus (für den Zwischenstand) – die Summen müssen trotzdem stimmen
            var sp = new ScanProgress();
            var kept = RoboOutput.Lines("\t                   2\tC:\\Quelle\\\n\t  New Dir          1\tC:\\Quelle\\Sub\\\n" + RoboOutput.SummaryEn)
                                 .Where(l => !sp.Feed(l)).ToList();
            var s = RoboSummary.Parse(kept);
            Assert.True(s.Valid);
            Assert.Equal(4500L, s.BytesCopied);
            Assert.Equal(2L, sp.Counts.dirs);
            Assert.False(kept.Any(l => l.EndsWith("\\")), "Ordnerzeilen werden nicht gespeichert");
        }

        [Test]
        public static void Analyse_gibt_Ordnerzeilen_aus()
        {
            var s = new Settings(); s.SetDefaults(); s.Source = @"C:\Q"; s.Destination = @"D:\Z";
            var a = Robo.BuildScanArgs(s);
            Assert.DoesNotContain("/NDL", a, "Ordnerzeilen liefern den Zwischenstand");
            Assert.Contains("/NFL", a, "aber keine Zeile je Datei");
        }
    }
}
