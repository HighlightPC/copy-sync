using System.Collections.Generic;
using System.Linq;

namespace RobocopyUI.Tests
{
    /// <summary>
    /// Ausgaben von robocopy, wie sie Windows in Deutsch und Englisch liefert (gekürzt, Pfade anonym).
    /// Damit lässt sich die Auswertung ohne Windows prüfen: ein „simuliertes robocopy“.
    /// </summary>
    internal static class RoboOutput
    {
        public static List<string> Lines(string text) => text.Replace("\r\n", "\n").Split('\n').ToList();

        public const string HeaderEn =
@"-------------------------------------------------------------------------------
   ROBOCOPY     ::     Robust File Copy for Windows
-------------------------------------------------------------------------------

  Started : Thursday, 11 December 2026 07:00:00
   Source : C:\Quelle\
     Dest : D:\Ziel\

    Files : *.*

  Options : *.* /S /E /DCOPY:DAT /COPY:DAT /R:3 /W:5

------------------------------------------------------------------------------
";

        /// <summary>Zusammenfassung mit /BYTES (englisches Windows).</summary>
        public const string SummaryEn =
@"------------------------------------------------------------------------------

               Total    Copied   Skipped  Mismatch    FAILED    Extras
    Dirs :         2         1         1         0         0         0
   Files :         3         3         0         0         0         1
   Bytes :      4500      4500         0         0         0       700
   Times :   0:00:00   0:00:00                       0:00:00   0:00:00
   Ended : Thursday, 11 December 2026 07:00:01
";

        /// <summary>Zusammenfassung ohne /BYTES, mit Einheiten und deutschem Dezimalkomma (deutsches Windows).</summary>
        public const string SummaryDe =
@"------------------------------------------------------------------------------

               Insgesamt   KopiertÜbersprungenKeine Übereinstimmung    FEHLER    Extras
Verzeich.:        12         3         9         0         0         0
  Dateien:     1.204       200     1.004         0         2         5
    Bytes:   1,50 g  200,5 m    1,30 g         0    12,0 k     1,0 m
   Zeiten:   0:01:02   0:00:40                       0:00:00   0:00:22
   Beendet: Donnerstag, 11. Dezember 2026 07:01:02
";

        /// <summary>Kopieren ohne /MT: robocopy nennt jede Datei vor dem Kopieren und gibt danach Prozentzeilen aus.</summary>
        public const string CopySingleThread =
"\t                   2\tC:\\Quelle\\\n" +
"\t    New File  \t\t    1000\ta.txt\n" +
"  0%  \n" +
"100%  \n" +
"\t    New File  \t\t    3000\tb.bin\n" +
"  0%  \n" +
" 50%  \n" +
"100%  \n" +
"\t  New Dir          1\tC:\\Quelle\\Sub\\\n" +
"\t    New File  \t\t     500\tc.txt\n" +
"100%  \n";

        /// <summary>Kopieren mit /MT: die Zeile kommt erst nach dem Kopieren, mit vollem Pfad, ohne Prozentzeilen.</summary>
        public const string CopyMultiThread =
"\t    New File  \t\t    1000\tC:\\Quelle\\a.txt\n" +
"\t    New File  \t\t     500\tC:\\Quelle\\Sub\\c.txt\n" +
"\t*EXTRA File  \t\t     700\tD:\\Ziel\\alt.txt\n";
    }
}
