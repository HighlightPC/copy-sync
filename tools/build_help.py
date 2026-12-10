#!/usr/bin/env python3
"""Baut die bebilderte Hilfe für das Programm.

Quelle:  docs/de/Hilfe.md und docs/en/Help.md (mit Bildern unter docs/img/<Sprache>/)
Ergebnis: src/Hilfe/hilfe-de.html und src/Hilfe/hilfe-en.html – je eine einzige Datei,
          Bilder und Logo sind eingebettet. Diese Dateien werden in die exe eingebunden (F1).

Aufruf:  python3 tools/build_help.py
Braucht nur Python 3 – keine weiteren Pakete. Unterstützt wird der Markdown-Umfang der Hilfe:
Überschriften, Absätze, Listen (eine Stufe Einrückung), Tabellen, Bilder, Code, **fett**, *kursiv*,
`Code`, [Links](#anker), Hinweis-Kästen (> [!NOTE] / [!TIP] / [!WARNING]) und <a id="…"></a>-Sprungmarken.
"""
import base64, html, os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DOCS = os.path.join(ROOT, "docs")
OUT = os.path.join(ROOT, "src", "Hilfe")
LANGS = {
    "de": dict(src="de/Hilfe.md", out="hilfe-de.html", toc="Inhalt", top="Nach oben",
               note="Hinweis", tip="Tipp", warn="Achtung", sub="Kopieren · Verschieben · Synchronisieren – mit Original-Zeitstempeln"),
    "en": dict(src="en/Help.md", out="hilfe-en.html", toc="Contents", top="Back to top",
               note="Note", tip="Tip", warn="Warning", sub="Copy · Move · Synchronize – with original timestamps"),
}

CSS = """
:root{--dark:#0b3a31;--deep:#072a23;--primary:#3da592;--press:#2b7a68;--mint:#9fe0d2;--text:#2c4a40;--muted:#5b6b75;
--border:#dce5e0;--surface:#f4f8f6;--soft:#e9f5f1;--card:#fff;--accent:#e3262f;--warn:#c77700;--warnbg:#fdf3e6;--code:#eef4f1}
@media (prefers-color-scheme:dark){:root{--text:#c5d6d0;--muted:#8da19a;--border:#2a3a35;--surface:#0f1715;--soft:#1c3831;
--card:#18221f;--warnbg:#35281a;--warn:#f0a83c;--code:#1c2a26;--press:#4ab5a1}}
*{box-sizing:border-box}html{scroll-behavior:smooth;scroll-padding-top:16px}
body{margin:0;font:16px/1.6 "Segoe UI",system-ui,-apple-system,Roboto,Arial,sans-serif;color:var(--text);background:var(--surface)}
header{background:linear-gradient(90deg,var(--dark),var(--deep));color:#fff;border-bottom:3px solid var(--accent);padding:14px 24px;display:flex;align-items:center;gap:22px}
header img{height:50px}header .t{border-left:1px solid rgba(159,224,210,.35);padding-left:20px}
header .n{font-size:22px;font-weight:600}header .s{color:var(--mint);font-size:14px}
.wrap{display:flex;gap:28px;max-width:1180px;margin:0 auto;padding:24px}
nav{flex:0 0 250px;position:sticky;top:16px;align-self:flex-start;max-height:calc(100vh - 32px);overflow:auto;background:var(--card);
border:1px solid var(--border);border-radius:10px;padding:14px 8px}
nav b{display:block;padding:0 10px 6px;color:var(--primary)}
nav a{display:block;padding:5px 10px;border-radius:6px;color:var(--text);text-decoration:none;font-size:14.5px;line-height:1.35}
nav a:hover{background:var(--soft);color:var(--press)}
main{flex:1;min-width:0}
section{background:var(--card);border:1px solid var(--border);border-radius:10px;padding:6px 26px 16px;margin-bottom:18px}
h1{font-size:28px;margin:18px 0 6px;color:var(--text)}
h2{font-size:22px;margin:18px 0 10px;padding-left:12px;border-left:4px solid var(--primary);color:var(--text)}
h3{font-size:18px;margin:26px 0 8px;color:var(--press)}
p{margin:10px 0}ul,ol{margin:10px 0;padding-left:26px}li{margin:5px 0}
a{color:var(--press)}
img{display:block;max-width:100%;height:auto;margin:14px 0;border:1px solid var(--border);border-radius:8px;box-shadow:0 2px 10px rgba(0,0,0,.08)}
code{font-family:Consolas,"Cascadia Mono",monospace;font-size:.92em;background:var(--code);padding:1px 5px;border-radius:4px}
pre{background:var(--dark);color:var(--mint);padding:12px 16px;border-radius:8px;overflow:auto}pre code{background:none;padding:0;color:inherit}
table{border-collapse:collapse;margin:12px 0;width:100%}th,td{border:1px solid var(--border);padding:7px 11px;text-align:left;vertical-align:top}
th{background:var(--soft);font-weight:600}
.box{border-left:4px solid var(--primary);background:var(--soft);border-radius:0 8px 8px 0;padding:8px 14px;margin:14px 0}
.box b.k{color:var(--press)}.box.warn{border-color:var(--warn);background:var(--warnbg)}.box.warn b.k{color:var(--warn)}
.box p{margin:4px 0}
.up{display:inline-block;margin-top:8px;font-size:13.5px;color:var(--muted);text-decoration:none}.up:hover{color:var(--press)}
footer{text-align:center;color:var(--muted);font-size:13.5px;padding:6px 0 30px}
@media (max-width:860px){.wrap{display:block;padding:14px}nav{position:static;max-height:none;margin-bottom:16px}section{padding:4px 16px 12px}}
@media print{nav,.up{display:none}body{background:#fff}section{border:0;padding:0}header{-webkit-print-color-adjust:exact;print-color-adjust:exact}}
"""


