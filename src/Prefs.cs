using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Programm-Einstellungen (neu in 1.6.4) – gelten unabhängig von Quelle, Ziel und Profil
    // =========================================================================
    [DataContract]
    public sealed class AppPrefs
    {
        [DataMember] public bool ConfirmStart;         // vor Verschieben/Synchronisieren nachfragen
        [DataMember] public string OutputView;         // Kurz | Alle
        [DataMember] public bool WrapOutput;           // lange Zeilen der Ausgabe umbrechen
        [DataMember] public int CloudWatchMinutes;     // Ordner-Zeitstempel in synchronisierten Zielen nachkontrollieren (0 = aus)
        [DataMember] public bool AlwaysAdmin;          // beim Öffnen von Hand immer mit Administratorrechten starten
        [DataMember] public bool AutoNetDrives;        // als Administrator die Netzlaufwerke des Benutzers beim Start einbinden
        // ab 1.7
        [DataMember] public string Language;           // de | Code eines Sprachpakets
        [DataMember] public string Design;             // HPC | Ozean | Graphit
        [DataMember] public bool Dark;                 // Dunkelmodus
        [DataMember] public string Layout;             // Anordnung der Kacheln, z. B. "paths,mode,opt|cmd,run,out"
        [DataMember] public bool LockLayout;           // Kacheln nicht verschiebbar
        [DataMember] public bool OutputFloating;       // Ausgabe als eigenes Fenster
        [DataMember] public string FloatBounds;        // "x,y,b,h" des Ausgabefensters
        // ab 1.8
        [DataMember] public bool SlimScroll;           // schlanke Scrollbalken statt der Windows-Balken
        [DataMember] public bool HelpDots;             // Hilfe-Punkte („?“) an den Kacheln zeigen
        // ab 1.9
        [DataMember] public int ReportMaxFiles;        // Dateiliste im Bericht: höchstens so viele Dateien je Auftrag
        // ab 2.1
        [DataMember] public bool ProgressSymbol;       // minimiert: Programmsymbol zeigt den Fortschritt als Prozent-Kachel
        [DataMember] public bool SymbolModeColors;     // Kachel in der Farbe der Aufgabenart
        [DataMember] public bool SymbolMotion;         // Equalizer-Balken folgen dem Tempo
        [DataMember] public string MinimizeTo;         // Taskbar | Tray
        [DataMember] public string CloseAction;        // Exit | Tray | Ask
        // Hinweis auf neue Versionen
        [DataMember] public bool UpdateCheck;          // einmal pro Woche nach einer neuen Version suchen
        [DataMember] public long UpdateLastCheck;      // letzte automatische Prüfung (UTC-Ticks)
        [DataMember] public string UpdateNotified;     // für diese Version wurde schon gefragt – nicht bei jedem Start erneut
        // eigenes Dashboard (ab 2.1)
        [DataMember] public string HiddenTiles;        // ausgeblendete Bausteine, z. B. "run"
        [DataMember] public bool HeaderProgress;       // Fortschritt in der Kopfleiste
        [DataMember] public int ColumnSplit;           // Breite der linken Spalte in Prozent
        [DataMember] public string TileHeights;        // von Hand gezogene Kachelhöhen, z. B. "opt:220,cmd:96" (Pixel bei 100 %)
        [DataMember] public int ProgressPlot;          // Höhe der Tempokurve in der Fortschrittskachel (Pixel bei 100 %)
        [DataMember] public int Columns;               // Spalten im Hauptfenster: 2 oder 3
        [DataMember] public string ColumnWidths;       // Breiten bei drei Spalten in Prozent, z. B. "36,30,34"
        [DataMember] public int HeightsVersion;        // 2 = Kachelhöhen folgen dem Inhalt (alte, von Hand gezogene Höhen verworfen)

        public static readonly int[] DefaultWidths3 = { 36, 30, 34 };

        /// <summary>"36,30,34" -> Prozentwerte; null, wenn unbrauchbar.</summary>
        public static int[] ParseWidths(string s, int count)
        {
            var parts = (s ?? "").Split(',');
            if (parts.Length != count) return null;
            var w = new int[count];
            for (int i = 0; i < count; i++) if (!int.TryParse(parts[i].Trim(), out w[i]) || w[i] < 15 || w[i] > 70) return null;
            return Math.Abs(w.Sum() - 100) <= 1 ? w : null;
        }

        public static readonly string FilePath = Path.Combine(AppPaths.Data, "programm.json");
        private static AppPrefs current;
        public static AppPrefs Current => current ?? (current = Load(FilePath));

        public AppPrefs() { Defaults(); }
        [OnDeserializing] private void OnDeserializing(StreamingContext c) => Defaults();

        private void Defaults()
        {
            ConfirmStart = true; OutputView = "Kurz"; WrapOutput = true; CloudWatchMinutes = 30; AutoNetDrives = true;
            Language = "de"; Design = "HPC"; Layout = TileLayout.DefaultOrder; FloatBounds = "";
            SlimScroll = true; HelpDots = true; ReportMaxFiles = ReportBuilder.MaxListedFiles;
            ProgressSymbol = true; SymbolModeColors = true; SymbolMotion = true; MinimizeTo = "Taskbar"; CloseAction = "Exit";
            UpdateCheck = true; UpdateLastCheck = 0; UpdateNotified = "";
            HiddenTiles = TileLayout.DefaultHidden; HeaderProgress = true; ColumnSplit = 54; ProgressPlot = RunPanel.PlotNormal;
            Columns = 2; ColumnWidths = ""; HeightsVersion = 2;
        }

        public static AppPrefs Load(string path)
        {
            try
            {
                if (File.Exists(path))
                    using (var fs = File.OpenRead(path))
                    {
                        var p = (AppPrefs)new DataContractJsonSerializer(typeof(AppPrefs)).ReadObject(fs);
                        if (p.OutputView != "Alle") p.OutputView = "Kurz";
                        p.CloudWatchMinutes = Math.Max(0, Math.Min(240, p.CloudWatchMinutes));
                        p.ReportMaxFiles = p.ReportMaxFiles <= 0 ? ReportBuilder.MaxListedFiles : Math.Min(ReportBuilder.MaxListedFiles, p.ReportMaxFiles);
                        if (string.IsNullOrWhiteSpace(p.Language)) p.Language = "de";
                        if (Array.IndexOf(Theme.Designs, p.Design) < 0) p.Design = "HPC";
                        if (string.IsNullOrWhiteSpace(p.Layout)) p.Layout = TileLayout.DefaultOrder;
                        if (p.MinimizeTo != "Tray") p.MinimizeTo = "Taskbar";
                        if (p.CloseAction != "Tray" && p.CloseAction != "Ask") p.CloseAction = "Exit";
                        p.HiddenTiles ??= ""; p.TileHeights ??= "";
                        p.ColumnSplit = p.ColumnSplit < 25 || p.ColumnSplit > 75 ? 54 : p.ColumnSplit;
                        p.Columns = p.Columns == 3 ? 3 : 2;
                        if (ParseWidths(p.ColumnWidths, 3) == null) p.ColumnWidths = "";
                        if (p.HeightsVersion < 2)
                        {
                            // Quelle/Ziel, Modus, Steuerung und Optionen richten sich jetzt nach dem Inhalt: früher gezogene Höhen verwerfen
                            p.TileHeights = string.Join(",", (p.TileHeights ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                .Where(x => !new[] { "paths", "mode", "actions", "opt" }.Contains(x.Split(':')[0].Trim())));
                            p.HeightsVersion = 2;
                        }
                        p.ProgressPlot = Math.Max(RunPanel.PlotMin, Math.Min(RunPanel.PlotMax, p.ProgressPlot == 0 ? RunPanel.PlotNormal : p.ProgressPlot));
                        return p;
                    }
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            var fresh = new AppPrefs();
            try { if (!File.Exists(path)) fresh.Language = FirstRunLanguage(); } catch (Exception dx) { Diag.Ignored(dx); }
            return fresh;
        }

        /// <summary>
        /// Sprache beim allerersten Start (noch keine programm.json): die im Setup gewählte Sprache,
        /// sonst die Anzeigesprache von Windows – Deutsch bei deutschem Windows, sonst Englisch.
        /// </summary>
        private static string FirstRunLanguage()
        {
            try
            {
                if (!AppPaths.Portable)
                    foreach (var hive in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
                        using (var k = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\HPCCopySync"))
                            if (k?.GetValue("SetupLanguage") is string s && (s == "de" || s == "en")) return s;
            }
            catch (Exception dx) { Diag.Ignored(dx); }
            try { return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? "de" : "en"; }
            catch (Exception dx) { Diag.Ignored(dx); return "de"; }
        }

        public void Save(string path = null)
        {
            path = path ?? FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var fs = File.Create(path))
                new DataContractJsonSerializer(typeof(AppPrefs)).WriteObject(fs, this);
        }
    }

}
