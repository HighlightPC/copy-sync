using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace RobocopyUI
{
    // =========================================================================
    //  Kopierbericht (HTML, druckbar, auf Wunsch als PDF)
    // =========================================================================

    /// <summary>Ergebnis eines einzelnen Auftrags – Grundlage für den Bericht.</summary>
    public sealed class RunRecord
    {
        public string Name = "", Source = "", Destination = "", ModeName = "", Title = "", Status = "", Command = "";
        public DateTime Start;
        public TimeSpan Duration;
        public bool DryRun, Stopped, NotStarted;
        public int Code = -1;
        public string Level = "ok";                    // ok | warn | error
        public long Copied, CopiedBytes, Skipped = -1, Failed, Extras;
        public bool Mirror, Versioning;
        public int Versioned, VersionPlanned;
        public string VersionDir = "";
        public string Verify = "Off";                  // Off | Quick | Content
        public int VerifyOk = -1, VerifyProblems;
        public string VerifySkipped = "";
        public int DirTimesOk = -1, DirTimesFailed;
        public string CopyFlags = "DAT";
        public bool DirTimes;
        public List<FailedItem> Failures = new List<FailedItem>();
        public List<CopiedFile> Files;                 // kopierte Dateien (für die Dateiliste, kann fehlen) – höchstens MaxListedFiles
        public long FileCount;                         // Gesamtzahl der kopierten Dateien (Files enthält nur den Anfang)
        internal string ReportMode = "", ReportFolder = "";   // Einstellung „Bericht nach jedem Lauf“
    }

    public sealed class ReportInfo
    {
        public string Title = "Kopierbericht", Customer = "", Author = "", Note = "";
        public bool FileList;
        public int MaxFiles = ReportBuilder.MaxListedFiles;     // Dateiliste: höchstens so viele je Auftrag (Einstellungen › Bericht)
        public DateTime Created = DateTime.Now;
        public string Computer = Environment.MachineName;
        public string AppName = "HPC Copy&Sync", AppVersion = "";
        public byte[] Logo;                             // weißes HPC-Logo (PNG)
    }

    public static class ReportBuilder
    {
        public const int MaxListedFiles = 5000;

        private static string E(string s) => WebUtility.HtmlEncode(s ?? "");
        private static string N(long n) => n.ToString("N0");

        public static string Overall(IList<RunRecord> runs)
        {
            if (runs.Count == 0) return "ok";
            if (runs.Any(r => r.Level == "error")) return "error";
            if (runs.Any(r => r.Level == "warn")) return "warn";
            return "ok";
        }

        public static string LevelText(string level, bool dry) =>
            dry ? "Testlauf" : level == "error" ? "Mit Fehlern" : level == "warn" ? "Mit Hinweisen" : "Erfolgreich";

        /// <summary>Ein Satz zum Gesamtergebnis – für Kopf des Berichts und Statuszeile.</summary>
        private static readonly System.Globalization.CultureInfo De = new System.Globalization.CultureInfo("de-DE");

        /// <summary>Der Bericht ist deutsch – Datum und Zahlen auch auf einem englischen Windows deutsch formatieren.</summary>
        private static T German<T>(Func<T> f, System.Globalization.CultureInfo culture = null)
        {
            var old = System.Globalization.CultureInfo.CurrentCulture;
            try { System.Globalization.CultureInfo.CurrentCulture = culture ?? De; return f(); }
            catch (System.Globalization.CultureNotFoundException) { return f(); }
            finally { System.Globalization.CultureInfo.CurrentCulture = old; }
        }

        public static string Summary(IList<RunRecord> runs) => German(() => SummaryCore(runs));

        private static string SummaryCore(IList<RunRecord> runs)
        {
            if (runs.Count == 0) return "Keine Aufträge.";
            var done = runs.Where(r => !r.NotStarted).ToList();
            long files = done.Sum(r => r.Copied), bytes = done.Sum(r => r.CopiedBytes);
            long failed = done.Sum(r => r.Failed);
            int verified = done.Where(r => r.VerifyOk > 0).Sum(r => r.VerifyOk);
            int problems = done.Sum(r => r.VerifyProblems);
            bool dry = runs.All(r => r.DryRun);
            var sb = new StringBuilder();
            if (runs.Count > 1) sb.Append($"{runs.Count} Aufträge. ");
            if (dry) sb.Append($"Testlauf – {N(files)} {(files == 1 ? "Datei würde" : "Dateien würden")} kopiert ({Fmt.Bytes(bytes)}), es wurde nichts verändert.");
            else
            {
                sb.Append($"{N(files)} {(files == 1 ? "Datei" : "Dateien")} kopiert ({Fmt.Bytes(bytes)})");
                if (verified > 0) sb.Append(problems == 0 ? $", alle {N(verified)} geprüft und identisch" : $", {N(problems)} {(problems == 1 ? "Abweichung" : "Abweichungen")} bei der Prüfung");
                sb.Append(failed > 0 ? $", {N(failed)} nicht kopiert." : ", ohne Fehler.");
                int notStarted = runs.Count(r => r.NotStarted);
                if (notStarted > 0) sb.Append($" {notStarted} {(notStarted == 1 ? "Auftrag wurde" : "Aufträge wurden")} nicht gestartet.");
            }
            return sb.ToString();
        }

        public static string Html(IList<RunRecord> runs, ReportInfo info)
        {
            if (!L.Active) return German(() => HtmlCore(runs, info));
            return Localize(German(() => HtmlCore(runs, info), L.Culture));      // Sprachpaket: Wochentage/Monate und Texte übersetzen
        }

        /// <summary>Übersetzt die Texte zwischen den HTML-Tags mit dem Sprachpaket (neu in 1.7.1). Pfade, Befehle und Formatvorlagen bleiben.</summary>
        private static string Localize(string html)
        {
            var sb = new StringBuilder(html.Length + 2048);
            int pos = 0; string skipUntil = null;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(html, @"<[^<>]+>"))
            {
                string text = html.Substring(pos, m.Index - pos), tag = m.Value;
                pos = m.Index + m.Length;
                if (skipUntil != null)
                {
                    sb.Append(text).Append(tag);
                    if (tag.StartsWith(skipUntil, StringComparison.OrdinalIgnoreCase)) skipUntil = null;
                    continue;
                }
                sb.Append(Tr(text)).Append(tag);
                if (tag.StartsWith("<style", StringComparison.OrdinalIgnoreCase)) skipUntil = "</style";
                else if (tag.StartsWith("<script", StringComparison.OrdinalIgnoreCase)) skipUntil = "</script";
                else if (tag.Contains("class=\"path\"")) skipUntil = "</td";
                else if (tag.Contains("class=\"cmd\"")) skipUntil = "</div";
            }
            return sb.Append(html.Substring(pos)).ToString();
        }

        private static string Tr(string text)
        {
            if (text.Trim().Length == 0) return text;
            string plain = WebUtility.HtmlDecode(text), t = L.T(plain);
            return t == plain ? text : E(t);
        }

        private static string HtmlCore(IList<RunRecord> runs, ReportInfo info)
        {
            string overall = Overall(runs);
            bool allDry = runs.Count > 0 && runs.All(r => r.DryRun);
            var b = new StringBuilder();
            b.Append("<!DOCTYPE html>\n<html lang=\"de\"><head><meta charset=\"utf-8\">\n");
            b.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
            b.Append($"<title>{E(info.Title)} – {info.Created:dd.MM.yyyy HH:mm}</title>\n<style>{Css}</style></head><body>\n");

            // --- Kopf ---------------------------------------------------------------
            b.Append("<header><div class=\"brand\">");
            if (info.Logo != null && info.Logo.Length > 0)
                b.Append($"<img class=\"logo\" alt=\"Highlight PC\" src=\"data:image/png;base64,{Convert.ToBase64String(info.Logo)}\">");
            b.Append($"<div><div class=\"app\">Copy&amp;Sync</div><div class=\"sub\">Kopieren mit Original-Zeitstempeln</div></div></div>");
            b.Append($"<div class=\"doc\"><h1>{E(info.Title)}</h1><div>{info.Created:dddd, dd. MMMM yyyy · HH:mm} {E(L.T("Uhr"))}</div></div></header>\n");
            b.Append("<main>\n");

            // --- Angaben -------------------------------------------------------------
            var meta = new List<(string k, string v)>();
            if (info.Customer.Trim().Length > 0) meta.Add(("Kunde / Auftrag", info.Customer.Trim()));
            if (info.Author.Trim().Length > 0) meta.Add(("Bearbeiter", info.Author.Trim()));
            meta.Add(("Computer", info.Computer));
            if (runs.Count > 0) meta.Add(("Zeitraum", Period(runs)));
            b.Append("<section class=\"meta\"><table>");
            foreach (var m in meta) b.Append($"<tr><th>{E(m.k)}</th><td>{E(m.v)}</td></tr>");
            b.Append("</table>");
            b.Append($"<div class=\"verdict {(allDry ? "dry" : overall)}\"><div class=\"pill\">{E(LevelText(overall, allDry))}</div><p>{E(SummaryCore(runs))}</p></div></section>\n");
            if (info.Note.Trim().Length > 0)
                b.Append($"<section class=\"note\"><h3>Bemerkung</h3><p>{E(info.Note.Trim()).Replace("\n", "<br>")}</p></section>\n");

            // --- Aufträge ---------------------------------------------------------------
            for (int i = 0; i < runs.Count; i++) Job(b, runs[i], runs.Count > 1 ? i + 1 : 0, info.FileList, Math.Max(1, Math.Min(MaxListedFiles, info.MaxFiles)));

            // --- Fuß ---------------------------------------------------------------------
            b.Append("<section class=\"legal\"><h3>So bleiben die Original-Zeitstempel erhalten</h3><p>Kopiert wird mit robocopy (Bestandteil von Windows). ");
            b.Append("Dateien werden mit /COPY:DAT übertragen – Inhalt, Attribute und Zeitstempel („Erstellt“, „Geändert“). Ordner erhalten ihre Zeitstempel über /DCOPY:DAT; ");
            b.Append("zusätzlich setzt HPC Copy&amp;Sync sie am Ende noch einmal aus der Quelle, weil Windows das Änderungsdatum eines Ordners beim Befüllen verändert. ");
            b.Append("Bei der gründlichen Prüfung wird jede kopierte Datei Byte für Byte mit der Quelle verglichen.</p></section>\n");
            b.Append("</main>\n");
            b.Append($"<footer><span>Erstellt mit {E(info.AppName)} {E(info.AppVersion)} · Highlight PC</span><span>{info.Created:dd.MM.yyyy HH:mm}</span></footer>\n");
            b.Append("<button class=\"print\" onclick=\"window.print()\">Drucken / als PDF speichern</button>\n");
            b.Append("</body></html>\n");
            return b.ToString();
        }

        private static string Period(IList<RunRecord> runs)
        {
            var first = runs.Min(r => r.Start);
            var last = runs.Max(r => r.Start + r.Duration);
            return first.Date == last.Date
                ? $"{first:dd.MM.yyyy}, {first:HH:mm} – {last:HH:mm} {L.T("Uhr")}"
                : $"{first:dd.MM.yyyy HH:mm} – {last:dd.MM.yyyy HH:mm} {L.T("Uhr")}";
        }

        private static void Job(StringBuilder b, RunRecord r, int no, bool fileList, int maxFiles)
        {
            string lvl = r.DryRun ? "dry" : r.Level;
            string head = (no > 0 ? $"{no} · " : "") + (r.Name.Length > 0 ? r.Name : r.ModeName);
            b.Append($"<section class=\"job\"><div class=\"jobhead\"><h2>{E(head)}</h2><span class=\"pill {lvl}\">{E(r.NotStarted ? "Nicht gestartet" : r.Stopped ? "Abgebrochen" : LevelText(r.Level, r.DryRun))}</span></div>\n");
            b.Append("<table class=\"kv\">");
            b.Append($"<tr><th>Quelle</th><td class=\"path\">{E(r.Source)}</td></tr>");
            b.Append($"<tr><th>Ziel</th><td class=\"path\">{E(r.Destination)}</td></tr>");
            b.Append($"<tr><th>Vorgang</th><td>{E(r.ModeName)}{(r.DryRun ? " – Testlauf, es wurde nichts verändert" : "")}</td></tr>");
            if (!r.NotStarted)
            {
                b.Append($"<tr><th>Start</th><td>{r.Start:dd.MM.yyyy HH:mm:ss} · Dauer {E(Fmt.Duration(r.Duration))}</td></tr>");
                if (r.Code >= 0) b.Append($"<tr><th>Ergebnis</th><td>{E(r.Status)} <span class=\"muted\">(Exitcode {r.Code})</span></td></tr>");
                else b.Append($"<tr><th>Ergebnis</th><td>{E(r.Status)}</td></tr>");
            }
            else b.Append($"<tr><th>Ergebnis</th><td>{E(r.Status)}</td></tr>");
            b.Append("</table>\n");

            if (!r.NotStarted)
            {
                // Kacheln
                b.Append("<div class=\"tiles\">");
                Tile(b, r.DryRun ? "Zu kopieren" : "Kopiert", N(r.Copied), Fmt.Bytes(r.CopiedBytes), "");
                Tile(b, r.DryRun ? "Unverändert" : "Übersprungen", r.Skipped >= 0 ? N(r.Skipped) : "–", "bereits aktuell", "");
                Tile(b, "Fehler", N(r.Failed), r.Failed > 0 ? "siehe unten" : "keine", r.Failed > 0 ? "error" : "");
                if (r.Versioning && (r.Mirror || r.Versioned > 0 || r.VersionPlanned > 0))
                    Tile(b, r.DryRun ? "Zu versionieren" : "Versioniert", N(r.DryRun ? r.VersionPlanned : r.Versioned), "vorher gesichert", "primary");
                else if (r.Mirror)
                    Tile(b, r.DryRun ? "Zu löschen" : "Im Ziel gelöscht", N(r.Extras), "nicht in Quelle", r.Extras > 0 ? "accent" : "");
                if (r.VerifyOk >= 0)
                    Tile(b, "Geprüft", r.VerifyOk + r.VerifyProblems == 0 ? "–" : r.VerifyProblems == 0 ? "✓ " + N(r.VerifyOk) : $"{N(r.VerifyOk)} / {N(r.VerifyOk + r.VerifyProblems)}",
                         r.VerifyOk + r.VerifyProblems == 0 ? "nichts zu prüfen" : r.VerifyProblems == 0 ? "alles identisch" : $"{N(r.VerifyProblems)} Abweichung(en)",
                         r.VerifyProblems > 0 ? "warn" : r.VerifyOk > 0 ? "ok" : "");
                b.Append("</div>\n");

                // Nachweise
                var facts = new List<string>();
                if (!r.DryRun)
                {
                    string what = r.CopyFlags.Contains("T") ? "Dateien mit Original-Zeitstempeln kopiert (/COPY:" + E(r.CopyFlags) + ")" : "Dateien ohne Zeitstempel kopiert (/COPY:" + E(r.CopyFlags) + ")";
                    if (r.DirTimesOk >= 0) what += $"; Ordner-Zeitstempel aus der Quelle gesetzt: {N(r.DirTimesOk)}" + (r.DirTimesFailed > 0 ? $", {N(r.DirTimesFailed)} nicht möglich" : "");
                    else if (r.DirTimes) what += "; Ordner-Zeitstempel über /DCOPY:DAT";
                    facts.Add(what + ".");
                    if (r.VerifyOk >= 0 && r.VerifyOk + r.VerifyProblems > 0)
                        facts.Add((r.Verify == "Content" ? "Prüfung Byte für Byte" : "Prüfung von Größe und Zeitstempel") + ": " +
                                  (r.VerifyProblems == 0 ? $"alle {N(r.VerifyOk)} kopierten Dateien sind identisch mit der Quelle." : $"{N(r.VerifyOk)} in Ordnung, {N(r.VerifyProblems)} mit Abweichung (siehe Liste)."));
                    else if (r.VerifySkipped.Length > 0) facts.Add("Prüfung: " + E(r.VerifySkipped));
                    else if (r.Verify == "Off") facts.Add("Keine Prüfung nach dem Kopieren eingestellt.");
                    if (r.Versioned > 0) facts.Add($"{N(r.Versioned)} {(r.Versioned == 1 ? "Eintrag" : "Einträge")} vor dem Löschen bzw. Überschreiben gesichert nach {E(r.VersionDir)}.");
                }
                else if (r.Versioning && r.VersionPlanned > 0) facts.Add($"{N(r.VersionPlanned)} {(r.VersionPlanned == 1 ? "Eintrag käme" : "Einträge kämen")} vorher in den Versionsordner.");
                if (facts.Count > 0)
                    b.Append("<ul class=\"facts\">" + string.Concat(facts.Select(f => $"<li>{f}</li>")) + "</ul>\n");

                // Fehler
                if (r.Failures.Count > 0)
                {
                    b.Append($"<h3>Nicht kopiert bzw. abweichend ({N(r.Failures.Count)})</h3><table class=\"list\"><tr><th style=\"width:38%\">Datei oder Ordner</th><th style=\"width:34%\">Fehler</th><th>Was tun?</th></tr>");
                    foreach (var f in r.Failures.Take(500))
                        b.Append($"<tr><td class=\"path\">{E(f.Display)}</td><td class=\"{(f.Kind == "Prüfung" ? "warn" : "error")}\">{E(f.ErrorText)}</td><td>{E(f.Hint)}</td></tr>");
                    b.Append("</table>");
                    if (r.Failures.Count > 500) b.Append($"<p class=\"muted\">… und {N(r.Failures.Count - 500)} weitere (vollständig in der Fehlerliste des Programms).</p>");
                    b.Append("\n");
                }

                // Dateiliste
                if (fileList && r.Files != null && r.Files.Count > 0 && !r.DryRun)
                {
                    long fileCount = Math.Max(r.FileCount, r.Files.Count);
                    b.Append($"<details class=\"files\" open><summary>Kopierte Dateien ({N(fileCount)})</summary><table class=\"list\"><tr><th>Datei</th><th class=\"num\">Größe</th></tr>");
                    foreach (var f in r.Files.Take(maxFiles))
                        b.Append($"<tr><td class=\"path\">{E(f.Rel.Replace('/', '\\'))}</td><td class=\"num\">{E(Fmt.Bytes(f.Size))}</td></tr>");
                    b.Append("</table>");
                    if (fileCount > maxFiles) b.Append($"<p class=\"muted\">… und {N(fileCount - maxFiles)} weitere Dateien.</p>");
                    b.Append("</details>\n");
                }

                if (r.Command.Length > 0) b.Append($"<div class=\"cmd\">robocopy {E(r.Command)}</div>\n");
            }
            b.Append("</section>\n");
        }

        private static void Tile(StringBuilder b, string label, string value, string sub, string cls) =>
            b.Append($"<div class=\"tile {cls}\"><div class=\"l\">{E(label)}</div><div class=\"v\">{E(value)}</div><div class=\"s\">{E(sub)}</div></div>");

        // HPC-Farben wie im Programm (Theme.cs)
        private const string Css = @"
:root{--dark:#0b3a31;--deep:#072a23;--primary:#3da592;--accent:#e3262f;--text:#2c4a40;--muted:#5b6b75;--border:#dce5e0;--surface:#f4f8f6;--soft:#e9f5f1;--ok:#0a7a3d;--warn:#c77700;--err:#b3261e}
*{box-sizing:border-box}
html{-webkit-print-color-adjust:exact;print-color-adjust:exact}
body{margin:0;font-family:'Segoe UI',Roboto,'Helvetica Neue',Arial,sans-serif;font-size:13.5px;line-height:1.45;color:var(--text);background:var(--surface)}
header{display:flex;justify-content:space-between;align-items:center;gap:24px;background:var(--dark);color:#fff;padding:22px 36px;border-bottom:4px solid var(--accent)}
.brand{display:flex;align-items:center;gap:18px}
.logo{height:46px;padding-right:18px;border-right:1px solid rgba(255,255,255,.25)}
.app{font-size:22px;font-weight:600;letter-spacing:.2px}
.sub{color:#9fe0d2;font-size:12.5px}
.doc{text-align:right}
.doc h1{margin:0;font-size:22px;font-weight:600}
.doc div{color:#9fe0d2;font-size:12.5px}
main{max-width:1000px;margin:0 auto;padding:22px 36px 30px}
section{background:#fff;border:1px solid var(--border);border-radius:10px;padding:16px 20px;margin:0 0 16px}
section.meta,section.note,section.legal,.tiles,.jobhead,table.kv,ul.facts,tr,.cmd{break-inside:avoid}
.jobhead,h3{break-after:avoid}
section.meta{display:flex;gap:28px;align-items:center}
section.meta table{border-collapse:collapse;flex:0 0 auto}
section.meta th{text-align:left;color:var(--muted);font-weight:400;padding:2px 18px 2px 0;white-space:nowrap}
section.meta td{font-weight:600;color:var(--dark)}
.verdict{flex:1;border-left:4px solid var(--ok);background:var(--soft);border-radius:8px;padding:10px 14px}
.verdict.warn{border-color:var(--warn);background:#fff6e8}.verdict.error{border-color:var(--err);background:#fdeceb}.verdict.dry{border-color:var(--primary)}
.verdict p{margin:6px 0 0;font-size:14px;color:var(--dark)}
.pill{display:inline-block;font-size:12px;font-weight:600;color:#fff;background:var(--ok);border-radius:20px;padding:2px 11px}
.verdict.warn .pill,.pill.warn{background:var(--warn)}.verdict.error .pill,.pill.error{background:var(--err)}.verdict.dry .pill,.pill.dry{background:var(--primary)}
h2{margin:0;font-size:17px;color:var(--dark);font-weight:600}
h3{margin:14px 0 8px;font-size:14px;color:var(--dark);font-weight:600}
section.note h3,section.legal h3{margin-top:0}
section.note p,section.legal p{margin:0}
section.legal{background:transparent;border-style:dashed;color:var(--muted);font-size:12.5px}
.jobhead{display:flex;align-items:center;justify-content:space-between;gap:12px;padding-bottom:10px;margin-bottom:10px;border-bottom:1px solid var(--border)}
.jobhead h2{padding-left:10px;border-left:4px solid var(--primary)}
table.kv{border-collapse:collapse;width:100%}
table.kv th{width:96px;text-align:left;color:var(--muted);font-weight:400;padding:3px 10px 3px 0;vertical-align:top}
table.kv td{padding:3px 0}
.path{font-family:Consolas,'Cascadia Mono',monospace;font-size:12.5px;word-break:break-all}
.muted{color:var(--muted)}
.tiles{display:flex;gap:10px;margin:14px 0 6px;flex-wrap:wrap}
.tile{flex:1 1 0;min-width:120px;border:1px solid var(--border);border-radius:8px;padding:8px 12px}
.tile .l{font-size:12px;color:var(--muted)}.tile .v{font-size:22px;font-weight:600;color:var(--dark)}.tile .s{font-size:12px;color:var(--muted)}
.tile.ok{background:#eaf6ef;border-color:#b9dfc8}.tile.ok .v{color:var(--ok)}
.tile.warn{background:#fff6e8;border-color:#f0d4a5}.tile.warn .v{color:var(--warn)}
.tile.error{background:#fdeceb;border-color:#f1c2be}.tile.error .v{color:var(--err)}
.tile.primary{background:var(--soft);border-color:#bfe3da}.tile.primary .v{color:var(--primary)}
.tile.accent .v{color:var(--accent)}
ul.facts{margin:10px 0 0;padding-left:20px}
ul.facts li{margin:3px 0}
table.list{border-collapse:collapse;width:100%;font-size:12.5px}
table.list th{text-align:left;background:var(--surface);color:var(--muted);font-weight:600;padding:5px 8px;border-bottom:1px solid var(--border)}
table.list td{padding:4px 8px;border-bottom:1px solid #edf2ef;vertical-align:top}
table.list td.error{color:var(--err)}table.list td.warn{color:var(--warn)}
.num{text-align:right;white-space:nowrap}
details.files{margin-top:12px}
details.files summary{cursor:pointer;font-weight:600;color:var(--dark);margin-bottom:6px}
.cmd{margin-top:12px;font-family:Consolas,'Cascadia Mono',monospace;font-size:11.5px;color:#d9ede7;background:var(--deep);border-radius:6px;padding:8px 10px;word-break:break-all}
footer{max-width:1000px;margin:0 auto;padding:0 36px 30px;display:flex;justify-content:space-between;color:var(--muted);font-size:12px}
.print{position:fixed;right:22px;bottom:22px;background:var(--primary);color:#fff;border:0;border-radius:8px;padding:10px 16px;font:600 13px 'Segoe UI',sans-serif;cursor:pointer;box-shadow:0 2px 8px rgba(11,58,49,.25)}
.print:hover{background:#34917f}
@page{size:A4;margin:12mm}
@media print{body{background:#fff;font-size:12px}.print{display:none}header{padding:16px 22px}main{padding:14px 0 10px;max-width:none}footer{padding:0;max-width:none}section{border-radius:6px}details.files summary{list-style:none}}
";
    }

    /// <summary>Wandelt den HTML-Bericht mit dem Edge-Browser (in Windows enthalten) ohne Fenster in eine PDF-Datei um.</summary>
    public static class PdfPrinter
    {
        public static string FindBrowser()
        {
            string env = AppPaths.TestEnv("HPC_COPYSYNC_PDF_BROWSER");
            if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
            var candidates = new List<string>();
            foreach (var exe in new[] { "msedge.exe", "chrome.exe" })
            {
                foreach (var hive in new[] { Microsoft.Win32.Registry.LocalMachine, Microsoft.Win32.Registry.CurrentUser })
                {
                    try
                    {
                        using var k = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe);
                        if (k?.GetValue("") is string p) candidates.Add(p.Trim('"'));
                    }
                    catch (Exception dx) { Diag.Ignored(dx); }
                }
            }
            foreach (var root in new[] { Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetEnvironmentVariable("ProgramFiles") })
                if (!string.IsNullOrEmpty(root))
                {
                    candidates.Add(Path.Combine(root, @"Microsoft\Edge\Application\msedge.exe"));
                    candidates.Add(Path.Combine(root, @"Google\Chrome\Application\chrome.exe"));
                }
            return candidates.FirstOrDefault(File.Exists);
        }

        /// <summary>Gibt null zurück, wenn es geklappt hat, sonst eine Fehlermeldung.</summary>
        public static string Convert(string htmlFile, string pdfFile, int timeoutSec = 90)
        {
            string browser = FindBrowser();
            if (browser == null) return "Microsoft Edge wurde nicht gefunden. Der Bericht liegt als HTML vor und lässt sich im Browser über „Drucken › Als PDF speichern“ umwandeln.";
            // Arbeitsordner mit einfachem Pfad: Edge schreibt dorthin, erst danach wird an den Zielort kopiert
            // (Zielordner in OneDrive, mit Umlauten oder auf Freigaben machen der Direktausgabe sonst Ärger).
            string work = Path.Combine(Path.GetTempPath(), "HPC-CopySync-PDF-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string detail = "";
            try
            {
                Directory.CreateDirectory(work);
                string tmpHtml = Path.Combine(work, "bericht.html");
                string tmpPdf = Path.Combine(work, "bericht.pdf");
                File.Copy(htmlFile, tmpHtml, true);
                string url = new Uri(tmpHtml).AbsoluteUri;
                foreach (string mode in new[] { "--headless=new", "--headless=old", "--headless" })
                {
                    string profile = Path.Combine(work, "p" + mode.Length);
                    try { if (File.Exists(tmpPdf)) File.Delete(tmpPdf); } catch (Exception dx) { Diag.Ignored(dx); }
                    var err = new System.Text.StringBuilder();
                    var psi = new ProcessStartInfo(browser,
                        $"{mode} --disable-gpu --no-first-run --no-default-browser-check --disable-extensions --no-sandbox " +
                        $"--user-data-dir=\"{profile}\" --no-pdf-header-footer --print-to-pdf-no-header " +
                        $"--print-to-pdf=\"{tmpPdf}\" \"{url}\"")
                    { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardError = true, RedirectStandardOutput = true };
                    using var p = Process.Start(psi);
                    p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) lock (err) { if (err.Length < 600) err.AppendLine(e.Data.Trim()); } };
                    p.OutputDataReceived += (s, e) => { };
                    p.BeginErrorReadLine(); p.BeginOutputReadLine();
                    if (!p.WaitForExit(timeoutSec * 1000)) { try { p.Kill(); } catch (Exception dx) { Diag.Ignored(dx); } detail = "Zeitüberschreitung"; continue; }
                    // Edge beendet den Startprozess manchmal, bevor die Datei fertig geschrieben ist.
                    for (int i = 0; i < 40 && !PdfReady(tmpPdf); i++) System.Threading.Thread.Sleep(250);
                    if (PdfReady(tmpPdf))
                    {
                        if (File.Exists(pdfFile)) File.Delete(pdfFile);
                        File.Copy(tmpPdf, pdfFile, true);
                        return null;
                    }
                    int code = -1; try { code = p.ExitCode; } catch (Exception dx) { Diag.Ignored(dx); }
                    string first; lock (err) first = err.ToString().Split('\n')[0].Trim();
                    detail = "Exitcode " + code + (first.Length > 0 ? ", " + (first.Length > 160 ? first.Substring(0, 160) : first) : "");
                }
                return "Die PDF-Datei konnte nicht erzeugt werden (" + Path.GetFileName(browser) + ": " + detail + ").";
            }
            catch (Exception ex) { return "PDF-Erzeugung fehlgeschlagen: " + ex.Message; }
            finally { try { Directory.Delete(work, true); } catch (Exception dx) { Diag.Ignored(dx); } }
        }

        private static bool PdfReady(string file)
        {
            try { return File.Exists(file) && new FileInfo(file).Length > 0; } catch (Exception dx) { Diag.Ignored(dx); return false; }
        }
    }
}