def inline(text):
    """**fett**, *kursiv*, `Code`, [Text](Ziel) – der Rest wird HTML-sicher gemacht."""
    codes = []

    def keep(m):
        codes.append("<code>" + html.escape(m.group(1)) + "</code>")
        return "\x00%d\x00" % (len(codes) - 1)

    s = re.sub(r"`([^`]+)`", keep, text)            # Code zuerst beiseitelegen – darin wird nichts ersetzt
    s = html.escape(s, quote=False)
    s = re.sub(r"\[([^\]]+)\]\(([^)]+)\)", lambda m: '<a href="%s">%s</a>' % (html.escape(m.group(2)), m.group(1)), s)
    s = re.sub(r"\*\*([^*]+)\*\*", r"<b>\1</b>", s)
    s = re.sub(r"(?<![*\w])\*([^*\s][^*]*)\*(?![*\w])", r"<i>\1</i>", s)
    return re.sub(r"\x00(\d+)\x00", lambda m: codes[int(m.group(1))], s)


def image(src, alt, base):
    path = os.path.normpath(os.path.join(base, src))
    with open(path, "rb") as f:
        data = base64.b64encode(f.read()).decode("ascii")
    return '<img alt="%s" src="data:image/png;base64,%s">' % (html.escape(alt), data)


