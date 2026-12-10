using System;
using System.IO;
using System.Windows.Forms;

namespace RobocopyUI
{
    internal static class Program
    {
        private static CliOptions cli;

        [STAThread]
        private static int Main(string[] args)
        {
            cli = CliOptions.Parse(args);
            // Vom Installer aufgerufen: geplante Aufgaben auf diese exe umstellen – nie ein Fenster, auch nicht bei Fehlern.
            if (cli.Retarget) return RetargetQuietly();
            Theme.Apply(AppPrefs.Current.Design, AppPrefs.Current.Dark);
            L.Load(AppPrefs.Current.Language);
            string dumpFile = AppPaths.TestEnv("HPC_COPYSYNC_LANG_DUMP");      // nur für die Pflege der Sprachpakete
            if (!string.IsNullOrEmpty(dumpFile)) { var dumpTimer = new Timer { Interval = 1500 }; dumpTimer.Tick += (o, e) => L.DumpTexts(dumpFile); dumpTimer.Start(); }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => ShowError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowError(e.ExceptionObject as Exception);

            if (cli.Help)
            {
                HpcDialog.Show(null, "Befehlszeile", CliOptions.Usage, MessageBoxIcon.Information, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1);
                return 0;
            }
            var form = new MainForm(cli);
            Application.Run(form);
            // Design oder Sprache geändert: Fenster mit denselben Einstellungen neu aufbauen
            while (form.RestartUi)
            {
                Theme.Apply(AppPrefs.Current.Design, AppPrefs.Current.Dark);
                L.Load(AppPrefs.Current.Language);
                form = new MainForm(new CliOptions());
                Application.Run(form);
            }
            return form.ExitCode;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int RetargetQuietly()
        {
            try { return RetargetCore(); }
            catch (Exception ex) { LogError("Geplante Aufgaben umstellen: " + ex.Message); return 0; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int RetargetCore()
        {
            var (changed, error) = SchTasks.Retarget(Application.ExecutablePath);
            if (error != null) LogError("Geplante Aufgaben umstellen: " + error);
            return changed;
        }

        private static void LogError(string text)
        {
            try
            {
                string dir = AppPaths.Logs;
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "Fehler.log"), $"{DateTime.Now:dd.MM.yyyy HH:mm:ss}  {text}\r\n\r\n");
            }
            catch { }
        }

        private static void ShowError(Exception ex)
        {
            // Unbeaufsichtigt (Aufgabenplanung): kein Fenster, das niemand schließt – Fehler protokollieren und beenden
            if (cli != null && cli.Start && cli.Exit)
            {
                try
                {
                    string dir = AppPaths.Logs;
                    Directory.CreateDirectory(dir);
                    File.AppendAllText(Path.Combine(dir, "Fehler.log"), $"{DateTime.Now:dd.MM.yyyy HH:mm:ss}  {ex}\r\n\r\n");
                }
                catch { }
                Environment.Exit(16);
            }
            MessageBox.Show("Unerwarteter Fehler:\n\n" + (ex?.Message ?? "unbekannt"), "HPC Copy&Sync",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
