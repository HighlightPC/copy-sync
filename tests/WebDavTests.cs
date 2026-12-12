using System.Collections.Generic;
using System.Linq;

namespace RobocopyUI.Tests
{
    /// <summary>
    /// Praxisfall vom 11.12.2026: 13 große Sicherungsdateien über ein WebDAV-Laufwerk, Fehler 223 bei jedem Versuch.
    /// Die Prüfung meldete 52 statt 13 Dateien, teils mit „ Wiederholung...“ im Namen.
    /// </summary>
    public static class WebDavTests
    {
        private const string Root = @"Z:\HPC\Backup\VeeamBackups\FullBackup Workstation23";
        private static readonly string[] Big = { "FullBackup Workstation232026-11-30T070344.vib", "FullBackup Workstation232026-11-30T123012.vib", "FullBackup Workstation23D2026-11-25T123011.vbk" };

        private static string FileLine(string name, string size, bool retry) =>
            "\t    Neue Datei  \t\t  " + size + "\t" + Root + "\\" + name + (retry ? " Wiederholung..." : "");
        private static string ErrorLine(string name) =>
            "2026/12/11 14:17:49 FEHLER 223 (0x000000DF) Folgende Datei wird kopiert " + Root + "\\" + name;
        private const string Reason = "Die Dateigröße überschreitet die maximal zulässige Größe und kann nicht gespeichert werden.";

        /// <summary>robocopy /MT mit /R:3: jede Datei viermal genannt, jedes Mal Fehler 223; dazu eine kleine Datei, die gelingt.</summary>
        private static List<string> Run()
        {
            var l = new List<string>();
            for (int attempt = 0; attempt < 4; attempt++)
            {
                foreach (var n in Big) l.Add(FileLine(n, "14.5 g", attempt > 0 && n == Big[0]));
                foreach (var n in Big)
                {
                    l.Add(ErrorLine(n));
                    l.Add(Reason);
                    if (attempt == 3) l.Add("Fehler: Die maximale Anzahl von Wiederholungsversuchen wurde überschritten.");
                }
            }
            l.Add(FileLine("klein.vbm", "535.2 k", false));
            return l;
        }

        [Test]
        public static void Gescheiterte_Versuche_mit_MT_zaehlen_nicht_als_kopiert()
        {
            var t = new RunTracker(Root, 4, 0) { LinesBeforeCopy = false };
            foreach (var l in Run()) t.Feed(l);
            t.Finish();
            var copied = t.CopiedSnapshot();
            Assert.Equal(1, copied.Count, "nur die kleine Datei");
            Assert.Equal("klein.vbm", copied[0].Rel);
            Assert.Equal(1L, t.Snapshot().files);
            Assert.Equal(12L, t.Snapshot().errors, "3 Dateien x 4 Versuche");
        }

        [Test]
        public static void Zusatz_Wiederholung_gehoert_nicht_zum_Dateinamen()
        {
            var t = new RunTracker(Root, 1, 0) { LinesBeforeCopy = false };
            t.Feed(FileLine(Big[0], "14.5 g", true));
            Assert.Equal(Big[0], t.CopiedSnapshot().Single().Rel);
            var e = new RunTracker(@"C:\Quelle", 1, 0) { LinesBeforeCopy = false };
            e.Feed("\t    New File  \t\t    1000\tC:\\Quelle\\a.txt Retrying...");
            Assert.Equal("a.txt", e.CopiedSnapshot().Single().Rel);
        }

        [Test]
        public static void Erfolg_nach_Wiederholung_mit_MT_zaehlt_einmal()
        {
            var t = new RunTracker(Root, 1, 0) { LinesBeforeCopy = false };
            t.Feed(FileLine(Big[0], "1000", false));
            t.Feed(ErrorLine(Big[0]));
            t.Feed(Reason);
            t.Feed(FileLine(Big[0], "1000", true));
            t.Finish();
            Assert.Equal(1, t.CopiedSnapshot().Count);
            Assert.Equal(1L, t.Snapshot().files);
            Assert.Equal(1000L, t.Snapshot().bytes);
        }

