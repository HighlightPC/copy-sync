using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RobocopyUI
{
    /// <summary>Werte für die Tempokurve in der Fortschrittskarte – alle gemessen, nichts geschätzt außer der Restzeit.</summary>
    internal sealed class LiveInfo
    {
        public string Title = "", Badge = "", Detail = "";
        public double Percent;                 // 0..100
        public double Rate, AvgRate, Peak;     // Bytes je Sekunde: jetzt (gleitend), Durchschnitt seit Start, Spitze
        public long Bytes, TotalBytes, Files, TotalFiles;   // Files = -1: unbekannt (/NFL)
        public TimeSpan? Remaining;            // aus dem Durchschnittstempo, wie bisher
        public TimeSpan Elapsed;
        public bool Paused;
        public Color Color;                    // Linienfarbe: Aufgabenart oder Zustand
    }

    /// <summary>Farbe je Aufgabenart (Kopieren = Grundfarbe des Designs).</summary>
    internal static class ModeColors
    {
        public static Color For(string mode) =>
            mode == "Move" ? Theme.ModeMove : mode == "Mirror" ? Theme.ModeSync : mode == "TwoWay" ? Theme.ModeTwoWay : Theme.Primary;
    }

    /// <summary>Tempo der letzten Sekunden aus den geschriebenen Bytes (gleitendes Fenster von etwa 2,5 Sekunden).</summary>
    internal sealed class RateMeter
    {
        private readonly Queue<(DateTime t, long b)> q = new Queue<(DateTime, long)>();
        private double last;

        public void Reset() { q.Clear(); last = 0; }

        public double Add(DateTime now, long bytes, bool paused)
        {
            if (paused) { q.Clear(); return last = 0; }
            if (q.Count > 0 && bytes < q.Peek().b) q.Clear();
            q.Enqueue((now, bytes));
            while (q.Count > 2 && (now - q.Peek().t).TotalSeconds > 2.5) q.Dequeue();
            var first = q.Peek();
            double span = (now - first.t).TotalSeconds;
            if (span < 0.8) return last;
            last = Math.Max(0, (bytes - first.b) / span);
            return last;
        }
    }

    /// <summary>
    /// Prozent-Kachel als Symbol für Taskleiste und Infobereich: dunkle Kachel im Design, Prozentzahl,
    /// Fortschrittslinie und – ab 24 px – fünf Equalizer-Balken, deren Höhe dem gemessenen Tempo folgt.
    /// </summary>
    internal static class ProgressTile
    {
        public static Bitmap Draw(int size, double pct, Color accent, bool paused, bool done, float[] eq)
        {
            var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                float s = size / 32f;
                g.ScaleTransform(s, s);
                bool small = size < 24;
                Color state = paused ? Color.FromArgb(0xf0, 0xa8, 0x3c) : done ? Color.FromArgb(0x4c, 0xcf, 0x87) : Color.Empty;
                Color mint = Color.FromArgb(0x9f, 0xe0, 0xd2);

                using (var path = Round(new RectangleF(0.5f, 0.5f, 31f, 31f), small ? 6f : 7.5f))
                using (var b = new SolidBrush(Theme.Dark)) g.FillPath(b, path);

                // Fortschrittslinie
                float lineY = small ? 25.5f : 18.5f, lineH = small ? 3.5f : 2f;
                using (var b = new SolidBrush(Color.FromArgb(46, 255, 255, 255))) g.FillRectangle(b, 4f, lineY, 24f, lineH);
                using (var b = new SolidBrush(state.IsEmpty ? mint : state))
                    g.FillRectangle(b, 4f, lineY, (float)(24 * Math.Max(0, Math.Min(100, pct)) / 100.0), lineH);

                // Zahl
                int n = (int)Math.Floor(Math.Max(0, Math.Min(100, pct)));
                string text = paused ? "II" : pct < 0 ? "…" : n.ToString();
                float fs = small ? (text.Length >= 3 ? 12f : 17f) : (text.Length >= 3 ? 11.5f : 14.5f);
                using (var f = new Font("Segoe UI", fs, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var b = new SolidBrush(state.IsEmpty ? Color.White : state))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(text, f, b, new RectangleF(-2f, small ? 1f : 0f, 36f, small ? 23f : 18.5f), sf);

                // Equalizer (nur ab 24 px – im Infobereich zu klein)
                if (!small && eq != null)
                    using (var b = new SolidBrush(state.IsEmpty ? accent : state))
                        for (int i = 0; i < 5 && i < eq.Length; i++)
                        {
                            float h = 1.5f + Math.Max(0, Math.Min(1, eq[i])) * 6f;
                            g.FillRectangle(b, 5.5f + i * 4.6f, 29f - h, 2.8f, h);
                        }
            }
            return bmp;
        }

        private static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>Hält ein selbst gezeichnetes Symbol und gibt das vorige frei.</summary>
    internal sealed class IconSlot : IDisposable
    {
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);
        private Icon icon;
        private IntPtr handle;

        public Icon Set(Bitmap bmp)
        {
            IntPtr h = bmp.GetHicon();
            var next = Icon.FromHandle(h);
            var oldIcon = icon; var oldHandle = handle;
            icon = next; handle = h;
            Release(oldIcon, oldHandle);
            return icon;
        }

        /// <summary>Gibt das zuletzt gesetzte Symbol frei – erst aufrufen, wenn es nirgends mehr angezeigt wird.</summary>
        public void Dispose() { Release(icon, handle); icon = null; handle = IntPtr.Zero; }

        private static void Release(Icon i, IntPtr h)
        {
            try { i?.Dispose(); if (h != IntPtr.Zero && ProcessControl.IsWindows) DestroyIcon(h); } catch { }
        }
    }

    /// <summary>Fortschrittsbalken auf der Taskleisten-Schaltfläche (ITaskbarList3, ab Windows 7).</summary>
    internal static class TaskbarProgress
    {
        public const int None = 0, Indeterminate = 1, Normal = 2, Error = 4, Paused = 8;

        [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ITaskbarList3
        {
            void HrInit();
            void AddTab(IntPtr hwnd);
            void DeleteTab(IntPtr hwnd);
            void ActivateTab(IntPtr hwnd);
            void SetActiveAlt(IntPtr hwnd);
            void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
            void SetProgressValue(IntPtr hwnd, ulong completed, ulong total);
            void SetProgressState(IntPtr hwnd, int flags);
        }

        [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090"), ClassInterface(ClassInterfaceType.None)]
        private class TaskbarInstance { }

        private static ITaskbarList3 list;
        private static bool failed;
        private static int lastState = -1;
        private static ulong lastValue = ulong.MaxValue;

        private static ITaskbarList3 List()
        {
            if (list != null || failed) return list;
            try
            {
                if (!ProcessControl.IsWindows || Environment.OSVersion.Version < new Version(6, 1)) { failed = true; return null; }
                list = (ITaskbarList3)new TaskbarInstance();
                list.HrInit();
            }
            catch { failed = true; list = null; }
            return list;
        }

        /// <param name="pct">0..100 für einen bestimmten Fortschritt, sonst wird nur der Zustand gesetzt</param>
        public static void Set(Form form, int state, double pct = -1)
        {
            try
            {
                if (form == null || !form.IsHandleCreated) return;
                var l = List();
                if (l == null) return;
                if (state != lastState) { l.SetProgressState(form.Handle, state); lastState = state; lastValue = ulong.MaxValue; }
                if ((state == Normal || state == Paused || state == Error) && pct >= 0)
                {
                    ulong v = (ulong)Math.Round(Math.Min(100, pct) * 10);
                    if (v != lastValue) { l.SetProgressValue(form.Handle, v, 1000); lastValue = v; }
                }
            }
            catch { failed = true; list = null; }
        }
    }
}
