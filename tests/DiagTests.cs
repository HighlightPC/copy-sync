using System;
using System.IO;
using System.Linq;

namespace RobocopyUI.Tests
{
    /// <summary>Diagnoseprotokoll: abgefangene Fehler landen in einer Datei, begrenzt und ohne selbst Fehler auszulösen.</summary>
    public static class DiagTests
    {
        private static string TempLog()
        {
            string dir = Path.Combine(Path.GetTempPath(), "hpc-diag-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "Diagnose.log");
        }

        private static void Site(int i)
        {
            try { throw new IOException("Zugriff verweigert " + i); }
            catch (Exception dx) { Diag.Ignored(dx); }
        }

        [Test]
        public static void Abgefangener_Fehler_wird_mit_Stelle_protokolliert()
        {
            string f = Diag.File = TempLog();
            try
            {
                try { throw new InvalidOperationException("Testfehler\nzweite Zeile"); }
                catch (Exception dx) { Diag.Ignored(dx, "beim Test"); }
                string text = File.ReadAllText(f);
                Assert.True(text.Contains("=== "), "Kopfzeile");
                Assert.True(text.Contains("HPC Copy&Sync"), "Version in der Kopfzeile");
                Assert.True(text.Contains("[DiagTests.cs:"), "Datei und Zeile");
                Assert.True(text.Contains("Abgefangener_Fehler_wird_mit_Stelle_protokolliert"), "Methode");
                Assert.True(text.Contains("InvalidOperationException: Testfehler zweite Zeile  –  beim Test"), "eine Zeile je Eintrag: " + text);
                Assert.False(text.Contains(Environment.UserName + "\\") && Environment.UserName.Length > 3 && text.Contains("\\Users\\"), "kein Benutzerordner in der Kopfzeile");
            }
            finally { Diag.File = null; }
        }

        [Test]
        public static void Eine_Stelle_flutet_das_Protokoll_nicht()
        {
            string f = Diag.File = TempLog();
            try
            {
                for (int i = 0; i < 100; i++) Site(i);
                var lines = File.ReadAllLines(f).Where(l => l.Contains("IOException")).ToList();
                Assert.Equal(Diag.PerSiteLimit, lines.Count);
                Assert.True(lines.Last().Contains("nicht mehr protokolliert"));
            }
            finally { Diag.File = null; }
        }

        [Test]
        public static void Grosse_Datei_wird_umbenannt()
        {
            string f = Diag.File = TempLog();
            try
            {
                File.WriteAllText(f, new string('x', (int)Diag.MaxBytes));
                Diag.Info("nach dem Wechsel");
                Assert.True(File.Exists(Diag.OldFile), "alte Datei aufgehoben");
                Assert.True(new FileInfo(f).Length < 10_000, "neue Datei klein");
                Assert.True(File.ReadAllText(f).Contains("nach dem Wechsel"));
            }
            finally { Diag.File = null; }
        }

        [Test]
        public static void Unbeschreibbarer_Ort_loest_keinen_Fehler_aus()
        {
            Diag.File = TempLog() + "/gibt/es\0nicht.log";    // ungültiger Name
            try { Diag.Error("Test", new Exception("x")); Diag.Ignored(new Exception("y")); }
            finally { Diag.File = null; }
        }
    }
}
