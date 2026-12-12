using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RobocopyUI
{
    // =========================================================================
    //  Sprachen (neu in 1.7)
    //  Die Texte im Programm sind deutsch. Ein Sprachpaket ist eine JSON-Datei, die
    //  deutsche Texte ihren Übersetzungen zuordnet:
    //      { "Sprache": "English", "Code": "en", "Texte": { "Starten": "Start", ">>> Dauer: {0}": ">>> Duration: {0}" } }
    //  {0}, {1} … stehen für eingesetzte Werte (Zahlen, Pfade). Was im Paket fehlt, bleibt deutsch.
    //  Pakete: eingebaut (Ressource *.lang.json), im Ordner „Sprachen“ neben der exe
    //  und in %AppData%\HPC CopySync\Sprachen.
    // =========================================================================
    internal static class L
    {
        public sealed class Pack
        {
            public string Code, Name, File, Resource;
            public override string ToString() => Name;
        }

        public static string Code { get; private set; } = "de";
        public static bool Active { get; private set; }

        /// <summary>Für Wochentags- und Monatsnamen in Datumsangaben; Zahlen und Datumsformat bleiben deutsch.</summary>
        public static System.Globalization.CultureInfo Culture
        {
            get
            {
                if (Active) try { return System.Globalization.CultureInfo.GetCultureInfo(Code); } catch (Exception dx) { Diag.Ignored(dx); }
                return System.Globalization.CultureInfo.GetCultureInfo("de-DE");
            }
        }

        private static Dictionary<string, string> exact = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> cache = new Dictionary<string, string>();
        private static List<(Regex rx, string hint, string to)> patterns = new List<(Regex, string, string)>();
        private static readonly Regex Hole = new Regex(@"\\\{(\d+)}");
        private static readonly Regex Counted = new Regex(@"^([\d.,]+) (\p{L}.*)$");

        public static string UserDir => AppPaths.Languages;
        private static string ExeDir => Path.Combine(Path.GetDirectoryName(Application.ExecutablePath) ?? ".", "Sprachen");

        /// <summary>Übersetzt einen deutschen Text. Ohne Sprachpaket oder ohne Eintrag: unverändert.</summary>
        public static string T(string s)
        {
            if (!Active || string.IsNullOrEmpty(s)) return s;
            if (exact.TryGetValue(s, out string t)) return t;
            lock (cache)
            {
                if (cache.TryGetValue(s, out t)) return t;
                t = Lookup(s);
                if (missFile != null && t == s) Miss(s);
                if (cache.Count > 6000) cache.Clear();
                cache[s] = t;
                return t;
            }
        }

        private static string Lookup(string s)
        {
            // Leerraum am Rand zählt nicht („    z. B. …“, „Text  “)
            string core = s.Trim();
            if (core.Length == 0) return s;
            if (core.Length != s.Length)
            {
                int lead = s.Length - s.TrimStart().Length;
                return s.Substring(0, lead) + T(core) + s.Substring(lead + core.Length);
            }
            if (s.Length <= 1200)
                foreach (var (rx, hint, to) in patterns)
                {
                    if (hint.Length > 0 && s.IndexOf(hint, StringComparison.Ordinal) < 0) continue;
                    Match m;
                    try { m = rx.Match(s); } catch (RegexMatchTimeoutException) { continue; }     // Muster eines fremden Sprachpakets darf nichts aufhalten
                    if (!m.Success) continue;
                    string r = to;
                    for (int i = 1; i < m.Groups.Count; i++)
                        r = r.Replace("{" + (i - 1) + "}", Part(m.Groups[i].Value));
                    return r;
                }
            // mehrzeilige Texte: Zeile für Zeile
            if (s.IndexOf('\n') >= 0)
            {
                var lines = s.Split('\n');
                bool any = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].TrimEnd('\r');
                    string tr = line.Trim().Length == 0 ? line : T(line);
                    if (!ReferenceEquals(tr, line) && tr != line) any = true;
                    lines[i] = tr;
                }
                if (any) return string.Join("\n", lines);
                return s;
            }
            // Aufzählungen: „a  ·  b“ sowie „A, b, c.“ – jedes Glied für sich
            if (s.IndexOf(Dot, StringComparison.Ordinal) > 0)
            {
                var parts = s.Split(new[] { Dot }, StringSplitOptions.None);
                var tr = parts.Select(p => T(p)).ToArray();
                if (!tr.SequenceEqual(parts)) return string.Join(Dot, tr);
                return s;
            }
            if (s.Length <= 400 && (s.IndexOf(", ", StringComparison.Ordinal) > 0 || (s.Length > 4 && s.EndsWith(".", StringComparison.Ordinal))))
            {
                bool period = s.EndsWith(".", StringComparison.Ordinal);
                var parts = (period ? s.Substring(0, s.Length - 1) : s).Split(new[] { ", " }, StringSplitOptions.None);
                var tr = new string[parts.Length];
                bool all = true;
                for (int i = 0; i < parts.Length && all; i++)
                {
                    string p = parts[i], r = Piece(p);
                    if (r == null && i == 0 && p.Length > 1 && char.IsUpper(p[0]))
                    {
                        r = Piece(char.ToLowerInvariant(p[0]) + p.Substring(1));
                        if (r != null && r.Length > 0) r = char.ToUpperInvariant(r[0]) + r.Substring(1);
                    }
                    if (r != null && i == 0 && r.Length > 0 && char.IsUpper(p[0])) r = char.ToUpperInvariant(r[0]) + r.Substring(1);
                    tr[i] = r;
                    all = r != null;
                }
                if (all) return string.Join(", ", tr) + (period ? "." : "");
            }
            return s;
        }

        private const string Dot = "  ·  ";

        /// <summary>Ein Glied einer Aufzählung: genauer Eintrag oder Muster – sonst null.</summary>
        private static string Piece(string p)
        {
            if (exact.TryGetValue(p, out string t)) return t;
            foreach (var (rx, hint, to) in patterns)
            {
                if (hint.Length > 0 && p.IndexOf(hint, StringComparison.Ordinal) < 0) continue;
                Match m;
                try { m = rx.Match(p); } catch (RegexMatchTimeoutException) { continue; }     // Muster eines fremden Sprachpakets darf nichts aufhalten
                if (!m.Success) continue;
                string r = to;
                for (int i = 1; i < m.Groups.Count; i++) r = r.Replace("{" + (i - 1) + "}", Part(m.Groups[i].Value));
                return r;
            }
            var c = Counted.Match(p);                                   // „2 Fehler“
            if (c.Success && exact.TryGetValue(c.Groups[2].Value, out t)) return c.Groups[1].Value + " " + (t.Length > 0 && !t.Skip(1).Any(char.IsUpper) ? t.ToLowerInvariant() : t);
            return null;
        }

        // --- nur für die Pflege der Sprachpakete: HPC_COPYSYNC_LANG_MISSING=<Datei> sammelt Texte ohne Übersetzung,
        //     HPC_COPYSYNC_LANG_DUMP=<Datei> alle sichtbaren Texte der offenen Fenster
        private static readonly string missFile = AppPaths.TestEnv("HPC_COPYSYNC_LANG_MISSING");
        private static readonly HashSet<string> missed = new HashSet<string>();
        private static void Miss(string s)
        {
            if (s.Count(char.IsLetter) < 3 || !missed.Add(s)) return;
            try { File.AppendAllText(missFile, MiniJson.Quote(s) + "\n", Encoding.UTF8); } catch { }
        }

        private static readonly HashSet<string> dumped = new HashSet<string>();
        public static void DumpTexts(string file)
        {
            var sb = new StringBuilder();
            void Put(string s) { if (!string.IsNullOrWhiteSpace(s) && s.Count(char.IsLetter) >= 3 && dumped.Add(s)) sb.Append(MiniJson.Quote(s)).Append('\n'); }
            void Items(ToolStripItemCollection items)
            {
                foreach (ToolStripItem i in items) { Put(i.Text); Put(i.ToolTipText); if (i is ToolStripDropDownItem dd) Items(dd.DropDownItems); }
            }
            void Walk(Control c)
            {
                if (!(c is TextBoxBase)) Put(c.Text);
                if (c is ToolStrip ts) Items(ts.Items);
                if (c.ContextMenuStrip != null) Items(c.ContextMenuStrip.Items);
                if (c is ListView lv)
                {
                    foreach (ColumnHeader h in lv.Columns) Put(h.Text);
                    foreach (ListViewItem it in lv.Items) foreach (ListViewItem.ListViewSubItem si in it.SubItems) Put(si.Text);
                }
                if (c is ComboBox cb) foreach (object o in cb.Items) Put(Convert.ToString(o));
                if (c is ListBox lb) foreach (object o in lb.Items) Put(Convert.ToString(o));
                foreach (Control k in c.Controls) Walk(k);
            }
            try
            {
                foreach (Form f in Application.OpenForms.Cast<Form>().ToList()) Walk(f);
                if (sb.Length > 0) File.AppendAllText(file, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception dx) { Diag.Ignored(dx); }
        }

        /// <summary>Eingesetzter Wert: selbst ein bekannter Text („Dateien“) oder „12 Dateien“.</summary>
        private static string Part(string v)
        {
            if (exact.TryGetValue(v, out string t)) return t;
            var m = Counted.Match(v);
            if (m.Success && exact.TryGetValue(m.Groups[2].Value, out t)) return m.Groups[1].Value + " " + t;
            if (v.Length < 3 || v.Length > 400 || !v.Any(char.IsLetter)) return v;
            // angehängte Glieder: „, 2 Fehler, 1 nicht im Ziel vorhanden“
            if (v.StartsWith(", ", StringComparison.Ordinal) && v.IndexOf(", ", 2, StringComparison.Ordinal) > 0)
            {
                var segs = Regex.Split(v, "(?=, )").Where(x => x.Length > 0).Select(x => Piece(x)).ToList();
                if (segs.All(x => x != null)) return string.Concat(segs);
            }
            t = Piece(v);
            if (t != null) return t;
            // Satzzeichen am Anfang gehören nicht zum Text („ – …“, „, …“)
            int k = 0;
            while (k < v.Length && !char.IsLetterOrDigit(v[k]) && v[k] != '„' && v[k] != '"' && v[k] != '\\' && v[k] != '>') k++;
            if (k > 0 && k < v.Length) return v.Substring(0, k) + Part(v.Substring(k));
            // zusammengesetzter Wert („3 Dateien und 1 Ordner“, „Dateien wurden kopiert, …“)
            return v.IndexOf(' ') > 0 ? Lookup(v) : v;
        }

        // ---------------------------------------------------------------------
        //  Pakete finden und laden
        // ---------------------------------------------------------------------
        public static List<Pack> Packs()
        {
            var list = new List<Pack> { new Pack { Code = "de", Name = "Deutsch" } };
            void Add(Pack p)
            {
                if (p == null || string.IsNullOrWhiteSpace(p.Code) || p.Code == "de") return;
                list.RemoveAll(x => string.Equals(x.Code, p.Code, StringComparison.OrdinalIgnoreCase));   // Datei ersetzt eingebautes Paket
                list.Add(p);
            }
            var asm = Assembly.GetExecutingAssembly();
            foreach (string res in asm.GetManifestResourceNames().Where(n => n.EndsWith(".lang.json", StringComparison.OrdinalIgnoreCase)))
                try { using var st = asm.GetManifestResourceStream(res); Add(Head(new StreamReader(st, Encoding.UTF8).ReadToEnd(), null, res)); } catch (Exception dx) { Diag.Ignored(dx); }
            foreach (string dir in new[] { ExeDir, UserDir })
                try
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (string f in Directory.GetFiles(dir, "*.lang.json"))
                        try { Add(Head(File.ReadAllText(f, Encoding.UTF8), f, null)); } catch (Exception dx) { Diag.Ignored(dx); }
                }
                catch (Exception dx) { Diag.Ignored(dx); }
            return list;
        }

        private static Pack Head(string json, string file, string res)
        {
            var o = MiniJson.Parse(json) as Dictionary<string, object>;
            if (o == null || !(o.TryGetValue("Texte", out object tx) && tx is Dictionary<string, object>)) return null;
            string code = o.TryGetValue("Code", out object c) ? c as string : null;
            string name = o.TryGetValue("Sprache", out object n) ? n as string : null;
            if (string.IsNullOrWhiteSpace(code)) code = Path.GetFileName(file ?? res).Split('.')[0];
            return new Pack { Code = code.Trim(), Name = string.IsNullOrWhiteSpace(name) ? code : name.Trim(), File = file, Resource = res };
        }

        private static string ReadPack(Pack p)
        {
            if (p.File != null) return File.ReadAllText(p.File, Encoding.UTF8);
            using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream(p.Resource);
            return new StreamReader(st, Encoding.UTF8).ReadToEnd();
        }

        /// <summary>Sprache festlegen – vor dem Aufbau der Fenster aufrufen. Unbekannt oder „de“: deutsch.</summary>
        public static void Load(string code)
        {
            Active = false; Code = "de";
            exact = new Dictionary<string, string>();
            patterns = new List<(Regex, string, string)>();
            lock (cache) cache.Clear();
            if (string.IsNullOrWhiteSpace(code) || code == "de") return;
            try
            {
                var pack = Packs().FirstOrDefault(p => string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase));
                if (pack == null) return;
                var texts = (Dictionary<string, object>)((Dictionary<string, object>)MiniJson.Parse(ReadPack(pack)))["Texte"];
                foreach (var kv in texts)
                {
                    string to = kv.Value as string;
                    if (string.IsNullOrEmpty(to) || kv.Key.Length == 0) continue;
                    if (kv.Key.IndexOf("{0}", StringComparison.Ordinal) < 0) { exact[kv.Key] = to; continue; }
                    // Muster: {n} steht für einen eingesetzten Wert
                    string rx = "^" + Hole.Replace(Regex.Escape(kv.Key), "(.*?)") + "$";       // ein Wert darf auch leer sein („Ordner{1}“)
                    string hint = kv.Key.Split(new[] { "{0}", "{1}", "{2}", "{3}", "{4}", "{5}", "{6}", "{7}", "{8}", "{9}" }, StringSplitOptions.None)
                                        .OrderByDescending(x => x.Length).First();
                    if (hint.Count(char.IsLetter) < 4 && hint.Trim().Length < 5) continue;                    // zu unbestimmt
                    // Platzhalter in der Reihenfolge des Vorkommens nummerieren
                    var order = Regex.Matches(kv.Key, @"\{(\d+)}").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
                    string target = to;
                    for (int i = 0; i < order.Count; i++) target = target.Replace("{" + order[i] + "}", "\u0001" + i + "\u0002");
                    target = target.Replace("\u0001", "{").Replace("\u0002", "}");
                    patterns.Add((new Regex(rx, RegexOptions.Singleline | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)), hint, target));
                }
                patterns = patterns.OrderByDescending(p => p.hint.Length).ThenByDescending(p => p.rx.ToString().Length).ToList();     // genauere Muster zuerst
                Code = pack.Code; Active = exact.Count + patterns.Count > 0;
            }
            catch { Active = false; Code = "de"; }
        }

        // ---------------------------------------------------------------------
        //  Fertige Fenster übersetzen (Beschriftungen, Menüs, Listenköpfe)
        // ---------------------------------------------------------------------
        public static void Apply(Control root, ToolTip tip = null)
        {
            if (!Active || root == null) return;
            if (root is Form || root is Label || root is ButtonBase || root is GroupBox || root is TabPage)
            {
                string t = T(root.Text);
                if (t != root.Text) root.Text = t;
            }
            if (tip != null)
            {
                string tt = tip.GetToolTip(root);
                if (!string.IsNullOrEmpty(tt)) { string t2 = T(tt); if (t2 != tt) tip.SetToolTip(root, t2); }
            }
            if (root is ToolStrip ts) Apply(ts.Items);
            if (root is ListView lv) foreach (ColumnHeader h in lv.Columns) h.Text = T(h.Text);
            if (root.ContextMenuStrip != null) Apply(root.ContextMenuStrip.Items);
            foreach (Control c in root.Controls) Apply(c, tip);
        }

        public static void Apply(ToolStripItemCollection items)
        {
            if (!Active) return;
            foreach (ToolStripItem i in items)
            {
                if (!string.IsNullOrEmpty(i.Text)) i.Text = T(i.Text);
                if (!string.IsNullOrEmpty(i.ToolTipText)) i.ToolTipText = T(i.ToolTipText);
                if (i is ToolStripDropDownItem dd) Apply(dd.DropDownItems);
            }
        }

        // ---------------------------------------------------------------------
        //  Vorlage für ein neues Sprachpaket: alle bekannten deutschen Texte mit leerer Übersetzung
        // ---------------------------------------------------------------------
        public static int ExportTemplate(string path)
        {
            var keys = new List<string>();
            var asm = Assembly.GetExecutingAssembly();
            string res = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(".lang.json", StringComparison.OrdinalIgnoreCase));
            if (res != null)
                using (var st = asm.GetManifestResourceStream(res))
                {
                    var o = (Dictionary<string, object>)MiniJson.Parse(new StreamReader(st, Encoding.UTF8).ReadToEnd());
                    keys.AddRange(((Dictionary<string, object>)o["Texte"]).Keys);
                }
            var sb = new StringBuilder();
            sb.Append("{\r\n  \"Sprache\": \"Name der Sprache\",\r\n  \"Code\": \"xx\",\r\n  \"Autor\": \"\",\r\n");
            sb.Append("  \"Hinweis\": \"Links der deutsche Text, rechts die Übersetzung. {0}, {1} … stehen für eingesetzte Werte und müssen erhalten bleiben. Leere Einträge bleiben deutsch. Datei als xx.lang.json speichern.\",\r\n");
            sb.Append("  \"Texte\": {\r\n");
            for (int i = 0; i < keys.Count; i++)
                sb.Append("    ").Append(MiniJson.Quote(keys[i])).Append(": \"\"").Append(i < keys.Count - 1 ? ",\r\n" : "\r\n");
            sb.Append("  }\r\n}\r\n");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            return keys.Count;
        }
    }

    /// <summary>Kleiner JSON-Leser (Objekte, Listen, Zeichenketten, Zahlen) – genug für Sprachpakete.</summary>
    internal static class MiniJson
    {
        public static object Parse(string s)
        {
            int i = 0;
            if (s.Length > 0 && s[0] == '﻿') i = 1;
            return Value(s, ref i);
        }

        private static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        [ThreadStatic] private static int depth;

        private static object Value(string s, ref int i)
        {
            if (depth > 64) throw new FormatException("JSON: zu tief verschachtelt");
            depth++;
            try { return ValueCore(s, ref i); }
            finally { depth--; }
        }

        private static object ValueCore(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON: unerwartetes Ende");
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++; Ws(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i);
                    string k = Str(s, ref i);
                    Ws(s, ref i);
                    if (s[i++] != ':') throw new FormatException("JSON: „:“ erwartet bei Zeichen " + i);
                    d[k] = Value(s, ref i);
                    Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return d; }
                    throw new FormatException("JSON: „,“ oder „}“ erwartet bei Zeichen " + i);
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Ws(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i));
                    Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return l; }
                    throw new FormatException("JSON: „,“ oder „]“ erwartet bei Zeichen " + i);
                }
            }
            if (c == '"') return Str(s, ref i);
            int st = i;
            while (i < s.Length && ",}] \r\n\t".IndexOf(s[i]) < 0) i++;
            return s.Substring(st, i - st);
        }

        private static string Str(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("JSON: Zeichenkette erwartet bei Zeichen " + i);
            var sb = new StringBuilder();
            i++;
            while (true)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                c = s[i++];
                switch (c)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: sb.Append(c); break;
                }
            }
        }

        public static string Quote(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); break;
                }
            return sb.Append('"').ToString();
        }
    }
}