        [Test]
        public static void Pruefliste_ohne_Doppelte_und_ohne_gescheiterte_Dateien()
        {
            // auch wenn die Reihenfolge der Zeilen einmal anders ist: doppelte und endgültig gescheiterte Dateien fallen heraus
            var copied = new List<CopiedFile>();
            for (int i = 0; i < 4; i++) foreach (var n in Big) copied.Add(new CopiedFile { Rel = n, Size = 1 });
            copied.Add(new CopiedFile { Rel = "klein.vbm", Size = 1 });
            copied.Add(new CopiedFile { Rel = "KLEIN.vbm", Size = 1 });
            var fc = new FailureCollector(Root, @"D:\Ziel");
            foreach (var l in Run()) fc.Feed(l);
            var failed = fc.Finish();
            Assert.Equal(3, failed.Count, "jede Datei einmal in der Fehlerliste");
            Assert.True(failed.All(f => f.Code == 223));
            var list = RunTracker.ForVerify(copied, failed, out int skipped);
            Assert.Equal(1, list.Count);
            Assert.Equal("klein.vbm", list[0].Rel);
            Assert.Equal(3, skipped);
        }

        [Test]
        public static void Zusammenfassung_des_Praxisfalls()
        {
            var s = RoboSummary.Parse(new[]
            {
                "               Insgesamt   KopiertÜbersprungenKeine Übereinstimmung    FEHLER    Extras",
                "Verzeich.:         1         0         1         0         0         0",
                "  Dateien:        14         1         0         0        13        30",
                "    Bytes: 455.930 g   535.2 k         0         0 455.930 g  29.030 g",
            });
            Assert.True(s.Valid);
            Assert.Equal(1L, s.FilesCopied, "kopiert wurde nur die kleine Datei");
            Assert.Equal(13L, s.FilesFailed);
            Assert.Equal((long)(535.2 * 1024), s.BytesCopied);
        }

        [Test]
        public static void Kopieren_loescht_nie_und_sagt_das_auch_nicht()
        {
            // Praxisfall: Im Modus Kopieren stand „30 im Ziel gelöscht“ – robocopy hatte 30 Dateien nur gemeldet (*EXTRA), nicht gelöscht
            var s = new Settings();
            s.SetDefaults();
            s.Source = @"Z:\Quelle"; s.Destination = @"S:\"; s.Mode = "Copy";
            var args = Robo.BuildArgs(s, false);
            Assert.False(args.Any(x => x.ToUpperInvariant() == "/MIR" || x.ToUpperInvariant() == "/PURGE" || x.ToUpperInvariant().StartsWith("/MOV")), "Kopieren enthält keinen löschenden Schalter");
            Assert.False(Robo.PurgesDestination(s));
            string text = RunTracker.ExtrasText(30, Robo.PurgesDestination(s), false);
            Assert.False(text.Contains("gelöscht"), text);
            Assert.True(text.Contains("bleiben erhalten"), text);
            s.Mode = "Mirror";
            Assert.True(RunTracker.ExtrasText(30, Robo.PurgesDestination(s), false).Contains("im Ziel gelöscht"));
            Assert.True(RunTracker.ExtrasText(30, true, true).Contains("würden gelöscht"));
        }

        [Test]
        public static void Fehler_223_wird_erklaert()
        {
            string h = ErrorHints.For(223);
            Assert.True(h.Contains("WebDAV") && h.Contains("SMB"), h);
            Assert.Equal(LineKind.Error, new OutputClassifier().Classify(ErrorLine(Big[0])));
        }

        [Test]
        public static void WebDAV_Pfade_erkennen()
        {
            Assert.True(WebDav.IsDavUnc(@"\\u346655.your-storagebox.de@SSL\DavWWWRoot"));
            Assert.True(WebDav.IsDavUnc(@"\\u346655.your-storagebox.de@SSL\DavWWWRoot\HPC\Backup"));
            Assert.True(WebDav.IsDavUnc(@"\\nas@8080\daten"));
            Assert.True(WebDav.IsDavUnc("https://u346655.your-storagebox.de/HPC"), "mit net use und https-Adresse verbunden");
            Assert.True(WebDav.IsDavUnc(@"\\server\DavWWWRoot\x"));
            Assert.False(WebDav.IsDavUnc(@"\\u346655.your-storagebox.de\backup"));
            Assert.False(WebDav.IsDavUnc(@"\\NAS\Backup"));
            Assert.False(WebDav.IsDavUnc(@"C:\Daten"));
            Assert.False(WebDav.IsDavUnc(null));
        }

