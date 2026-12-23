"""The v1.1.4 before/after video (Cappie, English on screen), edited in FilmCraft. Clips: dev_output/video114 (new_* with v1.1.4,
old_* the same shots with v1.1.3; mkvid.py, vid.ps1), music: Cappie's dance battle songs (songstitch.py).
usage: python tools/video/video114_fc.py build | frames | export [--draft] | subs"""
import os, subprocess, sys
import trailer12_fc as T
HERE = os.path.dirname(os.path.abspath(__file__)); REPO = os.path.dirname(os.path.dirname(HERE))
VID = os.path.join(REPO, "dev_output", "video114")
T.OUT = os.path.join(VID, "fc"); T.PROJ = os.path.join(T.OUT, "video114.fcproj"); T.FINAL = os.path.join(VID, "final", "MiSide_PeaceMode_v1.1.4.mp4")
W, H, FPS = 2560, 1440, 60
FONT = "Segoe UI"
t, fr, run = T.t, T.fr, T.run
S = []   # (kind, clips, start in clip, seconds, caption, badge)
def one(c, a, n, cap=None, badge=None): S.append(dict(clips=[c], a=[a], n=n, cap=cap, badge=badge))
def split(l, r, a, b, n, cap=None): S.append(dict(clips=[l, r], a=[a, b], n=n, cap=cap, badge="split"))
def dark(c, a, n, card): S.append(dict(clips=[c], a=[a], n=n, cap=None, badge=None, card=card))

one("new_pout", 0.7, 1.0); one("new_tease", 0.7, 1.0); one("new_cheer4", 0.6, 1.0)
split("old_wave", "new_wave", 0.2, 0.2, 3.0, "Same mod. One update later.")
dark("new_sing", 0.6, 4.0, "title")
one("old_gaze", 1.4, 3.5, "She used to look past you", "BEFORE"); one("new_gaze", 1.4, 4.5, "Now she finally looks at you", "AFTER")
split("old_feet", "new_feet", 0.2, 0.2, 3.0, "Her hips move, and her feet stay on the floor")
for i, w in enumerate(("Joy, level 1", "Joy, level 2", "Joy, level 3", "Joy, level 4!"), 1): one(f"new_cheer{i}", 0.4, 2.5, w)
for c, w in (("surprise", "Surprised"), ("laugh", "Laughing"), ("pout", "Sulking"), ("angry", "Angry"), ("yawn", "Yawning"), ("tease", "Teasing"),
             ("moved", "Touched"), ("scared", "Scared"), ("think", "Thinking"), ("shrug", "Shrugging")): one("new_" + c, 0.4, 2.0, w)
one("old_sofa", 0.5, 3.0, "Legs sinking into the sofa", "BEFORE"); one("new_sofa", 0.5, 3.0, "Fixed: she really sits on it", "AFTER")
one("old_hammer", 6.5, 3.0, "Hammer game: she sat off her chair", "BEFORE"); one("new_hammer2", 6.4, 3.0, "Fixed: on her chair, facing you", "AFTER")
one("new_meal", 8.6, 4.0, "Meals: chairs pulled out, eyes on each other", "AFTER")

for a, n in ((3.4, 3.0), (7.6, 3.5), (11.9, 2.5)): one("new_ai", a, n, "AI chat (sample reply): a face and a gesture for every sentence")
one("new_aihug2", 3.2, 5.0, "Ask for a hug, and she really hugs you")
one("new_sing", 2.0, 4.0, "She even sings now")
dark("new_wave", 0.2, 8.0, "end")

def timeline():
    f = 0
    for s in S: s["f0"] = f; s["frames"] = round(s["n"] * FPS); f += s["frames"]
    return f