def convert(md, base, words):
    """Markdown → (Titel, HTML-Abschnitte, Inhaltsverzeichnis)."""
    lines = md.replace("\r\n", "\n").split("\n")
    title, sections, toc = "", [], []
    cur, anchor = [], None          # aktueller Abschnitt
    i, n = 0, len(lines)

    def flush():
        nonlocal cur
        if cur:
            sections.append("<section>" + "\n".join(cur) + "</section>")
        cur = []

    def lists(start):
        """Liste ab Zeile start (auch mit einer eingerückten Unterliste) → (HTML, nächste Zeile)."""
        ordered = bool(re.match(r"\d+\. ", lines[start]))
        tag = "ol" if ordered else "ul"
        out, j = ["<%s>" % tag], start
        pat = r"\d+\. (.*)" if ordered else r"[-*] (.*)"
        while j < n:
            m = re.match(pat, lines[j])
            if not m:
                break
            item = inline(m.group(1))
            j += 1
            sub = []
            while j < n and re.match(r"\s{2,}[-*] ", lines[j]):
                sub.append("<li>" + inline(lines[j].strip()[2:]) + "</li>")
                j += 1
            out.append("<li>" + item + ("<ul>" + "".join(sub) + "</ul>" if sub else "") + "</li>")
        out.append("</%s>" % tag)
        return "\n".join(out), j

    while i < n:
        line = lines[i]
        if not line.strip():
            i += 1
            continue
        m = re.match(r'<a id="([^"]+)"></a>\s*$', line)
        if m:
            anchor = m.group(1)
            i += 1
            continue
        if line.startswith("# "):
            title = line[2:].strip()
            i += 1
            continue
        if line.startswith("## "):
            flush()
            text = line[3:].strip()
            is_toc = anchor is None
            cur.append('<h2%s>%s</h2>' % (' id="%s"' % anchor if anchor else "", inline(text)))
            if anchor:
                toc.append((anchor, text))
            anchor = None
            if is_toc:                  # das handgeschriebene Inhaltsverzeichnis ersetzt die Seitenleiste
                i += 1
                while i < n and (not lines[i].strip() or lines[i].startswith("- ")):
                    i += 1
                cur = []
                continue
            i += 1
            continue
        if line.startswith("### "):
            cur.append('<h3%s>%s</h3>' % (' id="%s"' % anchor if anchor else "", inline(line[4:].strip())))
            anchor = None
            i += 1
            continue
        if line.startswith("```"):
            i += 1
            code = []
            while i < n and not lines[i].startswith("```"):
                code.append(lines[i])
                i += 1
            i += 1
            cur.append("<pre><code>" + html.escape("\n".join(code)) + "</code></pre>")
            continue
        m = re.match(r"!\[([^\]]*)\]\(([^)]+)\)\s*$", line)
        if m:
            cur.append(image(m.group(2), m.group(1), base))
            i += 1
            continue
        if line.startswith(">"):
            block = []
            while i < n and lines[i].startswith(">"):
                block.append(lines[i][1:].strip())
                i += 1
            kind, label = "", words["note"]
            m = re.match(r"\[!(\w+)\]", block[0])
            if m:
                k = m.group(1).upper()
                kind, label = ("warn", words["warn"]) if k in ("WARNING", "CAUTION") else ("", words["tip"] if k == "TIP" else words["note"])
                block = block[1:]
            cur.append('<div class="box %s"><p><b class="k">%s:</b> %s</p></div>' % (kind, label, inline(" ".join(block))))
            continue
        if line.startswith("|"):
            rows = []
            while i < n and lines[i].startswith("|"):
                rows.append([c.strip() for c in lines[i].strip().strip("|").split("|")])
                i += 1
            out = ["<table><tr>" + "".join("<th>%s</th>" % inline(c) for c in rows[0]) + "</tr>"]
            for row in rows[2:]:
                out.append("<tr>" + "".join("<td>%s</td>" % inline(c) for c in row) + "</tr>")
            out.append("</table>")
            cur.append("\n".join(out))
            continue
        if re.match(r"([-*]|\d+\.) ", line):
            block, i = lists(i)
            cur.append(block)
            continue
        # Absatz: aufeinanderfolgende Textzeilen; „**Frage**“ + Antwort bleiben mit Zeilenumbruch zusammen
        para = []
        while i < n and lines[i].strip() and not re.match(r"(#|```|>|\||!\[|<a id=|[-*] |\d+\. )", lines[i]):
            para.append(inline(lines[i].strip()))
            i += 1
        cur.append("<p>" + "<br>\n".join(para) + "</p>")
    flush()
    return title, sections, toc


def build(lang):
    words = LANGS[lang]
    src = os.path.join(DOCS, words["src"])
    with open(src, encoding="utf-8") as f:
        title, sections, toc = convert(f.read(), os.path.dirname(src), words)
    with open(os.path.join(ROOT, "src", "hpc-logo-white.png"), "rb") as f:
        logo = base64.b64encode(f.read()).decode("ascii")
    up = '<a class="up" href="#top">↑ %s</a>' % words["top"]
    body = [s.replace("</section>", up + "</section>") if k else s for k, s in enumerate(sections)]
    nav = "".join('<a href="#%s">%s</a>' % (a, html.escape(t)) for a, t in toc)
    name = title.split(" – ")[0]
    page = ("<!doctype html>\n<html lang=\"%s\"><head><meta charset=\"utf-8\">"
            "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>%s</title><style>%s</style></head>\n"
            "<body id=\"top\"><header><img alt=\"Highlight PC\" src=\"data:image/png;base64,%s\">"
            "<div class=\"t\"><div class=\"n\">%s</div><div class=\"s\">%s</div></div></header>\n"
            "<div class=\"wrap\"><nav><b>%s</b>%s</nav>\n<main>%s</main></div>\n<footer>%s</footer></body></html>\n"
            % (lang, html.escape(title), CSS, logo, html.escape(title), html.escape(words["sub"]), words["toc"], nav,
               "\n".join(body), html.escape(name) + " · Highlight PC"))
    os.makedirs(OUT, exist_ok=True)
    out = os.path.join(OUT, words["out"])
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write(page)
    print("%s: %d Abschnitte, %.0f KB" % (words["out"], len(sections), os.path.getsize(out) / 1024))


if __name__ == "__main__":
    for code in (sys.argv[1:] or list(LANGS)):
        build(code)
