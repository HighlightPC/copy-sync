using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace RobocopyUI
{
    // =========================================================================
    //  Zeitplan einer Aufgabe
    // =========================================================================
    [DataContract]
    public sealed class ScheduleSpec
    {
        [DataMember] public string Name;
        [DataMember] public string Kind;              // Once | Daily | Weekly | Monthly | MonthlyDow | Logon | Boot | Drive (Laufwerk angesteckt, ab 2.0)
        [DataMember] public List<string> Times;       // "HH:mm" – mehrere Uhrzeiten pro Tag möglich
        [DataMember] public bool[] Days;              // Mo … So (Weekly, MonthlyDow)
        [DataMember] public int Every;                // alle N Tage (Daily) bzw. Wochen (Weekly)
        [DataMember] public string Date;              // yyyy-MM-dd (Once)
        [DataMember] public string MonthDays;         // "1,15,L" (Monthly) – L = letzter Tag
        [DataMember] public int MonthWeek;            // 1–4, 5 = letzte Woche (MonthlyDow)
        [DataMember] public int DelayMinutes;         // Verzögerung nach Anmeldung/Systemstart
        [DataMember] public int RepeatMinutes;        // Wiederholung alle N Minuten (0 = aus)
        [DataMember] public int RepeatForHours;       // … für N Stunden (0 = bis zum Tagesende)
        [DataMember] public string ValidFrom, ValidUntil;   // yyyy-MM-dd oder ""
        [DataMember] public bool DeleteWhenExpired;
        [DataMember] public bool CatchUp, OnBattery, Minimized, Wake, NetworkOnly;
        [DataMember] public bool WithoutLogon;        // auch ausführen, wenn niemand angemeldet ist (Passwort bei Windows hinterlegt)
        [DataMember] public bool Highest;             // mit höchsten Rechten
        [DataMember] public int TimeLimitHours;       // 0 = kein Limit
        [DataMember] public string Instances;         // IgnoreNew | Queue | StopExisting

        public static readonly string[] DayShort = { "Mo", "Di", "Mi", "Do", "Fr", "Sa", "So" };
        public static readonly string[] DayLong = { "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag", "Sonntag" };
        public static readonly string[] WeekNames = { "ersten", "zweiten", "dritten", "vierten", "letzten" };
        private static readonly string[] DayXml = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        private static readonly string[] MonthXml = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
        public const int LastDay = 32;

        public ScheduleSpec() { SetDefaults(); }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext c) { SetDefaults(); }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext c)
        {
            Name ??= ""; Kind ??= "Daily"; Date ??= ""; MonthDays ??= "1"; ValidFrom ??= ""; ValidUntil ??= ""; Instances ??= "IgnoreNew";
            if (Times == null || Times.Count == 0) Times = new List<string> { "22:00" };
            if (Days == null || Days.Length != 7) Days = new[] { true, true, true, true, true, false, false };
            if (Every < 1) Every = 1;
            if (MonthWeek < 1 || MonthWeek > 5) MonthWeek = 1;
        }

        private void SetDefaults()
        {
            Name = ""; Kind = "Daily"; Times = new List<string> { "22:00" };
            Days = new[] { true, true, true, true, true, false, false };
            Every = 1; Date = ""; MonthDays = "1"; MonthWeek = 1; DelayMinutes = 1;
            RepeatMinutes = 0; RepeatForHours = 0; ValidFrom = ""; ValidUntil = ""; DeleteWhenExpired = false;
            CatchUp = true; OnBattery = true; Minimized = true; Wake = false; NetworkOnly = false;
            WithoutLogon = false; Highest = false; TimeLimitHours = 0; Instances = "IgnoreNew";
        }

        /// <summary>Erste Uhrzeit (Kurzform für Zeitpläne mit nur einer Uhrzeit).</summary>
        public TimeSpan Time
        {
            get { var t = ParsedTimes(); return t.Count > 0 ? t[0] : new TimeSpan(22, 0, 0); }
            set { Times = new List<string> { Fmt(value) }; }
        }

        public bool UsesTime => Kind != "Logon" && Kind != "Boot" && Kind != "Drive";

        /// <summary>Ereignis „Laufwerk wurde eingehängt“: Windows protokolliert das für NTFS-Laufwerke im Systemprotokoll (Ntfs, Ereignis 98).</summary>
        public const string DriveEventQuery =
            "<QueryList><Query Id=\"0\" Path=\"System\"><Select Path=\"System\">*[System[Provider[@Name='Microsoft-Windows-Ntfs'] and EventID=98]]</Select></Query></QueryList>";

        private static string Fmt(TimeSpan t) => $"{(int)t.TotalHours:00}:{t.Minutes:00}";

        /// <summary>Uhrzeiten sortiert und ohne Doppelte.</summary>
        public List<TimeSpan> ParsedTimes()
        {
            var r = new List<TimeSpan>();
            foreach (var s in Times ?? new List<string>())
                if (TryParseTime(s, out var t) && !r.Contains(t)) r.Add(t);
            r.Sort();
            return r;
        }

        /// <summary>„12:00, 22:00“ → Liste. false, wenn ein Eintrag keine Uhrzeit ist.</summary>
        public static bool TryParseTimes(string text, out List<string> times)
        {
            times = new List<string>();
            foreach (var part in (text ?? "").Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.Equals("und", StringComparison.OrdinalIgnoreCase) || part.Equals("Uhr", StringComparison.OrdinalIgnoreCase)) continue;
                if (!TryParseTime(part, out var t)) return false;
                string f = Fmt(t);
                if (!times.Contains(f)) times.Add(f);
            }
            times.Sort(StringComparer.Ordinal);
            return times.Count > 0;
        }

        public static bool TryParseTime(string text, out TimeSpan t)
        {
            t = TimeSpan.Zero;
            var m = System.Text.RegularExpressions.Regex.Match((text ?? "").Trim(), @"^(\d{1,2})[:.]?(\d{2})$");
            if (!m.Success) return false;
            int h = int.Parse(m.Groups[1].Value), min = int.Parse(m.Groups[2].Value);
            if (h > 23 || min > 59) return false;
            t = new TimeSpan(h, min, 0);
            return true;
        }

        /// <summary>Datum aus „24.12.2026“, „24.12.26“ oder „2026-12-24“.</summary>
        public static bool TryParseDate(string text, out DateTime d)
        {
            return DateTime.TryParseExact((text ?? "").Trim(), new[] { "yyyy-MM-dd", "d.M.yyyy", "d.M.yy", "dd.MM.yyyy" },
                                          CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
        }

        public static string Iso(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public static string German(string iso) => TryParseDate(iso, out var d) ? d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : "";

        /// <summary>„1, 15, letzter“ → 1, 15, 32 (32 = letzter Tag des Monats).</summary>
        public static bool TryParseMonthDays(string text, out List<int> days)
        {
            days = new List<int>();
            foreach (var raw in (text ?? "").Split(new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string p = raw.Trim().TrimEnd('.').ToLowerInvariant();
                if (p == "und" || p == "tag") continue;
                int v;
                if (p == "l" || p.StartsWith("letzt") || p == "last" || p == "ultimo") v = LastDay;
                else if (!int.TryParse(p, out v) || v < 1 || v > 31) return false;
                if (!days.Contains(v)) days.Add(v);
            }
            days.Sort();
            return days.Count > 0;
        }

        private static string JoinUnd(IList<string> parts, Func<string, string> t = null) =>
            parts.Count <= 1 ? string.Concat(parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " " + (t == null ? "und" : t("und")) + " " + parts[parts.Count - 1];

        /// <summary>Lesbarer Text, z. B. „Mo, Mi, Fr um 22:00“ – steht auch in der Beschreibung der Aufgabe (immer deutsch,
        /// weil FromDescription ihn wieder liest).</summary>
        public string Describe() => Describe(s => s);

        /// <summary>Derselbe Text in der Sprache der Oberfläche.</summary>
        public string DescribeLocal() => Describe(L.T);

        private string Describe(Func<string, string> t)
        {
            string F(string pattern, object value) => t(pattern).Replace("{0}", Convert.ToString(value));     // kein string.Format: ein Sprachpaket könnte „{“ enthalten
            string Delay(int min) => min <= 0 ? "" : " " + (min == 1 ? t("(1 Minute verzögert)") : F("({0} Minuten verzögert)", min));
            string at = t("um") + " " + JoinUnd(ParsedTimes().Select(Fmt).ToList(), t);
            string text;
            switch (Kind)
            {
                case "Logon": text = t("Bei der Anmeldung") + Delay(DelayMinutes); break;
                case "Boot": text = t("Beim Systemstart") + Delay(DelayMinutes); break;
                case "Drive": text = t("Beim Anstecken eines Laufwerks") + Delay(DelayMinutes); break;
                case "Once": text = t("Einmalig am") + " " + German(Date) + " " + at; break;
                case "Weekly":
                    if (Days.All(d => d)) text = t("Täglich") + " " + at;
                    else if (Days.Take(5).All(d => d) && !Days[5] && !Days[6]) text = t("Montag bis Freitag") + " " + at;
                    else text = string.Join(", ", DayShort.Where((d, i) => Days[i]).Select(t)) + " " + at;
                    if (Every > 1) text += ", " + F("alle {0} Wochen", Every);
                    break;
                case "Monthly":
                    TryParseMonthDays(MonthDays, out var md);
                    var names = md.Select(d => d == LastDay ? t("letzten Tag") : d + ".").ToList();
                    text = t("Monatlich am") + " " + JoinUnd(names, t) + " " + at;
                    break;
                case "MonthlyDow":
                    text = t("Monatlich am") + " " + t(WeekNames[Math.Max(1, Math.Min(5, MonthWeek)) - 1]) + " " +
                           JoinUnd(DayLong.Where((d, i) => Days[i]).Select(t).ToList(), t) + " " + at;
                    break;
                default: text = (Every > 1 ? F("Alle {0} Tage", Every) : t("Täglich")) + " " + at; break;
            }
            if (UsesTime && RepeatMinutes > 0)
            {
                text += ", " + (RepeatMinutes % 60 == 0 ? (RepeatMinutes == 60 ? t("stündlich wiederholt") : F("alle {0} Stunden wiederholt", RepeatMinutes / 60))
                                                       : F("alle {0} Minuten wiederholt", RepeatMinutes));
                if (RepeatForHours > 0) text += " " + (RepeatForHours == 1 ? t("(1 Stunde lang)") : F("({0} Stunden lang)", RepeatForHours));
            }
            if (Kind != "Once")
            {
                if (ValidFrom.Length > 0) text += ", " + t("ab") + " " + German(ValidFrom);
                if (ValidUntil.Length > 0) text += ", " + t("bis") + " " + German(ValidUntil);
            }
            return text;
        }

        public string Validate() => Validate(DateTime.Now);

        public string Validate(DateTime now)
        {
            if (string.IsNullOrWhiteSpace(Name)) return "Bitte einen Namen für die Aufgabe angeben.";
            if (Name.IndexOfAny(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) >= 0)
                return "Der Name darf keines dieser Zeichen enthalten:  \\ / : * ? \" < > |";
            if (UsesTime && ParsedTimes().Count == 0) return "Bitte mindestens eine Uhrzeit angeben, z. B. 22:00.";
            if ((Kind == "Weekly" || Kind == "MonthlyDow") && !Days.Any(d => d)) return "Bitte mindestens einen Wochentag auswählen.";
            if (Kind == "Daily" && (Every < 1 || Every > 365)) return "„Alle N Tage“: bitte 1 bis 365 angeben.";
            if (Kind == "Weekly" && (Every < 1 || Every > 52)) return "„Alle N Wochen“: bitte 1 bis 52 angeben.";
            if (Kind == "Monthly" && !TryParseMonthDays(MonthDays, out _)) return "Bitte die Tage im Monat angeben, z. B. „1, 15“ oder „letzter“.";
            if (Kind == "Once")
            {
                if (!TryParseDate(Date, out var d)) return "Bitte ein Datum angeben, z. B. 24.12.2026.";
                if (d + ParsedTimes().Max() <= now) return "Der Zeitpunkt liegt in der Vergangenheit.";
            }
            if (Kind == "Boot" && !WithoutLogon)
                return "„Beim Systemstart“ ist noch niemand angemeldet. Bitte unter „Ausführung“ die Option „Auch ohne Anmeldung ausführen“ wählen.";
            if ((Kind == "Logon" || Kind == "Boot" || Kind == "Drive") && (DelayMinutes < 0 || DelayMinutes > 1440)) return "Verzögerung: bitte 0 bis 1440 Minuten angeben.";
            if (UsesTime && RepeatMinutes > 0)
            {
                int span = RepeatForHours > 0 ? RepeatForHours * 60 : 1440;
                if (RepeatMinutes >= span) return "Die Wiederholung muss kürzer sein als ihre Dauer.";
            }
            DateTime from = DateTime.MinValue, until = DateTime.MaxValue;
            if (ValidFrom.Length > 0 && !TryParseDate(ValidFrom, out from)) return "„Gültig ab“: bitte ein Datum angeben, z. B. 01.01.2027.";
            if (ValidUntil.Length > 0 && !TryParseDate(ValidUntil, out until)) return "„Gültig bis“: bitte ein Datum angeben, z. B. 31.12.2027.";
            if (ValidUntil.Length > 0 && until < now.Date) return "„Gültig bis“ liegt in der Vergangenheit.";
            if (ValidFrom.Length > 0 && ValidUntil.Length > 0 && until < from) return "„Gültig bis“ liegt vor „Gültig ab“.";
            if (TimeLimitHours < 0 || TimeLimitHours > 720) return "Zeitlimit: bitte 0 bis 720 Stunden angeben.";
            return null;
        }

        // ---------------------------------------------------------------------
        //  Termine berechnen (Vorschau „Nächste Läufe“ und Startdatum der Auslöser)
        // ---------------------------------------------------------------------
        private DateTime? From() => ValidFrom.Length > 0 && TryParseDate(ValidFrom, out var d) ? d : (DateTime?)null;
        private DateTime? Until() => ValidUntil.Length > 0 && TryParseDate(ValidUntil, out var d) ? d.AddDays(1).AddSeconds(-1) : (DateTime?)null;

        /// <summary>
        /// Erster Tag des Zeitplans. Bei „alle N Tage/Wochen“ bestimmt er den Rhythmus – deshalb gilt er dann für alle Uhrzeiten gemeinsam.
        /// </summary>
        private DateTime PhaseDate(DateTime now)
        {
            var times = ParsedTimes();
            DateTime day = now.Date;
            var vf = From();
            if (vf.HasValue && vf.Value > day) return vf.Value;
            return times.Count > 0 && day + times[0] <= now ? day.AddDays(1) : day;
        }

        private DateTime StartFor(TimeSpan t, DateTime now)
        {
            if (Kind == "Once") return (TryParseDate(Date, out var d) ? d : now.Date) + t;
            if (Every > 1 && (Kind == "Daily" || Kind == "Weekly")) return PhaseDate(now) + t;
            var vf = From();
            if (vf.HasValue && vf.Value > now.Date) return vf.Value + t;
            var s = now.Date + t;
            return s <= now ? s.AddDays(1) : s;
        }

        private static int Dow(DateTime d) => ((int)d.DayOfWeek + 6) % 7;          // Mo = 0

        private bool DayMatches(DateTime d, DateTime phase)
        {
            switch (Kind)
            {
                case "Daily": return Every <= 1 || (int)(d - phase).TotalDays % Every == 0;
                case "Weekly":
                    if (!Days[Dow(d)]) return false;
                    if (Every <= 1) return true;
                    DateTime w0 = phase.AddDays(-(int)phase.DayOfWeek), w = d.AddDays(-(int)d.DayOfWeek);   // Wochen beginnen sonntags (wie in Windows)
                    return (int)(w - w0).TotalDays / 7 % Every == 0;
                case "Monthly":
                    if (!TryParseMonthDays(MonthDays, out var md)) return false;
                    return md.Contains(d.Day) || (md.Contains(LastDay) && d.AddDays(1).Month != d.Month);
                case "MonthlyDow":
                    if (!Days[Dow(d)]) return false;
                    return MonthWeek >= 5 ? d.AddDays(7).Month != d.Month : (d.Day - 1) / 7 + 1 == MonthWeek;
                default: return false;
            }
        }

        /// <summary>Die nächsten Läufe nach „now“ (leer bei Anmeldung/Systemstart).</summary>
        public List<DateTime> NextRuns(DateTime now, int count)
        {
            var res = new List<DateTime>();
            var times = ParsedTimes();
            if (!UsesTime || times.Count == 0) return res;
            var until = Kind == "Once" ? null : Until();
            int span = RepeatForHours > 0 ? RepeatForHours * 60 : 1440;

            void AddDay(DateTime day)
            {
                foreach (var t in times)
                {
                    res.Add(day + t);
                    if (RepeatMinutes > 0)
                        for (int m = RepeatMinutes; m < span; m += RepeatMinutes) res.Add(day + t + TimeSpan.FromMinutes(m));
                }
            }

            if (Kind == "Once") { if (TryParseDate(Date, out var d)) AddDay(d); }
            else
            {
                DateTime phase = PhaseDate(now);
                var vf = From();
                DateTime first = Every > 1 && (Kind == "Daily" || Kind == "Weekly") ? phase : (vf.HasValue && vf.Value > now.Date ? vf.Value : now.Date);
                for (int i = 0; i < 3700 && res.Count(x => x > now) < count + times.Count * 2; i++)
                {
                    DateTime day = first.AddDays(i);
                    if (until.HasValue && day > until.Value) break;
                    if (DayMatches(day, phase)) AddDay(day);
                }
            }
            return res.Where(x => x > now && (!until.HasValue || x <= until.Value)).Distinct().OrderBy(x => x).Take(count).ToList();
        }

        /// <summary>Üblicher Abstand zwischen zwei Läufen in Tagen (0 = unregelmäßig) – für die Warnung „lange nicht gelaufen“.</summary>
        public int IntervalDays()
        {
            switch (Kind)
            {
                case "Daily": return Math.Max(1, Every);
                case "Weekly": return 7 * Math.Max(1, Every);
                case "Monthly": case "MonthlyDow": return 31;
                default: return 0;
            }
        }

        /// <summary>Zeitpläne, die mit 1.3–1.5 angelegt wurden, aus ihrer Beschreibung lesen („Mo, Mi, Fr um 22:00“).</summary>
        public static ScheduleSpec FromDescription(string name, string description)
        {
            var s = new ScheduleSpec { Name = name ?? "" };
            string d = (description ?? "").Trim();
            if (d.StartsWith("Bei der Anmeldung", StringComparison.OrdinalIgnoreCase)) { s.Kind = "Logon"; return s; }
            if (d.StartsWith("Beim Anstecken", StringComparison.OrdinalIgnoreCase)) { s.Kind = "Drive"; return s; }
            var m = System.Text.RegularExpressions.Regex.Match(d, @"um (\d{1,2}:\d{2})");
            if (m.Success && TryParseTime(m.Groups[1].Value, out var t)) s.Time = t;
            if (d.StartsWith("Montag bis Freitag", StringComparison.OrdinalIgnoreCase)) { s.Kind = "Weekly"; return s; }
            var days = DayShort.Select(x => System.Text.RegularExpressions.Regex.IsMatch(d, @"(^|[ ,])" + x + @"([ ,]|$)")).ToArray();
            if (days.Any(x => x)) { s.Kind = "Weekly"; s.Days = days; }
            return s;
        }

        // ---------------------------------------------------------------------
        //  XML für die Aufgabenplanung (Schema 1.2, ab Windows 7).
        //  Die Reihenfolge der Elemente entspricht dem, was Windows selbst exportiert.
        // ---------------------------------------------------------------------
        private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        private static string Stamp(DateTime d) => d.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        private static string B(bool v) => v ? "true" : "false";

        private List<XElement> BuildTriggers(string userId, DateTime now)
        {
            var list = new List<XElement>();
            var until = Kind == "Once" ? null : Until();
            XElement End() => until.HasValue ? new XElement(Ns + "EndBoundary", Stamp(until.Value)) : null;

            if (Kind == "Drive")
            {
                // Kurze Verzögerung, damit das Laufwerk nach dem Anstecken wirklich bereit ist
                var vf = From();
                list.Add(new XElement(Ns + "EventTrigger",
                    vf.HasValue ? new XElement(Ns + "StartBoundary", Stamp(vf.Value)) : null,
                    End(),
                    new XElement(Ns + "Enabled", "true"),
                    new XElement(Ns + "Subscription", DriveEventQuery),
                    new XElement(Ns + "Delay", DelayMinutes > 0 ? $"PT{DelayMinutes}M" : "PT10S")));
                return list;
            }
            if (Kind == "Logon" || Kind == "Boot")
            {
                var vf = From();
                var t = new XElement(Ns + (Kind == "Logon" ? "LogonTrigger" : "BootTrigger"),
                    vf.HasValue ? new XElement(Ns + "StartBoundary", Stamp(vf.Value)) : null,
                    End(),
                    new XElement(Ns + "Enabled", "true"),
                    Kind == "Logon" ? new XElement(Ns + "UserId", userId) : null,
                    DelayMinutes > 0 ? new XElement(Ns + "Delay", $"PT{DelayMinutes}M") : null);
                list.Add(t);
                return list;
            }

            XElement Repetition()
            {
                if (RepeatMinutes <= 0) return null;
                return new XElement(Ns + "Repetition",
                    new XElement(Ns + "Interval", $"PT{RepeatMinutes}M"),
                    new XElement(Ns + "Duration", RepeatForHours > 0 ? $"PT{RepeatForHours}H" : "P1D"),
                    new XElement(Ns + "StopAtDurationEnd", "false"));
            }

            foreach (var time in ParsedTimes())
            {
                XElement schedule = null;
                switch (Kind)
                {
                    case "Once": break;
                    case "Weekly":
                        schedule = new XElement(Ns + "ScheduleByWeek",
                            new XElement(Ns + "DaysOfWeek", DayXml.Where((d, i) => Days[i]).Select(d => new XElement(Ns + d))),
                            new XElement(Ns + "WeeksInterval", Math.Max(1, Every)));
                        break;
                    case "Monthly":
                        TryParseMonthDays(MonthDays, out var md);
                        schedule = new XElement(Ns + "ScheduleByMonth",
                            new XElement(Ns + "DaysOfMonth", md.Select(d => new XElement(Ns + "Day", d == LastDay ? "Last" : d.ToString(CultureInfo.InvariantCulture)))),
                            new XElement(Ns + "Months", MonthXml.Select(m => new XElement(Ns + m))));
                        break;
                    case "MonthlyDow":
                        schedule = new XElement(Ns + "ScheduleByMonthDayOfWeek",
                            new XElement(Ns + "Weeks", new XElement(Ns + "Week", MonthWeek >= 5 ? "Last" : MonthWeek.ToString(CultureInfo.InvariantCulture))),
                            new XElement(Ns + "DaysOfWeek", DayXml.Where((d, i) => Days[i]).Select(d => new XElement(Ns + d))),
                            new XElement(Ns + "Months", MonthXml.Select(m => new XElement(Ns + m))));
                        break;
                    default:
                        schedule = new XElement(Ns + "ScheduleByDay", new XElement(Ns + "DaysInterval", Math.Max(1, Every)));
                        break;
                }
                list.Add(new XElement(Ns + (Kind == "Once" ? "TimeTrigger" : "CalendarTrigger"),
                    Repetition(),
                    new XElement(Ns + "StartBoundary", Stamp(StartFor(time, now))),
                    End(),
                    new XElement(Ns + "Enabled", "true"),
                    schedule));
            }
            return list;
        }

        public string BuildXml(string exe, string arguments, string workDir, string userId, DateTime now)
        {
            bool expires = DeleteWhenExpired && Kind != "Once" && Until().HasValue;
            var doc = new XDocument(
                new XElement(Ns + "Task", new XAttribute("version", "1.2"),
                    new XElement(Ns + "RegistrationInfo",
                        new XElement(Ns + "Author", "HPC CopySync"),
                        new XElement(Ns + "Description", Describe())),
                    new XElement(Ns + "Triggers", BuildTriggers(userId, now)),
                    new XElement(Ns + "Principals",
                        new XElement(Ns + "Principal", new XAttribute("id", "Author"),
                            new XElement(Ns + "UserId", userId),
                            new XElement(Ns + "LogonType", WithoutLogon ? "Password" : "InteractiveToken"),
                            new XElement(Ns + "RunLevel", Highest ? "HighestAvailable" : "LeastPrivilege"))),
                    new XElement(Ns + "Settings",
                        new XElement(Ns + "MultipleInstancesPolicy", Instances == "Queue" || Instances == "StopExisting" ? Instances : "IgnoreNew"),
                        new XElement(Ns + "DisallowStartIfOnBatteries", B(!OnBattery)),
                        new XElement(Ns + "StopIfGoingOnBatteries", "false"),
                        new XElement(Ns + "AllowHardTerminate", "true"),
                        new XElement(Ns + "StartWhenAvailable", B(CatchUp)),
                        new XElement(Ns + "RunOnlyIfNetworkAvailable", B(NetworkOnly)),
                        new XElement(Ns + "IdleSettings",
                            new XElement(Ns + "StopOnIdleEnd", "false"),
                            new XElement(Ns + "RestartOnIdle", "false")),
                        new XElement(Ns + "AllowStartOnDemand", "true"),
                        new XElement(Ns + "Enabled", "true"),
                        new XElement(Ns + "Hidden", "false"),
                        new XElement(Ns + "RunOnlyIfIdle", "false"),
                        new XElement(Ns + "WakeToRun", B(Wake)),
                        // Das Zeitlimit setzt HPC CopySync selbst durch (sauberes Anhalten mit Protokoll); Windows greift erst 30 Minuten später hart ein.
                        new XElement(Ns + "ExecutionTimeLimit", TimeLimitHours > 0 ? $"PT{TimeLimitHours}H30M" : "PT0S"),
                        expires ? new XElement(Ns + "DeleteExpiredTaskAfter", "PT0S") : null,
                        new XElement(Ns + "Priority", "7")),
                    new XElement(Ns + "Actions", new XAttribute("Context", "Author"),
                        new XElement(Ns + "Exec",
                            new XElement(Ns + "Command", exe),
                            new XElement(Ns + "Arguments", arguments),
                            new XElement(Ns + "WorkingDirectory", workDir)))));

            var sb = new StringBuilder();
            using (var w = XmlWriter.Create(new StringWriter(sb), new XmlWriterSettings { Indent = true, Encoding = Encoding.Unicode }))
                doc.Save(w);
            return sb.ToString();   // StringWriter → Deklaration „utf-16“, passt zu Encoding.Unicode beim Speichern
        }
    }

    // =========================================================================
    //  Alles, was zu einer Aufgabe gehört: Zeitplan + Optionen, die HPC CopySync beim Lauf selbst umsetzt.
    //  Liegt als  <Name>.aufgabe.json  neben dem Profil der Aufgabe.
    // =========================================================================
    [DataContract]
    public sealed class TaskOptions
    {
        [DataMember] public ScheduleSpec Spec;
        [DataMember] public List<string> Profiles;
        [DataMember] public bool StopOnError;         // Warteschlange: bei Fehler anhalten
        [DataMember] public string User;              // Konto, unter dem die Aufgabe läuft (nur zur Anzeige)
        // Bedingungen
        [DataMember] public int WaitMinutes;          // so lange auf Quelle und Ziel warten (0 = nicht warten)
        [DataMember] public int MinFreeGB;            // mindestens so viel Platz im Ziel (0 = nicht prüfen)
        // Ausführung
        [DataMember] public int RetryCount;           // bei Fehler so oft wiederholen
        [DataMember] public int RetryMinutes;         // … mit diesem Abstand
        // Vor und nach dem Lauf
        [DataMember] public string PreCommand, PostCommand;
        [DataMember] public bool PreMustSucceed;
        [DataMember] public string AfterAction;       // None | Shutdown | Sleep | Hibernate | Lock | Logoff
        [DataMember] public bool AfterOnlyOk;
        [DataMember] public int KeepDays;             // Protokolle/Berichte dieser Aufgabe so lange aufheben (0 = immer)
        // Meldungen
        [DataMember] public string Notify;            // Off | Error | Always
        [DataMember] public bool StayOpenOnError, EventLog, WarnOnStart;
        [DataMember] public string MailWhen;          // Bericht per E-Mail: Off | Error | Always
        [DataMember] public string MailTo;            // Empfänger, getrennt durch ; oder ,
        [DataMember] public string MailAttach;        // Anhang der E-Mail: Html | Pdf | Both
        // Bericht
        [DataMember] public string ReportWhat;        // nach jedem Lauf speichern: "" (keiner) | Html | Pdf | Both
        [DataMember] public string ReportDir;         // Ordner dafür ("" = Berichtordner des Profils)

        public static readonly (string Key, string Text)[] AfterItems =
        {
            ("None", "Nichts tun"), ("Shutdown", "Computer herunterfahren"), ("Sleep", "Energie sparen"),
            ("Hibernate", "Ruhezustand"), ("Lock", "Computer sperren"), ("Logoff", "Abmelden"),
        };

        public TaskOptions() { SetDefaults(); }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext c) { SetDefaults(); }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext c)
        {
            Spec ??= new ScheduleSpec(); Profiles ??= new List<string>(); User ??= "";
            PreCommand ??= ""; PostCommand ??= ""; AfterAction ??= "None"; Notify ??= "Error"; MailWhen ??= "Off"; MailTo ??= "";
            MailAttach ??= "Html"; ReportWhat ??= ""; ReportDir ??= "";
        }

        private void SetDefaults()
        {
            Spec = new ScheduleSpec(); Profiles = new List<string>(); StopOnError = false; User = "";
            WaitMinutes = 0; MinFreeGB = 0; RetryCount = 0; RetryMinutes = 10;
            PreCommand = ""; PostCommand = ""; PreMustSucceed = true; AfterAction = "None"; AfterOnlyOk = true; KeepDays = 90;
            Notify = "Error"; StayOpenOnError = false; EventLog = false; WarnOnStart = true; MailWhen = "Off"; MailTo = "";
            MailAttach = "Html"; ReportWhat = ""; ReportDir = "";
        }

        /// <summary>Formate zu „Html“, „Pdf“ oder „Both“ – in dieser Reihenfolge („“ = keins).</summary>
        public static List<string> Formats(string what)
        {
            var l = new List<string>();
            if (what == "Html" || what == "Both") l.Add("Html");
            if (what == "Pdf" || what == "Both") l.Add("Pdf");
            return l;
        }

        public static string SafeName(string name)
        {
            name ??= "";
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            foreach (char c in "\\/:*?\"<>|") name = name.Replace(c, '_');
            name = name.Trim().Trim('.');
            return name.Length == 0 ? "Auftrag" : name;
        }

        public static string FileFor(string dir, string taskName) => Path.Combine(dir, SafeName(taskName) + ".aufgabe.json");
        public static string HistoryFor(string dir, string taskName) => Path.Combine(dir, SafeName(taskName) + ".verlauf.json");

        /// <summary>null, wenn es für die Aufgabe (noch) keine Optionsdatei gibt oder sie nicht lesbar ist.</summary>
        public static TaskOptions Load(string dir, string taskName)
        {
            try
            {
                string f = FileFor(dir, taskName);
                if (!File.Exists(f)) return null;
                using var fs = File.OpenRead(f);
                return (TaskOptions)new DataContractJsonSerializer(typeof(TaskOptions)).ReadObject(fs);
            }
            catch (Exception dx) { Diag.Ignored(dx); return null; }
        }

        /// <summary>Die Optionsdatei als Bytes – genau so wird sie gespeichert (und für das Siegel verwendet).</summary>
        public byte[] ToBytes()
        {
            using var ms = new MemoryStream();
            using (var w = JsonReaderWriterFactory.CreateJsonWriter(ms, new UTF8Encoding(false), false, true, "  "))
                new DataContractJsonSerializer(typeof(TaskOptions)).WriteObject(w, this);
            return ms.ToArray();
        }

        public void Save(string dir, byte[] bytes = null)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(FileFor(dir, Spec.Name), bytes ?? ToBytes());
        }

        /// <summary>
        /// Siegel einer Aufgabe mit höchsten Rechten: SHA-256 über Profil(e) und Optionsdatei. Es steht in den Argumenten der
        /// Aufgabe (nur mit Administratorrechten änderbar) und wird beim Start geprüft. So kann kein Programm ohne
        /// Administratorrechte über die Dateien im Benutzerprofil bestimmen, was die Aufgabe mit höchsten Rechten ausführt.
        /// </summary>
        public static string Seal(IEnumerable<string> profiles, byte[] options)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            using var ms = new MemoryStream();
            void Add(byte[] b) { ms.Write(BitConverter.GetBytes(b.Length), 0, 4); ms.Write(b, 0, b.Length); }
            foreach (string f in profiles) Add(File.ReadAllBytes(f));
            Add(options);
            return string.Concat(sha.ComputeHash(ms.ToArray()).Select(x => x.ToString("x2")));
        }

        /// <summary>Siegel aus den Dateien, wie sie jetzt auf dem Datenträger liegen.</summary>
        public static string SealOnDisk(string dir, string taskName, IEnumerable<string> profiles) =>
            Seal(profiles, File.ReadAllBytes(FileFor(dir, taskName)));

        public TaskOptions Clone()
        {
            using var ms = new MemoryStream();
            var ser = new DataContractJsonSerializer(typeof(TaskOptions));
            ser.WriteObject(ms, this);
            ms.Position = 0;
            return (TaskOptions)ser.ReadObject(ms);
        }
    }

    // =========================================================================
    //  Verlauf einer Aufgabe (<Name>.verlauf.json) – die letzten 200 Läufe
    // =========================================================================
    [DataContract]
    public sealed class TaskRun
    {
        [DataMember] public string Start;             // yyyy-MM-dd HH:mm:ss
        [DataMember] public int Seconds, ExitCode, Attempt;
        [DataMember] public string Status, Log, Report;
        [DataMember] public string Report2;           // zweiter Bericht, wenn HTML und PDF gespeichert wurden
        [DataMember] public long Copied, Bytes, Failed;
        [DataMember] public bool DryRun;

        public bool Ok => ExitCode >= 0 && ExitCode < 8;
        public DateTime StartTime => DateTime.TryParseExact(Start ?? "", "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateTime.MinValue;
    }

    [DataContract]
    public sealed class TaskHistory
    {
        [DataMember] public List<TaskRun> Runs = new List<TaskRun>();
        public const int Max = 200;

        /// <summary>
        /// Nur Protokolle und Berichte aus dem Verlauf öffnen oder löschen. Die Verlaufsdatei liegt im Benutzerprofil
        /// und könnte verändert worden sein – ein beliebiger Pfad darin soll nichts anrichten.
        /// </summary>
        public static bool IsOutputFile(string f)
        {
            if (string.IsNullOrWhiteSpace(f)) return false;
            try { string e = Path.GetExtension(f).ToLowerInvariant(); return e == ".log" || e == ".txt" || e == ".html" || e == ".htm" || e == ".pdf"; }
            catch (Exception dx) { Diag.Ignored(dx); return false; }
        }

        public static TaskHistory Load(string file)
        {
            try
            {
                if (!File.Exists(file)) return new TaskHistory();
                using var fs = File.OpenRead(file);
                var h = (TaskHistory)new DataContractJsonSerializer(typeof(TaskHistory)).ReadObject(fs);
                h.Runs ??= new List<TaskRun>();
                return h;
            }
            catch (Exception dx) { Diag.Ignored(dx); return new TaskHistory(); }
        }

        public static void Append(string file, TaskRun run)
        {
            var h = Load(file);
            h.Runs.Add(run);
            if (h.Runs.Count > Max) h.Runs.RemoveRange(0, h.Runs.Count - Max);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            using var fs = File.Create(file);
            new DataContractJsonSerializer(typeof(TaskHistory)).WriteObject(fs, h);
        }

        public TaskRun Last => Runs.Count > 0 ? Runs[Runs.Count - 1] : null;
        public TaskRun LastOk => Runs.LastOrDefault(r => r.Ok && !r.DryRun);
    }

    // =========================================================================
    //  Eine geplante Aufgabe (aus „schtasks /Query“)
    // =========================================================================
    public sealed class PlannedTask
    {
        public string FullName, Name, NextRun, Status, LastRun, LastResult, Command, Schedule, State, RunAs;

        /// <summary>Aufgabe ist deaktiviert (pausiert). Die Texte von schtasks sind sprachabhängig – Deutsch und Englisch werden erkannt.</summary>
        public bool Disabled => Starts(State, "Deak", "Disab") || Starts(Status, "Deak", "Disab");
        public bool Running => (LastResult ?? "").Trim() == "267009" || Starts(Status, "Wird ausgef", "Running", "Wird gerade");

        private static bool Starts(string s, params string[] prefixes) =>
            prefixes.Any(p => (s ?? "").Trim().StartsWith(p, StringComparison.OrdinalIgnoreCase));

        public DateTime? LastRunTime()
        {
            string t = ShortTime(LastRun);
            return DateTime.TryParseExact(t, "dd.MM.yyyy  HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateTime?)null;
        }

        public bool ResultFailed
        {
            get { return long.TryParse((LastResult ?? "").Trim(), out long c) && c >= 8 && c <= 16; }
        }

        /// <summary>Zeitpunkt aus schtasks kürzen (ohne Sekunden); „nie“ (1999) und „N/A“ werden zu „–“.</summary>
        public static string ShortTime(string s)
        {
            s = (s ?? "").Trim();
            var de = CultureInfo.GetCultureInfo("de-DE");
            var cultures = System.Text.RegularExpressions.Regex.IsMatch(s, @"^\d{1,2}\.\d{1,2}\.\d{4}")
                ? new[] { de } : new[] { CultureInfo.CurrentCulture, CultureInfo.InvariantCulture };
            foreach (var c in cultures)
                if (DateTime.TryParse(s, c, DateTimeStyles.AllowWhiteSpaces, out var d))
                    return d.Year < 2000 ? "–" : d.ToString("dd.MM.yyyy  HH:mm", CultureInfo.InvariantCulture);
            return s.Length == 0 || !s.Any(char.IsDigit) ? "–" : s;
        }

        /// <summary>„Letztes Ergebnis“ lesbar machen (robocopy-Codes bzw. Codes der Aufgabenplanung).</summary>
        public string ResultText()
        {
            string r = (LastResult ?? "").Trim();
            if (!long.TryParse(r, out long code))
            {
                if (r.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
                    long.TryParse(r.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long hx)) code = hx;
                else return r.Length == 0 ? "–" : r;
            }
            if (code == 267011) return "noch nie gelaufen";
            if (code == 267009) return "läuft gerade";
            if (code == 267014) return "abgebrochen";
            if (code >= 0 && code <= 7) return code == 0 ? "OK – nichts zu tun" : $"OK (Code {code})";
            if (code >= 8 && code <= 16) return $"Fehler (Code {code})";
            return $"Code {code}";
        }

        public bool ResultOk
        {
            get { return long.TryParse((LastResult ?? "").Trim(), out long c) && c >= 0 && c <= 7; }
        }

        /// <summary>Die Profil-Dateien aus der Befehlszeile der Aufgabe.</summary>
        public List<string> Profiles()
        {
            var args = CommandParser.SplitArgs(Command ?? "");
            return args.Where(a => a.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && !a.StartsWith("/aufgabe:", StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    // =========================================================================
    //  schtasks.exe aufrufen
    // =========================================================================
    public static class SchTasks
    {
        public const string Folder = @"\HPC CopySync\";
        /// <summary>Ordner der Aufgabenplanung bis Version 1.9. Aufgaben darin laufen weiter und werden weiter angezeigt;
        /// beim nächsten Speichern ziehen sie in den neuen Ordner um.</summary>
        public const string LegacyFolder = @"\" + AppPaths.LegacyName + @"\";
        public static readonly string[] Folders = { Folder, LegacyFolder };
        public static readonly string Exe = Path.Combine(Environment.SystemDirectory, "schtasks.exe");

        public static (int code, string output) Run(params string[] args)
        {
            var psi = new ProcessStartInfo(Exe, Robo.FormatArgs(args))
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
                StandardOutputEncoding = Robo.OemEncoding(), StandardErrorEncoding = Robo.OemEncoding()
            };
            using (var p = Process.Start(psi))
            {
                try { p.StandardInput.Close(); } catch (Exception dx) { Diag.Ignored(dx); }        // Rückfragen (z. B. nach einem Kennwort) sollen scheitern statt hängen
                var err = p.StandardError.ReadToEndAsync();
                string o = p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit(60000)) { try { p.Kill(); } catch (Exception dx) { Diag.Ignored(dx); } return (-1, "Die Aufgabenplanung antwortet nicht."); }
                string e = err.Result;
                return (p.ExitCode, (o + "\n" + e).Trim());
            }
        }

        /// <summary>
        /// Legt die Aufgabe an (überschreibt eine gleichnamige). Rückgabe: null oder Fehlermeldung.
        /// Mit Kennwort („auch ohne Anmeldung ausführen“) geht die Anmeldung direkt an die Aufgabenplanung – HPC CopySync speichert sie nicht.
        /// </summary>
        public static string Create(string name, string xml, string user = null, string password = null)
        {
            if (password != null)
            {
                try
                {
                    string r = CreateWithPassword(name, xml, user, password);
                    if (r != NoCom) return r;
                }
                catch (Exception ex) when (IsComMissing(ex)) { }
                catch (Exception ex) { return CleanComMessage(ex); }
            }
            // Unter Windows nie das Kennwort auf einer Befehlszeile übergeben (es wäre für andere Programme sichtbar)
            if (password != null && Environment.OSVersion.Platform == PlatformID.Win32NT)
                return "Die Windows-Aufgabenplanung ist auf diesem Computer nicht direkt erreichbar. Eine Aufgabe mit Kennwort lässt sich so nicht sicher anlegen – bitte „Auch ohne Anmeldung ausführen“ abschalten oder die Aufgabenplanung von Windows prüfen.";
            string tmp = Path.Combine(Path.GetTempPath(), "HPC-CopySync-Aufgabe-" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(tmp, xml, Encoding.Unicode);
                var args = new List<string> { "/Create", "/TN", Folder + name, "/XML", tmp, "/F" };
                if (password != null) { args.Add("/RU"); args.Add(user); args.Add("/RP"); args.Add(password); }
                var (code, output) = Run(args.ToArray());
                return code == 0 ? null : (output.Length > 0 ? output : "schtasks meldet Code " + code);
            }
            finally { try { File.Delete(tmp); } catch (Exception dx) { Diag.Ignored(dx); } }
        }

        private const string NoCom = "\u0001";
        private static bool IsComMissing(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
                if (e is NotImplementedException || e is PlatformNotSupportedException || e is TypeLoadException || e is MissingMethodException ||
                    e is FileNotFoundException || e.GetType().Name == "RuntimeBinderException") return true;
            return false;
        }

        private static string CleanComMessage(Exception ex)
        {
            string m = (ex.InnerException ?? ex).Message.Trim();
            int i = m.IndexOf("(Exception from HRESULT", StringComparison.OrdinalIgnoreCase);
            if (i < 0) i = m.IndexOf("(Ausnahme von HRESULT", StringComparison.OrdinalIgnoreCase);
            return i > 0 ? m.Substring(0, i).Trim() : m;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string CreateWithPassword(string name, string xml, string user, string password)
        {
            var type = Type.GetTypeFromProgID("Schedule.Service");
            if (type == null) return NoCom;
            dynamic svc = Activator.CreateInstance(type);
            svc.Connect();
            dynamic folder;
            try { folder = svc.GetFolder(Folder.TrimEnd('\\')); }
            catch { folder = svc.GetFolder("\\").CreateFolder(Folder.Trim('\\')); }
            folder.RegisterTask(name, xml, 6, user, password, 1);          // 6 = anlegen oder aktualisieren, 1 = Anmeldung mit Kennwort
            return null;
        }

        /// <summary>Aufgabe pausieren bzw. wieder aktivieren.</summary>
        public static string SetEnabled(string fullName, bool enabled)
        {
            var (code, output) = Run("/Change", "/TN", fullName, enabled ? "/ENABLE" : "/DISABLE");
            return code == 0 ? null : (output.Length > 0 ? output : "schtasks meldet Code " + code);
        }

        /// <summary>Laufende Aufgabe beenden.</summary>
        public static string End(string fullName)
        {
            var (code, output) = Run("/End", "/TN", fullName);
            return code == 0 ? null : (output.Length > 0 ? output : "schtasks meldet Code " + code);
        }

        public static string Delete(string fullName)
        {
            var (code, output) = Run("/Delete", "/TN", fullName, "/F");
            return code == 0 ? null : output;
        }

        public static string RunNow(string fullName)
        {
            var (code, output) = Run("/Run", "/TN", fullName);
            return code == 0 ? null : output;
        }

        /// <summary>Alle Aufgaben im Ordner „\HPC CopySync\“. Spalten von „/V“ werden nach Position gelesen (sprachunabhängig).</summary>
        public static List<PlannedTask> Query()
        {
            var (code, output) = Run("/Query", "/FO", "CSV", "/V", "/NH");
            if (code != 0 && !Folders.Any(fo => output.IndexOf(fo, StringComparison.OrdinalIgnoreCase) >= 0))
                throw new InvalidOperationException(output.Length > 0 ? output : "schtasks meldet Code " + code);
            return ParseQuery(output);
        }

        public static List<PlannedTask> ParseQuery(string csv)
        {
            var list = new List<PlannedTask>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in (csv ?? "").Split('\n'))
            {
                var f = SplitCsv(line.TrimEnd('\r'));
                if (f.Count < 9) continue;
                string full = f[1];
                string fo = Folders.FirstOrDefault(x => full.StartsWith(x, StringComparison.OrdinalIgnoreCase));
                if (fo == null || !seen.Add(full)) continue;
                list.Add(new PlannedTask
                {
                    FullName = full, Name = full.Substring(fo.Length),
                    NextRun = f[2], Status = f[3], LastRun = f[5], LastResult = f[6], Command = f[8],
                    Schedule = f.Count > 10 ? f[10] : "", State = f.Count > 11 ? f[11] : "", RunAs = f.Count > 14 ? f[14] : ""
                });
            }
            // Gibt es eine Aufgabe nach dem Umzug in beiden Ordnern, zählt die im neuen
            var current = new HashSet<string>(list.Where(t => t.FullName.StartsWith(Folder, StringComparison.OrdinalIgnoreCase)).Select(t => t.Name), StringComparer.OrdinalIgnoreCase);
            list.RemoveAll(t => !t.FullName.StartsWith(Folder, StringComparison.OrdinalIgnoreCase) && current.Contains(t.Name));
            return list.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static List<string> SplitCsv(string line)
        {
            var r = new List<string>();
            if (string.IsNullOrEmpty(line)) return r;
            var sb = new StringBuilder();
            bool q = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (q)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else if (c == '"') q = false;
                    else sb.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { r.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            r.Add(sb.ToString());
            return r;
        }

        /// <summary>
        /// Stellt alle Aufgaben im Ordner „\HPC CopySync\“, die eine andere HPC-CopySync.exe starten (z. B. aus „Downloads“),
        /// auf diese exe um. Nutzt die COM-Schnittstelle der Aufgabenplanung – Zeitplan, Benutzer und Optionen bleiben unverändert.
        /// </summary>
        public static (int changed, string error) Retarget(string exe)
        {
            try
            {
                var type = Type.GetTypeFromProgID("Schedule.Service");
                if (type == null) return (0, "Die Aufgabenplanung ist nicht verfügbar.");
                dynamic svc = Activator.CreateInstance(type);
                svc.Connect();
                string target = Path.GetFullPath(exe), targetDir = Path.GetDirectoryName(target);
                int n = 0;
                var errors = new List<string>();
                foreach (string fo in Folders)
                {
                dynamic folder;
                try { folder = svc.GetFolder(fo.TrimEnd('\\')); }
                catch { continue; }                                    // Ordner gibt es nicht – nichts zu tun
                foreach (dynamic task in folder.GetTasks(1))           // 1 = auch versteckte
                {
                    string name = task.Name;
                    try
                    {
                        dynamic def = task.Definition;
                        bool changed = false;
                        foreach (dynamic action in def.Actions)
                        {
                            if ((int)action.Type != 0) continue;       // nur „Programm starten“
                            string path = ((string)action.Path ?? "").Trim().Trim('"');
                            string file = Path.GetFileName(path);
                            if (!(file.StartsWith("HPC-CopySync", StringComparison.OrdinalIgnoreCase) || file.StartsWith("HPC-TrueCopy", StringComparison.OrdinalIgnoreCase)) ||
                                !file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                            if (file.IndexOf("Setup", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            if (string.Equals(SafeFull(path), target, StringComparison.OrdinalIgnoreCase)) continue;
                            string oldDir = Path.GetDirectoryName(SafeFull(path)) ?? "";
                            action.Path = target;
                            string wd = ((string)action.WorkingDirectory ?? "").Trim().Trim('"');
                            if (wd.Length == 0 || string.Equals(wd.TrimEnd('\\'), oldDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                                action.WorkingDirectory = targetDir;
                            changed = true;
                        }
                        if (!changed) continue;
                        folder.RegisterTaskDefinition(name, def, 6, null, null, def.Principal.LogonType);   // 6 = anlegen oder aktualisieren
                        n++;
                    }
                    catch (Exception ex) { errors.Add(name + ": " + ex.Message); }
                }
                }
                return (n, errors.Count > 0 ? string.Join("\n", errors) : null);
            }
            catch (Exception ex) { return (0, ex.Message); }
        }

        private static string SafeFull(string p) { try { return Path.GetFullPath(p); } catch (Exception dx) { Diag.Ignored(dx); return p; } }

        /// <summary>Ein Pfad mit Laufwerksbuchstaben, der ein Netzlaufwerk ist – in geplanten Aufgaben oft nicht verbunden.</summary>
        public static bool IsMappedNetworkDrive(string path)
        {
            try
            {
                if (path == null || path.Length < 2 || path[1] != ':') return false;
                return new DriveInfo(path.Substring(0, 2)).DriveType == DriveType.Network;
            }
            catch (Exception dx) { Diag.Ignored(dx); return false; }
        }
    }

    // =========================================================================
    //  Warteschlange (wird in %APPDATA%\HPC CopySync\warteschlange.json gemerkt)
    // =========================================================================
    [DataContract]
    public sealed class QueueFile
    {
        [DataMember] public List<string> Profiles = new List<string>();
        [DataMember] public bool StopOnError;

        public static QueueFile Load(string path)
        {
            try
            {
                using var fs = File.OpenRead(path);
                var q = (QueueFile)new DataContractJsonSerializer(typeof(QueueFile)).ReadObject(fs);
                q.Profiles = (q.Profiles ?? new List<string>()).Select(AppPaths.Fix).ToList();
                return q;
            }
            catch (Exception dx) { Diag.Ignored(dx); return new QueueFile(); }
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var fs = File.Create(path);
            new DataContractJsonSerializer(typeof(QueueFile)).WriteObject(fs, this);
        }
    }
}