def build():
    total = timeline(); path = lambda c: os.path.join(VID, c + ".mp4")
    media = [path(c) for c in sorted({c for s in S for c in s["clips"]})] + [os.path.join(VID, f"song{i}.wav") for i in (3, 1)]
    miss = [m for m in media if not os.path.exists(m)]
    if miss: raise SystemExit(f"missing: {miss}")
    os.makedirs(T.OUT, exist_ok=True)
    if os.path.exists(T.PROJ): os.remove(T.PROJ)
    r = run([("file.import", {"paths": media}), ("file.newSequence", {"name": "Peace Mode v1.1.4", "width": W, "height": H, "fps": FPS, "video": 6, "audio": 2}),
             ("file.newColorMatte", {"color": "#1a0a16", "seconds": 10})], first=True)
    ids = dict(zip(media, r[0]["items"])); m = r[2]["item"] if isinstance(r[2], dict) and "item" in r[2] else r[2]
    if isinstance(m, dict): m = m["items"][0]
    L = []; what = []
    for s in S:
        for k, c in enumerate(s["clips"]):
            L.append(("timeline.place", {"item": ids[path(c)], "track": f"V{k + 1}", "time": fr(s["f0"]), "sourceIn": t(s["a"][k]), "duration": fr(s["frames"]), "audio": False})); what.append(("clip", s, k))
        if s.get("card"): L.append(("timeline.place", {"item": m, "track": "V2", "time": fr(s["f0"]), "duration": fr(s["frames"]), "audio": False})); what.append(("matte", s, 0))
    secs = total / FPS; one_len = min(57.5, secs); x = 1.0
    L.append(("timeline.place", {"item": ids[media[-2]], "track": "A1", "time": 0, "sourceIn": 0, "duration": t(one_len), "video": False})); what.append(("song", None, 0))
    if secs > one_len: L.append(("timeline.place", {"item": ids[media[-1]], "track": "A2", "time": t(one_len - x), "sourceIn": 0, "duration": t(secs - one_len + x), "video": False})); what.append(("song", None, 1))
    r = run(L); L = []
    for (kind, s, k), res in zip(what, r):
        c = res["clips"][0]
        if kind == "clip" and len(s["clips"]) == 2:
            L.append(("effects.apply", {"clips": [c], "effect": "crop"}))
            L += [("effects.setParam", {"clip": c, "effect": "crop", "param": p, "value": 25}) for p in ("left", "right")]
            L.append(("effects.setParam", {"clip": c, "effect": "motion", "param": "position", "value": [W // 4 if k == 0 else W * 3 // 4, H // 2]}))
        if kind == "matte":
            L.append(("effects.setParam", {"clip": c, "effect": "opacity", "param": "opacity", "value": 62}))
            L.append(("sequence.applyVideoTransition", {"clip": c, "effect": "cross_dissolve", "frames": 12, "edge": "in"}))
        if kind == "song":
            last = k == 1 or secs <= one_len
            if k == 1: L.append(("sequence.applyAudioTransition", {"clip": c, "effect": "constant_power", "frames": 60, "edge": "in"}))
            L.append(("sequence.applyAudioTransition", {"clip": c, "effect": "exponential_fade" if last else "constant_power", "frames": 150 if last else 60, "edge": "out"}))
            L.append(("clip.audioGain", {"clips": [c], "mode": "set", "db": 2.0}))
            L.append(("effects.apply", {"clips": [c], "effect": "hard_limiter"})); L.append(("effects.setParam", {"clip": c, "effect": "hard_limiter", "param": "max", "value": -4.5}))
    run(L)
    X = []
    def text(w, a, b, props, fade=(8, 8)):
        X.append(({"text": w, "size": props.pop("size", 74), "font": props.pop("font", FONT), "fontStyle": props.pop("style", "Bold"), "time": fr(a), "seconds": (b - a) / FPS}, props, fade))
    cap = lambda y=H - 130, **k: dict({"align": "center", "fill_color": "#ffffff", "stroke": True, "stroke_width": 7, "stroke_color": "#2a1830", "shadow": True, "position": [W // 2, y]}, **k)
    tag = lambda x, col: dict(align="left", position=[x, 120], size=62, fill_color="#ffffff", stroke=False, shadow=False, background=True, background_color=col)
    for s in S:
        a, b = s["f0"], s["f0"] + s["frames"]
        k = S.index(s)
        if s["cap"] and not (k and S[k - 1]["cap"] == s["cap"]):
            while k + 1 < len(S) and S[k + 1]["cap"] == s["cap"]: k += 1
            text(s["cap"], a + 3, S[k]["f0"] + S[k]["frames"] - 2, cap(), (6, 5))
        if s["badge"] in ("BEFORE", "split"): text("  BEFORE  v1.1.3  ", a, b, tag(60, "#6a6470"), (4, 4))
        if s["badge"] == "AFTER": text("  AFTER  v1.1.4  ", a, b, tag(60, "#d8308c"), (4, 4))
        if s["badge"] == "split":
            text("  AFTER  v1.1.4  ", a, b, tag(W // 2 + 40, "#d8308c"), (4, 4))
        if s.get("card"):
            c = H // 2
            if s["card"] == "title":
                text("MiSide Peace Mode v1.1.4", a + 8, b - 4, cap(c - 60, size=150), (14, 10)); text("She feels alive now", a + 20, b - 4, cap(c + 90, size=92, fill_color="#ffd646"), (14, 10))
                text("Unofficial fan mod  ·  not affiliated with AIHASTO", a + 30, b - 4, cap(H - 100, size=46, stroke_width=4), (14, 10))
            else:
                text("Free download below", a + 8, b, cap(c - 120, size=140), (14, 20)); text(T.REPO_URL, a + 20, b, cap(c + 40, size=80, fill_color="#ffd646"), (14, 20))
                text("Found a bug? Tell me in the comments", a + 32, b, cap(c + 180, size=70), (14, 20))
                text("Music: Cappie's dance battle, MiSide © AIHASTO  ·  unofficial fan mod", a + 44, b, cap(H - 90, size=44, stroke_width=4), (14, 20))
    three = sum(s["frames"] for s in S[:3])
    text("  CC subtitles:  한국어 · English · 日本語 · 中文  ", 0, three, dict(cap(H - 130, size=58, font="Malgun Gothic", stroke=False, shadow=False), background=True, background_color="#301828d0"), (4, 6))
    r = run([("graphics.newText", x[0]) for x in X]); L = []
    for (spec, props, (i, o)), res in zip(X, r):
        L.append(("graphics.set", {"clip": res["clip"], "layer": 0, "props": props}))
        L += [("sequence.applyVideoTransition", {"clip": res["clip"], "effect": "cross_dissolve", "frames": n, "edge": e}) for n, e in ((i, "in"), (o, "out"))]
    run(L); print(f"built {T.PROJ}: {len(S)} cuts, {len(X)} texts, {secs:.1f} s")
    for s in S: print(f"  {s['f0'] / FPS:6.2f}  {'/'.join(s['clips'])}  {s['cap'] or s.get('card') or ''}")

def frames():
    timeline(); d = os.path.join(T.OUT, "check"); os.makedirs(d, exist_ok=True)
    for f in os.listdir(d): os.remove(os.path.join(d, f))
    from concurrent.futures import ThreadPoolExecutor
    def shot(k): s = S[k]; subprocess.run([T.CLI, "--project", T.PROJ, "render", "--seconds", f"{(s['f0'] + s['frames'] * 0.6) / FPS:.3f}", "--out", os.path.join(d, f"{k:02d}.png"), "--scale", "0.25"], capture_output=True)
    with ThreadPoolExecutor(4) as p: list(p.map(shot, range(len(S))))
    from PIL import Image
    im = Image.new("RGB", (5 * 384, -(-len(S) // 5) * 216))
    for k in range(len(S)): im.paste(Image.open(os.path.join(d, f"{k:02d}.png")).convert("RGB").resize((384, 216)), (k % 5 * 384, k // 5 * 216))
    im.save(os.path.join(T.OUT, "check.jpg"), quality=88)

# on-screen English -> Korean, Japanese, Chinese (YouTube subtitles)
TR = {
    "Same mod. One update later.": ("같은 모드, 업데이트 한 번 뒤", "同じMOD、アップデート1回あと", "同一个模组，仅仅一次更新之后"),
    "title": ("MiSide 평화 모드 v1.1.4 — 이제 정말 살아 있는 것 같아요", "MiSide 平和モード v1.1.4 — 本当に生きているみたい", "MiSide 和平模式 v1.1.4 — 她仿佛真的活了过来"),
    "She used to look past you": ("전에는 딴 데를 봤어요", "前は目が合いませんでした", "以前她总是看着别处"),
    "Now she finally looks at you": ("이제 드디어 눈을 마주쳐요", "ついに目が合うように", "现在她终于看着你了"),
    "Her hips move, and her feet stay on the floor": ("골반이 움직이고, 발은 바닥에 붙어 있어요", "腰が動き、足は床についたまま", "胯部会动，双脚稳稳踩在地上"),
    "Joy, level 1": ("기쁨 1단계", "喜び レベル1", "开心 1级"), "Joy, level 2": ("기쁨 2단계", "喜び レベル2", "开心 2级"),
    "Joy, level 3": ("기쁨 3단계", "喜び レベル3", "开心 3级"), "Joy, level 4!": ("기쁨 4단계!", "喜び レベル4！", "开心 4级！"),
    "Surprised": ("놀람", "びっくり", "惊讶"), "Laughing": ("웃음", "笑い", "大笑"), "Sulking": ("삐침", "すねる", "闹别扭"), "Angry": ("화남", "怒り", "生气"),
    "Yawning": ("하품", "あくび", "打哈欠"), "Teasing": ("놀리기", "からかう", "调皮"), "Touched": ("감동", "感動", "感动"), "Scared": ("겁먹음", "怖がる", "害怕"),
    "Thinking": ("생각 중", "考え中", "思考"), "Shrugging": ("으쓱", "肩をすくめる", "耸肩"),
    "Legs sinking into the sofa": ("다리가 소파에 파묻히던 버그", "足がソファに埋まるバグ", "腿陷进沙发的漏洞"),
    "Fixed: she really sits on it": ("고침: 이제 제대로 앉아요", "修正：ちゃんと座ります", "已修复：她真的坐在上面了"),
    "Hammer game: she sat off her chair": ("망치 게임: 의자에서 벗어나 앉던 버그", "ハンマーゲーム：椅子からずれて座るバグ", "锤子游戏：她坐在椅子外面"),
    "Fixed: on her chair, facing you": ("고침: 의자에 앉아 나를 봐요", "修正：椅子に座ってこちらを見ます", "已修复：坐在椅子上，面对着你"),
    "Meals: chairs pulled out, eyes on each other": ("식사: 의자를 빼고 앉아 서로 마주 봐요", "食事：椅子を引いて、向かい合って", "用餐：拉开椅子，面对面坐下"),
    "AI chat (sample reply): a face and a gesture for every sentence": ("AI 대화(예시 답변): 문장마다 표정과 몸짓이 바뀌어요", "AIチャット（返答例）：一文ごとに表情と仕草が変わります", "AI聊天（示例回复）：每句话都有表情和动作"),
    "Ask for a hug, and she really hugs you": ("안아 달라고 하면 진짜로 안아 줘요", "ハグを頼むと、本当に抱きしめてくれます", "想要拥抱，她真的会抱你"),
    "She even sings now": ("이제 노래도 불러요", "歌も歌います", "她现在还会唱歌"),
    "end": ("무료 다운로드는 설명란에 있어요. 버그를 찾으면 댓글로 알려 주세요!", "無料ダウンロードは概要欄から。バグを見つけたらコメントで教えてください！", "免费下载见简介。发现漏洞请在评论里告诉我！"),
}
EN = {"title": "MiSide Peace Mode v1.1.4 - She feels alive now", "end": "Free download in the description. Found a bug? Tell me in the comments!"}

def subs():
    timeline(); d = os.path.join(VID, "subs"); os.makedirs(d, exist_ok=True)
    ts = lambda f: "{:02d}:{:02d}:{:02d},{:03d}".format(f // FPS // 3600, f // FPS // 60 % 60, f // FPS % 60, f % FPS * 1000 // FPS)
    for n, lang in enumerate(("en", "ko", "ja", "zh-Hans")):
        out = []
        for s in S:
            k = s["cap"] or s.get("card")
            if s["cap"] and S.index(s) and S[S.index(s) - 1]["cap"] == s["cap"]: continue
            end = S.index(s)
            while s["cap"] and end + 1 < len(S) and S[end + 1]["cap"] == s["cap"]: end += 1
            if k: out.append(f"{len(out) + 1}\n{ts(s['f0'])} --> {ts(S[end]['f0'] + S[end]['frames'] - 3)}\n{EN.get(k, k) if n == 0 else TR[k][n - 1]}\n")
        open(os.path.join(d, lang + ".srt"), "w", encoding="utf-8").write("\n".join(out))
    print("subtitles:", len(out), "lines each")

if __name__ == "__main__":
    w = sys.argv[1] if len(sys.argv) > 1 else "build"
    {"build": build, "frames": frames, "subs": subs, "export": lambda: T.export("--draft" in sys.argv)}[w]()
