"""The read-me's drawings, docs/media/svg: an icon per feature, the divider with rising hearts, the three install steps
(Korean and English). Every drawing brings its own background, so it reads on GitHub's light and dark pages.
usage: python tools/readme_svg.py"""
import os
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "docs", "media", "svg")
HEART = "M0 10C-14 0 -12 -12 -5 -12C-2 -12 0 -9 0 -7C0 -9 2 -12 5 -12C12 -12 14 0 0 10Z"
GRAD = '<linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ff5fbb"/><stop offset="1" stop-color="#8d35e8"/></linearGradient>'
# drawn in a 64 box, white lines on the pink-purple tile; .f = filled white
ICONS = {
    "talk": '<path d="M14 18h36a4 4 0 0 1 4 4v18a4 4 0 0 1-4 4H30l-10 9v-9h-6a4 4 0 0 1-4-4V22a4 4 0 0 1 4-4Z"/><circle class="f" cx="22" cy="31" r="2.6"/><circle class="f" cx="32" cy="31" r="2.6"/><circle class="f" cx="42" cy="31" r="2.6"/>',
    "heart": '<path class="f" transform="translate(32 34) scale(1.75)" d="%s"/>' % HEART,
    "gift": '<rect x="13" y="29" width="38" height="24" rx="3"/><rect x="10" y="20" width="44" height="9" rx="3"/><path d="M32 20v33M32 20c-5-11-16-9-14-3 1 3 8 3 14 3Zm0 0c5-11 16-9 14-3-1 3-8 3-14 3Z"/>',
    "play": '<path d="M20 21h24c7 0 12 7 12 16 0 8-6 11-10 6l-4-5H22l-4 5c-4 5-10 2-10-6 0-9 5-16 12-16Z"/><path d="M22 26v8M18 30h8"/><circle class="f" cx="40" cy="28" r="2.4"/><circle class="f" cx="45" cy="32" r="2.4"/>',
    "camera": '<path d="M12 21h9l4-6h14l4 6h9a3 3 0 0 1 3 3v23a3 3 0 0 1-3 3H12a3 3 0 0 1-3-3V24a3 3 0 0 1 3-3Z"/><circle cx="32" cy="34" r="9"/><circle class="f" cx="32" cy="34" r="3.5"/>',
    "book": '<path d="M32 19c-6-5-14-5-21-4v32c7-1 15-1 21 4 6-5 14-5 21-4V15c-7-1-15-1-21 4Zm0 0v32M17 24c4 0 7 0 10 2M17 32c4 0 7 0 10 2M47 24c-4 0-7 0-10 2M47 32c-4 0-7 0-10 2"/>',
    "meal": '<path d="M10 31h44c0 11-8 18-16 18H26c-8 0-16-7-16-18ZM24 54h16"/><path d="M24 25c-3-4 3-6 0-11M33 25c-3-4 3-6 0-11M42 25c-3-4 3-6 0-11"/>',
    "moon": '<path d="M40 11a22 22 0 1 0 13 30A18 18 0 0 1 40 11Z"/><path class="f" d="m50 14 1.6 4.4L56 20l-4.400 1.600L50 26l-1.600-4.400L44 20l4.400-1.600Z"/>',
    "music": '<path d="M24 45V17l25-5v28"/><path d="M24 25l25-5"/><ellipse class="f" cx="18" cy="46" rx="7" ry="5.500"/><ellipse class="f" cx="43" cy="41" rx="7" ry="5.500"/>',
    "weather": '<path d="M20 41a9 9 0 0 1 0-18 13 13 0 0 1 25-1 10 10 0 0 1-1 19Z"/><path d="M22 47l-3 7M33 47l-3 7M44 47l-3 7"/>',
    "diary": '<rect x="15" y="10" width="36" height="44" rx="4"/><path d="M23 10v44M11 20h8M11 32h8M11 44h8"/><path class="f" transform="translate(37 30) scale(.75)" d="%s"/>' % HEART,
    "ai": '<rect x="13" y="21" width="38" height="28" rx="8"/><path d="M32 21v-8M9 32v7M55 32v7M26 42c4 3 8 3 12 0"/><circle class="f" cx="32" cy="11" r="3"/><circle class="f" cx="24" cy="33" r="3"/><circle class="f" cx="40" cy="33" r="3"/>',
}
def icon(body):
    return ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="64" height="64"><defs>%s<style>.f{fill:#fff;stroke:none}</style></defs>'
            '<rect width="64" height="64" rx="16" fill="url(#g)"/><g transform="translate(6.400 6.400) scale(.8)" fill="none" stroke="#fff" stroke-width="3.400" stroke-linecap="round" stroke-linejoin="round">%s</g></svg>' % (GRAD, body))

