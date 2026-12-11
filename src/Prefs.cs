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

    internal sealed class SettingsDialog : HpcForm
    {
        private static readonly int[] WatchMinutes = { 0, 5, 15, 30, 60 };
        private static readonly int[] ReportLimits = { 100, 500, 1000, 5000 };
        private readonly AppPrefs prefs;
        private readonly System.Collections.Generic.List<L.Pack> packs = L.Packs();
        private static readonly string[] MinimizeKeys = { "Taskbar", "Tray" }, CloseKeys = { "Exit", "Tray", "Ask" };
        private readonly ToggleSwitch tConfirm, tWrap, tNet, tAdmin, tUpdate, tDark, tLock, tSlim, tDots, tSymbol, tSymColor, tSymMotion;
        private readonly HpcCombo cbView, cbWatch, cbLang, cbDesign, cbReportMax, cbMinimize, cbClose;
        private int cx, cw;                              // aktuelle Spalte: linker Rand und Breite

        /// <summary>„Anordnung zurücksetzen“ wurde gewählt.</summary>
        public bool ResetLayout { get; private set; }
        /// <summary>Scrollbalken oder Hilfe-Punkte geändert – das Fenster muss neu aufgebaut werden.</summary>
        public bool NeedsRebuild { get; private set; }

        public SettingsDialog(AppPrefs p)
            : base("Einstellungen", "Gelten für das ganze Programm – unabhängig von Quelle, Ziel und Profil.", 900)
        {
            prefs = p;
            int top = Y, gap = Px(28);
            cw = (W - 2 * Pad - gap) / 2;

            // ---- linke Spalte: Darstellung ----
            cx = Pad;
            Section("Darstellung");
            cbLang = Combo("Sprache", Math.Max(0, packs.FindIndex(x => string.Equals(x.Code, p.Language, StringComparison.OrdinalIgnoreCase))),
                           packs.Select(x => x.Name).ToArray());
            cbDesign = Combo("Design", Math.Max(0, Array.IndexOf(Theme.Designs, p.Design)), Theme.DesignNames);
            tDark = Toggle("Dunkelmodus", "Auch über das Symbol rechts oben oder Strg+D.", p.Dark);
            tLock = Toggle("Kacheln fixieren", "Aus: Kacheln an der Titelzeile verschieben.", p.LockLayout);
            tSlim = Toggle("Schlanke Scrollbalken", "Aus: die Rollbalken von Windows verwenden.", p.SlimScroll);
            tDots = Toggle("Hilfe-Punkte anzeigen", "Kleine „?“ an den Kacheln mit kurzen Erklärungen.", p.HelpDots);
            var bReset = Link("Anordnung zurücksetzen");
            bReset.Click += (s, e) => { ResetLayout = true; bReset.Enabled = false; };
            Section("Fortschritt im minimierten Fenster");
            tSymbol = Toggle("Fortschritt als Symbol anzeigen", "Minimiert zeigt das Programmsymbol den Fortschritt als Prozent-Kachel.", p.ProgressSymbol);
            tSymColor = Toggle("Farbe nach Aufgabenart", "Kopieren grün, Verschieben bernstein, Synchronisieren violett, Abgleichen blau.", p.SymbolModeColors);
            tSymMotion = Toggle("Bewegung zeigt das Tempo", "Aus: ruhige Kachel nur mit Zahl und Linie.", p.SymbolMotion);
            Section("Sprachpakete");
            AddText("Eigene Sprachpakete (xx.lang.json) in den Ordner „Sprachen“ legen – beim nächsten Öffnen erscheinen sie in der Liste.",
                    Theme.Muted, Theme.Regular(8.75f), cx, cw);
            Y += Px(4);
            var bDir = Link("Ordner öffnen");
            Y -= bDir.Height + Px(8);
            var bTpl = Link("Vorlage exportieren", bDir.Right + Px(8));
            bDir.Click += (s, e) => { try { Directory.CreateDirectory(L.UserDir); System.Diagnostics.Process.Start(L.UserDir); } catch (Exception ex) { Warn(ex.Message); } };
            bTpl.Click += (s, e) =>
            {
                try
                {
                    string file = Path.Combine(L.UserDir, "Vorlage.lang.json");
                    int n = L.ExportTemplate(file);
                    HpcDialog.Show(this, "Vorlage exportiert", $"{n:N0} Texte stehen in\n{file}\n\nDatei kopieren, in xx.lang.json umbenennen (xx = Sprachkürzel) und die Übersetzungen eintragen.",
                                   MessageBoxIcon.Information, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1);
                }
                catch (Exception ex) { Warn(ex.Message); }
            };
            int leftBottom = Y;

            // ---- rechte Spalte ----
            Y = top; cx = Pad + cw + gap;
            Section("Start");
            tConfirm = Toggle("Vor Verschieben und Synchronisieren nachfragen", "Aus: „Starten“ beginnt sofort (außer bei ganzen Laufwerken).", p.ConfirmStart);
            tAdmin = Toggle("Immer als Administrator starten", "Ab dem nächsten Start; Windows fragt jedes Mal nach.", p.AlwaysAdmin);
            Section("Fensterverhalten");
            cbMinimize = Combo("Beim Minimieren", Math.Max(0, Array.IndexOf(MinimizeKeys, p.MinimizeTo)), "In die Taskleiste", "In den Infobereich");
            cbClose = Combo("Beim Schließen (X)", Math.Max(0, Array.IndexOf(CloseKeys, p.CloseAction)), "Programm beenden", "In den Infobereich", "Jedes Mal fragen");
            tUpdate = Toggle("Nach neuen Versionen suchen", "Einmal pro Woche bei GitHub nachsehen. Es wird nichts installiert.", p.UpdateCheck);
            Section("Ausgabe");
            cbView = Combo("Ansicht beim Programmstart", p.OutputView == "Alle" ? 1 : 0, "Übersicht", "Alle Zeilen");
            tWrap = Toggle("Lange Zeilen umbrechen", "Aus: eine Zeile je Meldung, mit Rollbalken.", p.WrapOutput);
            Section("Netzwerk und Cloud");
            tNet = Toggle("Netzlaufwerke als Administrator einbinden", "Beim Start; sonst über Extras › Netzlaufwerke einbinden.", p.AutoNetDrives);
            cbWatch = Combo("Ordnerdatum in OneDrive nachkontrollieren", Math.Max(0, Array.IndexOf(WatchMinutes, p.CloudWatchMinutes)),
                            "Aus", "5 Minuten", "15 Minuten", "30 Minuten (Standard)", "60 Minuten");
            Section("Bericht");
            cbReportMax = Combo("Dateiliste im Bericht höchstens", Math.Max(0, Array.FindLastIndex(ReportLimits, v => v <= p.ReportMaxFiles)),
                                "100 Dateien", "500 Dateien", "1.000 Dateien", "5.000 Dateien");
            Section("E-Mail-Versand");
            var bMail = Link("E-Mail einrichten …");
            bMail.Click += (s, e) => { using (var d = new MailSettingsDialog()) d.ShowDialog(this); };
            Y = Math.Max(Y, leftBottom);

            var ok = AddButton("Speichern", ButtonKind.Primary, 120, DialogResult.OK);
            var cancel = AddButton("Abbrechen", ButtonKind.Secondary, 110, DialogResult.Cancel);
            AcceptButton = ok; CancelButton = cancel;
            Finish();
        }

        private void Section(string title)
        {
            Y += Px(8);
            AddText(title, Theme.Primary, Theme.SemiBold(10f), cx, cw);
            Y += Px(2);
        }

        private ToggleSwitch Toggle(string title, string desc, bool on)
        {
            var t = new ToggleSwitch(title, desc) { Checked = on, BackColor = Theme.Card, Location = new Point(cx, Y) };
            Controls.Add(t);
            Y = t.Bottom + Px(10);
            return t;
        }

        private FlatButton Link(string text, int x = -1)
        {
            var b = new FlatButton(text, ButtonKind.Secondary, 110, 30) { Location = new Point(x < 0 ? cx : x, Y) };
            Controls.Add(b);
            Y = b.Bottom + Px(8);
            return b;
        }

        private HpcCombo Combo(string label, int index, params string[] items)
        {
            int w = Px(190);
            var l = new Label { Text = L.T(label), ForeColor = Theme.Text, AutoSize = false, UseMnemonic = false, BackColor = Theme.Card, TextAlign = ContentAlignment.MiddleLeft };
            l.SetBounds(cx, Y, cw - w - Px(8), Px(32));
            var c = new HpcCombo(32) { Width = w, Location = new Point(cx + cw - w, Y) };
            c.Items.AddRange(items);
            c.SelectedIndex = index;
            Controls.Add(l); Controls.Add(c);
            Y = c.Bottom + Px(10);
            return c;
        }

        /// <summary>Überträgt die Auswahl in die Einstellungen (nach „Speichern“).</summary>
        public void Apply()
        {
            prefs.ConfirmStart = tConfirm.Checked;
            prefs.AlwaysAdmin = tAdmin.Checked;
            prefs.UpdateCheck = tUpdate.Checked;
            prefs.OutputView = cbView.SelectedIndex == 1 ? "Alle" : "Kurz";
            prefs.WrapOutput = tWrap.Checked;
            prefs.AutoNetDrives = tNet.Checked;
            prefs.CloudWatchMinutes = WatchMinutes[Math.Max(0, cbWatch.SelectedIndex)];
            prefs.ReportMaxFiles = ReportLimits[Math.Max(0, cbReportMax.SelectedIndex)];
            prefs.Language = packs[Math.Max(0, cbLang.SelectedIndex)].Code;
            prefs.Design = Theme.Designs[Math.Max(0, cbDesign.SelectedIndex)];
            prefs.Dark = tDark.Checked;
            prefs.LockLayout = tLock.Checked;
            NeedsRebuild = prefs.SlimScroll != tSlim.Checked || prefs.HelpDots != tDots.Checked;
            prefs.SlimScroll = tSlim.Checked;
            prefs.HelpDots = tDots.Checked;
            prefs.ProgressSymbol = tSymbol.Checked;
            prefs.SymbolModeColors = tSymColor.Checked;
            prefs.SymbolMotion = tSymMotion.Checked;
            prefs.MinimizeTo = MinimizeKeys[Math.Max(0, cbMinimize.SelectedIndex)];
            prefs.CloseAction = CloseKeys[Math.Max(0, cbClose.SelectedIndex)];
        }
    }
}