        [Test]
        public static void WebDAV_hinter_einem_SMB_Pfad_am_Anbieter_erkennen()
        {
            // Praxisfall: Port 445 gesperrt – Windows verbindet „\\\\Server\\Freigabe“ über WebDAV, der Pfad sieht wie SMB aus
            var con = new List<(string Local, string Remote, string Provider)>
            {
                ("Z:", @"\\u346655-sub2.your-storagebox.de\u346655-sub2", "Web Client Network"),
                ("S:", @"\\HPCSRV\Sicherung", "Microsoft Windows Network"),
                ("", @"\\HPCSRV\Sicherung\Tief", "Anderer Anbieter"),
            };
            string z = NetShare.ProviderFrom(con, @"\\u346655-sub2.your-storagebox.de\u346655-sub2\Backup\VeeamBackups");
            Assert.Equal("Web Client Network", z);
            Assert.True(WebDav.IsDavProvider(z, null));
            Assert.True(WebDav.IsDavProvider("Webclient-Netzwerk", "Webclient-Netzwerk"), "Name auf diesem Computer aus der Registry");
            Assert.False(WebDav.IsDavProvider(NetShare.ProviderFrom(con, @"\\HPCSRV\Sicherung\x"), null));
            Assert.Equal("Anderer Anbieter", NetShare.ProviderFrom(con, @"\\HPCSRV\Sicherung\Tief\a"), "längste Übereinstimmung");
            Assert.True(NetShare.ProviderFrom(con, @"\\HPCSRV\Sicherung2") == null, "kein Treffer bei ähnlichem Namen");
            Assert.False(WebDav.IsDavProvider(null, "Web Client Network"));
        }

        [Test]
        public static void WebDAV_Grenze_aus_der_Registry()
        {
            Assert.Equal(WebDav.DefaultLimit, WebDav.LimitFrom(null));
            Assert.Equal(50000000L, WebDav.LimitFrom(50000000));
            Assert.Equal(4294967295L, WebDav.LimitFrom(unchecked((int)0xFFFFFFFF)), "DWORD über 2 GB kommt als negative Zahl");
        }

        [Test]
        public static void Analyse_der_zu_grossen_Dateien()
        {
            var s = new Settings();
            s.SetDefaults();
            s.Source = @"C:\Quelle"; s.Destination = @"Z:\Ziel"; s.Mode = "Copy";
            var a = WebDav.OversizeArgs(s, 50000000);
            Assert.Contains("/MIN:50000001", a);
            Assert.Contains("/L", a);
            s.MinSizeMB = 100;
            a = WebDav.OversizeArgs(s, 50000000);
            Assert.Equal(1, a.Count(x => x.StartsWith("/MIN:")), "nur ein /MIN");
            Assert.Contains("/MIN:" + 100L * 1024 * 1024, a, "eigene Mindestgröße bleibt, wenn sie größer ist");
        }

        [Test]
        public static void Freigabe_nicht_gefunden_wird_erklaert()
        {
            const string share = @"\\u346655.your-storagebox.de\backup";
            string closed = NetShare.Explain(67, share, "Z:", false, @"\\u346655.your-storagebox.de@SSL\DavWWWRoot");
            Assert.True(closed.Contains("Port 445") && closed.Contains("Samba") && closed.Contains("Laufwerk Z: ist bereits über WebDAV verbunden"), closed);
            string open = NetShare.Explain(67, share, "", true, null);
            Assert.True(open.Contains("antwortet über SMB") && open.Contains("„backup“") && !open.Contains("Port 445"), open);
            string nas = NetShare.Explain(53, @"\\NAS\Daten", "", false, null);
            Assert.True(nas.Contains("Port 445") && !nas.Contains("Hetzner"), nas);
            Assert.Equal(NetShare.ErrorText(53), NetShare.Explain(53, @"\\NAS\Daten", "", null, null));
            string same = NetShare.Explain(85, share, "Z:", null, share);
            Assert.Equal(NetShare.ErrorText(85), same, "Buchstabe zeigt schon auf diese Freigabe: kein Zusatz");
        }
    }
}