def divider():
    hs = ""
    for i, (x, s, d) in enumerate([(120, .5, 0), (262, .75, 1.7), (398, .45, 3.1), (540, .6, .9), (660, .8, 2.4), (742, .45, 4)]):
        hs += f'<g transform="translate({x} 46) scale({s})"><path class="h" style="animation-delay:-{d}s" d="{HEART}"/></g>'
    return ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 820 64" width="820" height="64"><defs>'
            '<linearGradient id="l"><stop offset="0" stop-color="#ff5fbb" stop-opacity="0"/><stop offset=".3" stop-color="#ff5fbb"/><stop offset=".7" stop-color="#8d35e8"/><stop offset="1" stop-color="#8d35e8" stop-opacity="0"/></linearGradient>'
            '<style>.h{fill:#ff5fbb;opacity:.55;animation:u 5s linear infinite}@keyframes u{0%{transform:translateY(0);opacity:0}25%{opacity:.8}100%{transform:translateY(-64px);opacity:0}}'
            '@media (prefers-reduced-motion:reduce){.h{animation:none}}</style></defs>'
            f'<rect x="40" y="47" width="740" height="3" rx="1.500" fill="url(#l)"/>{hs}<circle cx="410" cy="48" r="13" fill="#8d35e8"/><path transform="translate(410 49) scale(.62)" fill="#fff" d="{HEART}"/></svg>')

STEP_ART = [
    '<path d="M0-26v34M-14-5 0 9l14-14M-24 14v10h48V14"/>',
    '<rect x="-30" y="-26" width="60" height="50" rx="6"/><path d="M-30-13h60"/><circle class="f" cx="-22" cy="-19.500" r="2.200"/><circle class="f" cx="-14" cy="-19.500" r="2.200"/><rect class="f" x="-16" y="3" width="32" height="12" rx="6"/>',
    f'<path class="f" transform="translate(0 2) scale(2.100)" d="{HEART}"/>',
]
TEXT = {"": [("Download", "MiSidePeaceMode-Setup.exe"), ("Install", "one click, BepInEx included"), ("Play", "Main menu → Peaceful Mode")],
        ".ko": [("내려받기", "MiSidePeaceMode-Setup.exe"), ("설치", "버튼 한 번, BepInEx도 함께"), ("플레이", "메인 메뉴 → 평화 모드")]}
def steps(lang):
    o = ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 820 230" width="820" height="230"><defs>' + GRAD +
         '<style>.f{fill:#fff;stroke:none}text{font-family:"Pretendard","Noto Sans KR","Malgun Gothic","Apple SD Gothic Neo","Segoe UI",Helvetica,Arial,sans-serif;text-anchor:middle;fill:#fff}'
         '.t{font-size:23px;font-weight:800}.s{font-size:13.500px;fill:#e6c9f2}.n{font-size:17px;font-weight:800}</style></defs>')
    for i, (t, s) in enumerate(TEXT[lang]):
        x = 10 + i * 275
        o += (f'<g transform="translate({x} 10)"><rect width="250" height="210" rx="20" fill="#1c0e26"/><rect x="1.500" y="1.500" width="247" height="207" rx="18.500" fill="none" stroke="url(#g)" stroke-width="3"/>'
              f'<circle cx="32" cy="32" r="16" fill="url(#g)"/><text class="n" x="32" y="38">{i + 1}</text>'
              f'<g transform="translate(125 82)" fill="none" stroke="#fff" stroke-width="5" stroke-linecap="round" stroke-linejoin="round">{STEP_ART[i]}</g>'
              f'<text class="t" x="125" y="156">{t}</text><text class="s" x="125" y="182">{s}</text></g>')
        if i < 2: o += f'<path d="M{x + 256} 108l12 9-12 9" fill="none" stroke="#ff5fbb" stroke-width="5" stroke-linecap="round" stroke-linejoin="round"/>'
    return o + "</svg>"

os.makedirs(OUT, exist_ok=True)
files = {f"icon_{k}.svg": icon(v) for k, v in ICONS.items()}
files["divider.svg"] = divider()
for lang in TEXT: files[f"install{lang}.svg"] = steps(lang)
for n, s in files.items(): open(os.path.join(OUT, n), "w", encoding="utf-8", newline="\n").write(s + "\n")
print(len(files), "drawings,", sum(len(s) for s in files.values()) // 1024, "KB")
