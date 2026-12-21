# Lists the mod's texts to translate: every English text with a German twin in the code (VrOptions.L("en", "de"), the
# settings' hints and the names of list settings), and of these the ones a language's file lacks.
# python tools/lang-texts.py [<code>]: without a code all texts, with one (fr, it, es, zh, ...) those missing from
# src/ShipbreakerVR/Lang/<code>.txt. Texts with values in them show {0}, {1}... in their place, as the file has them.
# A new language: a file Lang/<code>.txt with one line per text (English, a tab, the translation, line breaks as \n)
# and its code in Lang.Codes. The two mails of the mod have their own files (Mails/<name>-<code>.txt).
import json, os, re, sys
root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src', 'ShipbreakerVR')
src = root
code = sys.argv[1] if len(sys.argv) > 1 else None

def literals(s, first=False):
    """All string literals with their spans: (start, end, kind, text). kind: plain, verbatim, interp."""
    res, i, n = [], 0, len(s)
    while i < n:
        c = s[i]
        if s.startswith("//", i):
            i = s.find("\n", i); i = n if i < 0 else i; continue
        if s.startswith("/*", i):
            i = s.find("*/", i) + 2; continue
        if c == "'":
            j = i + 1
            while s[j] != "'": j += 2 if s[j] == "\\" else 1
            i = j + 1; continue
        if c == '"' or (c in "$@" and i + 1 < n and s[i+1] in '"$@'):
            start = i; interp = verbatim = False
            while s[i] in "$@":
                interp |= s[i] == "$"; verbatim |= s[i] == "@"; i += 1
            i += 1; parts, buf, exprs, depth = [], "", [], 0
            while True:
                ch = s[i]
                if interp and depth == 0 and ch == "{":
                    if s[i+1] == "{": buf += "{"; i += 2; continue
                    depth = 1; i += 1; e = ""
                    while depth:
                        if s[i] == '"' or (s[i] == "$" and s[i+1] == '"'):
                            # a string inside the expression
                            sub = literals(s[i:i+4000], True)
                            first = sub[0]; e += s[i:i+first[1]]; i += first[1]; continue
                        if s[i] == "{": depth += 1
                        elif s[i] == "}":
                            depth -= 1
                            if not depth: break
                        e += s[i]; i += 1
                    i += 1; buf += "{%d}" % len(exprs); exprs.append(e); continue
                if interp and ch == "}" and s[i+1] == "}": buf += "}"; i += 2; continue
                if ch == "\\" and not verbatim:
                    esc = s[i+1]; buf += {"n": "\n", "t": "\t", '"': '"', "\\": "\\", "'": "'", "0": "\0"}.get(esc, esc); i += 2; continue
                if ch == '"':
                    if verbatim and s[i+1] == '"': buf += '"'; i += 2; continue
                    i += 1; break
                buf += ch; i += 1
            res.append((start, i, "interp" if interp and exprs else "plain", buf))
            if first: return res
            continue
        i += 1
    return res

def between(s, a, b):
    return s[a:b]

found, seen = [], set()
def add(en, where):
    if en in seen or not en.strip(): return
    seen.add(en); found.append({"en": en, "at": where})

for name in sorted(os.listdir(src)):
    if not name.endswith(".cs") or name.startswith(("VrTrailer", "VrTest")): continue
    s = open(os.path.join(src, name), encoding="utf-8").read()
    lits = literals(s)
    for k in range(len(lits) - 1):
        a, b = lits[k], lits[k+1]
        gap = between(s, a[1], b[0])
        if not re.fullmatch(r"\s*,\s*", gap): continue
        # the twin must be German: the pair stands in L(...), a hint tuple or HintEn/HintDe
        before = s[max(0, a[0]-40):a[0]]
        after = s[b[1]:b[1]+3]
        if re.search(r"L\(\s*$", before) or re.search(r"\(\s*$", before) and re.match(r"\s*\)", after):
            add(a[3], name)
    # HintEn = "..." ... HintDe = "..."
    for m in re.finditer(r"HintEn\s*=\s*", s):
        lit = next(l for l in lits if l[0] >= m.end())
        add(lit[3], name)
    # names: (new[] { ... }, new[] { ... }) and NamesEn = new[] { ... }
    for m in re.finditer(r"(?:\(new\[\]|NamesEn\s*=\s*new\[\])\s*\{", s):
        close = s.index("}", m.end())
        for l in lits:
            if m.end() <= l[0] < close: add(l[3], name)
    for m in re.finditer(r"L\(new\[\]\s*\{", s):
        close = s.index("}", m.end())
        for l in lits:
            if m.end() <= l[0] < close: add(l[3], name)
# second pass on the raw text: L("...", ...) also inside interpolations
for name in sorted(os.listdir(src)):
    if not name.endswith(".cs") or name.startswith(("VrTrailer", "VrTest")): continue
    s2 = open(os.path.join(src, name), encoding="utf-8").read()
    for m in re.finditer(r'\bL\(\s*(?=\$?")', s2):
        lit = literals(s2[m.end():m.end()+4000], True)
        if lit: add(lit[0][3], name)
BAD = {"KI-Knoten", "Values: ", "r\n", "Main_Flow", "Music_LevelIntroPlayed", "AssetBundles"}
found = [f for f in found if f["en"] not in BAD and not f["en"].startswith("Mitarbeiter") and not f["en"].endswith(("Rechts", "Links"))]
found.append({"en": "AI Node", "at": "VrAiNodeMail.cs"})
found.append({"en": "Employee #[NOT FOUND]", "at": "VrModMail.cs"})
have = set()
if code:
    for line in open(os.path.join(root, "Lang", code + ".txt"), encoding="utf-8"):
        if "\t" in line and not line.startswith("#"): have.add(line.split("\t")[0].replace("\\n", "\n"))
missing = [f for f in found if f["en"] not in have]
for f in missing: print(f["at"], "|", f["en"].replace("\n", "\\n"))
print(len(missing), "of", len(found), "texts", "missing in " + code if code else "")
