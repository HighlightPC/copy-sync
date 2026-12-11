using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;

namespace RobocopyUI
{
    // =========================================================================
    //  E-Mail im Stil der Berichte: dunkelgrüner Kopf mit roter Linie, Ergebnis-Band,
    //  Kennzahlen und je Auftrag eine Karte. Nur Tabellen und Inline-Stile, damit es
    //  in Outlook, Gmail und auf dem Handy gleich aussieht. Der Textteil bleibt als Ersatz.
    // =========================================================================
    public static class MailHtml
    {
        private const string Dark = "#0b3a31", Accent = "#e3262f", Mint = "#9fe0d2", Text = "#2c4a40", Muted = "#5b6b75",
                             Border = "#dce5e0", Surface = "#f4f8f6", Soft = "#e9f5f1", Primary = "#3da592",
                             Ok = "#0a7a3d", Warn = "#c77700", Err = "#b3261e";
        private const string Font = "font-family:'Segoe UI',Arial,Helvetica,sans-serif;";

        public sealed class Run
        {
            public string Title = "", Level = "ok", Source = "", Destination = "";
            public List<(string label, string value, string level)> Tiles = new List<(string, string, string)>();
            public List<string> Notes = new List<string>();
        }

        private static string E(string s) => WebUtility.HtmlEncode(s ?? "");

        private static (string color, string back, string line) Tone(string level) =>
            level == "error" ? (Err, "#fdeceb", "#f1c2be") : level == "warn" ? (Warn, "#fff6e8", "#f0d4a5")
            : level == "dry" ? (Primary, Soft, "#bfe3da") : (Ok, "#eaf6ef", "#b9dfc8");

        /// <summary>Ganze Nachricht. level: ok | warn | error | dry.</summary>
        public static string Page(string kind, string computer, string headline, string level, string verdict,
                                  IList<(string label, string value)> facts, IList<Run> runs, string note, string appVersion)
        {
            var (tc, tb, tl) = Tone(level);
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html lang=\"de\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\"></head>");
            sb.Append($"<body style=\"margin:0;padding:0;background:{Surface};{Font}\">");
            sb.Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background:{Surface};\"><tr><td align=\"center\" style=\"padding:24px 12px;\">");
            sb.Append($"<table role=\"presentation\" width=\"640\" cellpadding=\"0\" cellspacing=\"0\" style=\"width:100%;max-width:640px;background:#ffffff;border:1px solid {Border};border-radius:10px;overflow:hidden;\">");

            // Kopf
            sb.Append($"<tr><td style=\"background:{Dark};border-bottom:4px solid {Accent};padding:18px 24px;\">");
            sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\"><tr>");
            sb.Append($"<td style=\"{Font}color:#ffffff;font-size:20px;font-weight:700;letter-spacing:.3px;\">HPC Copy&amp;Sync");
            sb.Append($"<div style=\"color:{Mint};font-size:12.5px;font-weight:400;margin-top:2px;\">{E(kind)}</div></td>");
            sb.Append($"<td align=\"right\" style=\"{Font}color:{Mint};font-size:12.5px;\">{E(computer)}</td>");
            sb.Append("</tr></table></td></tr>");

            // Ergebnis
            sb.Append("<tr><td style=\"padding:22px 24px 6px 24px;\">");
            sb.Append($"<div style=\"{Font}color:{Dark};font-size:19px;font-weight:700;margin:0 0 12px 0;\">{E(headline)}</div>");
            sb.Append($"<div style=\"{Font}border-left:4px solid {tc};background:{tb};border-radius:6px;padding:10px 14px;color:{tc};font-size:14px;font-weight:600;\">{E(verdict)}</div>");
            sb.Append("</td></tr>");

            // Kennzahlen
            if (facts != null && facts.Count > 0)
            {
                sb.Append("<tr><td style=\"padding:10px 24px 4px 24px;\"><table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\">");
                foreach (var (label, value) in facts)
                    sb.Append($"<tr><td style=\"{Font}color:{Muted};font-size:13px;padding:5px 12px 5px 0;border-bottom:1px solid #edf2ef;width:150px;vertical-align:top;\">{E(label)}</td>" +
                              $"<td style=\"{Font}color:{Text};font-size:13px;padding:5px 0;border-bottom:1px solid #edf2ef;\">{E(value)}</td></tr>");
                sb.Append("</table></td></tr>");
            }

            // Aufträge
            foreach (var r in runs ?? new List<Run>())
            {
                var (rc, _, _) = Tone(r.Level);
                sb.Append("<tr><td style=\"padding:14px 24px 0 24px;\">");
                sb.Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"border:1px solid {Border};border-radius:8px;\"><tr><td style=\"padding:12px 14px;\">");
                sb.Append($"<div style=\"{Font}font-size:14px;font-weight:700;color:{Dark};\"><span style=\"display:inline-block;width:9px;height:9px;border-radius:5px;background:{rc};margin-right:7px;\"></span>{E(r.Title)}</div>");
                if (r.Source.Length > 0)
                    sb.Append($"<div style=\"{Font}font-size:12.5px;color:{Muted};margin-top:6px;\">{E(L.T("Quelle"))}: <span style=\"color:{Text};\">{E(r.Source)}</span><br>{E(L.T("Ziel"))}: <span style=\"color:{Text};\">{E(r.Destination)}</span></div>");
                if (r.Tiles.Count > 0)
                {
                    sb.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin-top:10px;\"><tr>");
                    foreach (var (label, value, lv) in r.Tiles)
                    {
                        var (vc, vb, vl) = lv == "" ? (Dark, Surface, Border) : Tone(lv);
                        sb.Append($"<td style=\"padding:0 6px 0 0;vertical-align:top;\"><div style=\"{Font}background:{vb};border:1px solid {vl};border-radius:7px;padding:7px 10px;\">" +
                                  $"<div style=\"font-size:10.5px;letter-spacing:.5px;color:{Muted};text-transform:uppercase;\">{E(label)}</div>" +
                                  $"<div style=\"font-size:15px;font-weight:700;color:{vc};white-space:nowrap;\">{E(value)}</div></div></td>");
                    }
                    sb.Append("</tr></table>");
                }
                foreach (var n in r.Notes)
                    sb.Append($"<div style=\"{Font}font-size:12.5px;color:{Text};margin-top:6px;\">{E(n)}</div>");
                sb.Append("</td></tr></table></td></tr>");
            }

            if (!string.IsNullOrEmpty(note))
                sb.Append($"<tr><td style=\"padding:14px 24px 0 24px;{Font}font-size:12.5px;color:{Muted};\">{E(note)}</td></tr>");

            // Fuß
            sb.Append($"<tr><td style=\"padding:22px 24px 20px 24px;\"><div style=\"border-top:1px solid {Border};padding-top:12px;{Font}font-size:12px;color:{Muted};\">");
            sb.Append($"{E(string.Format(L.T("Gesendet von HPC Copy&Sync {0}"), appVersion))} · <a href=\"https://www.highlight-pc.de/copy-sync/\" style=\"color:{Primary};text-decoration:none;\">highlight-pc.de/copy-sync</a>");
            sb.Append("</div></td></tr>");
            sb.Append("</table></td></tr></table></body></html>");
            return sb.ToString();
        }
    }
}
