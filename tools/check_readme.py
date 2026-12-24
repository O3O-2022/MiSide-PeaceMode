"""Checks README.md, docs/GUIDE.md and docs/i18n: every picture and local link exists, every #anchor has its heading; and
how heavy each page's pictures are. usage: python tools/check_readme.py"""
import glob, os, re, sys
REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); os.chdir(REPO); bad = 0
def slug(h):
    h = re.sub(r"<[^>]*>|[*`]", "", h).strip().lower(); return re.sub(r"[^\w\- ]", "", h).replace(" ", "-")
def anchors(p): return {slug(l.lstrip("#")) for l in open(p, encoding="utf-8") if re.match(r"#{1,6} ", l)}
used = set()
for p in ["README.md", "docs/GUIDE.md"] + sorted(glob.glob("docs/i18n/*.md")):
    s = open(p, encoding="utf-8").read(); d = os.path.dirname(p); size = 0
    pics = set(re.findall(r'<img src="?([^"\s>]+)', s)) | set(re.findall(r"!\[[^\]]*\]\(([^)]+)\)", s))
    for u in pics | set(re.findall(r"(?<!!)\[[^\]]*\]\(([^)\s]+)\)", s)):
        if re.match(r"https?:", u): continue
        f, _, a = u.partition("#"); t = os.path.normpath(os.path.join(d, f)) if f else p
        if not os.path.exists(t): print("MISSING", p, u); bad += 1; continue
        if a and a not in anchors(t): print("NO ANCHOR", p, u); bad += 1
        if u in pics: size += os.path.getsize(t); used.add(t.replace("\\", "/"))
    if s.count("<details>") != s.count("</details>") or s.count("<td") != s.count("</td>"): print("TAGS", p); bad += 1
    if "i18n" not in p or p.endswith("README.en.md"): print(f"{p}: {len(pics)} pictures, {size / 1e6:.1f} MB")
print("unused:", " ".join(sorted(os.path.basename(f) for f in glob.glob("docs/media/**/*.*", recursive=True) if f.replace("\\", "/") not in used)))
print("problems:", bad); sys.exit(bad > 0)
