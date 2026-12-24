"""YouTube languages of the v1.1.4 video (pzwBGRHeBeE): subtitles, title and description per language.
Texts: i18n_video114.TXT; times: the English file in dev_output/video114/subs.

usage: python tools/video/yt114.py  -> dev_output/video114/subs/<yt code>.srt and dev_output/video114/bundle.json
"""
import json, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import assemble as A
from i18n_trailer import DOWNLOAD, TR
from i18n_video114 import TXT
from yt12 import YT

OUT = os.path.join(os.path.dirname(os.path.dirname(HERE)), "dev_output", "video114")
STARTS = ["0:00", "0:10", "0:21", "0:31", "0:51", "1:07", "1:21", "1:25"]
# the game's own name of the mode does not say "peaceful" in these languages, so the searched English name goes first
SEARCH = {"fil": "Peaceful Mode ({pm})", "hu": "Peaceful Mode ({pm})"}


def cues(lang):
    t, pm = TXT[lang], A.G[lang]["peace_mode"]
    return [t[1], f"MiSide {pm} v1.1.4 — {t[2]}", t[3], t[4], t[5]] + [t[6].format(n=n) for n in (1, 2, 3, 4)] + t[7].split(";") \
        + t[8:16] + [t[16].replace("|", " ")]


def desc(lang):
    t, g = TXT[lang], A.G[lang]
    return "\n".join([t[17].format(pm=g["peace_mode"], cap=g["cap"]), "", t[18]] + ["• " + x for x in t[19:23]] + [
        "", DOWNLOAD[lang], "GitHub: https://github.com/O3O-2022/MiSide-PeaceMode/releases/latest",
        "Nexus Mods: https://www.nexusmods.com/miside/mods/809", "Discord: https://discord.gg/fQasmAYw9D", ""]
        + [f"{a} {b}" for a, b in zip(STARTS, t[23].split(";"))] + ["", t[16].split("|")[1], "",
        TR[lang]["notofficial"].format(pm=g["peace_mode"], cap=g["cap"], kind=g["kind"]) + ".",
        t[24] + ". MiSide © AIHASTO.", "#MiSide #Mita #mod"])


def main():
    en = open(os.path.join(OUT, "subs", "en.srt"), encoding="utf-8").read()
    times = re.findall(r"^\d\d:\S+ --> \S+$", en, re.M)
    bundle = {}
    for lang in TXT:
        c, pm = cues(lang), A.G[lang]["peace_mode"]
        assert len(c) == len(times) == 28, (lang, len(c), len(times))
        srt = "".join(f"{n}\n{a}\n{b}\n\n" for n, (a, b) in enumerate(zip(times, c), 1))
        title = f"MiSide {SEARCH.get(lang, '{pm}').format(pm=pm)} | {TXT[lang][0]} (v1.1.4)"
        d = desc(lang)
        assert len(title) <= 100 and len(d) <= 5000 and "{" not in title + d + srt and "<" not in title + d, lang
        open(os.path.join(OUT, "subs", YT[lang] + ".srt"), "w", encoding="utf-8", newline="\n").write(srt)
        bundle[YT[lang]] = {"title": title, "desc": d, "srt": srt}
    json.dump(bundle, open(os.path.join(OUT, "bundle.json"), "w", encoding="utf-8"), ensure_ascii=False)
    print(len(bundle), "languages")
    for k, v in bundle.items(): print(k, len(v["desc"]), v["title"])


if __name__ == "__main__":
    main()
