"""The check before a release: a scripted day with every Mita in the real game, judged from the log.

  python tools/release_check.py                      all seven (about 10 minutes each; the PC's game is busy meanwhile)
  python tools/release_check.py --mita mila          one of them (small changes); --mita mila,cap for some
  python tools/release_check.py --scenes meal,sofa   only these scenes (never counts for a release)
  python tools/release_check.py --break headnull     an old bug switched back on: the check has to FAIL
                                                     (headnull: v1.1.7's camera, stillbody: the carrot)
  python tools/release_check.py --judge <log> --mita mila    judge a log again, without the game
  python tools/release_check.py --status             who has passed with the code as it is now

It builds the dev build of the source as it is, runs one game after another, puts the installed mod back, and writes
dev_output/release_check/: <mita>.log, <mita>_sheet.jpg (a picture of every scene - look at them), report.txt.
passed.json holds who passed with which source. tools/make_release.py refuses to build until all seven passed with
exactly the source it is about to build (the version number alone may differ).

Not covered: AI chat connections, other mods, other PCs."""
import argparse, glob, hashlib, json, math, os, re, shutil, subprocess, sys, time

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(REPO, "dev_output", "release_check")
PASSED = os.path.join(OUT, "passed.json")
MITAS = {"crazy": "미치광이 미타", "kind": "착한 미타", "cap": "캐피", "mila": "밀라", "sleepy": "잠꾸러기 미타",
         "short": "단발 미타", "chibi": "미니 미타"}
STAND = (1.60, 1.80)   # the camera's height on your feet (m)


# ---------------------------------------------------------------- the source this check stands for

def source_hash():
    """Everything that goes into the plugin: the code, the project file, the translations (the version number aside)."""
    h = hashlib.sha256()
    files = glob.glob(os.path.join(REPO, "PeaceMode", "*.cs")) + [os.path.join(REPO, "PeaceMode", "MiSidePeaceMode.csproj")] \
        + glob.glob(os.path.join(REPO, "lang", "*.json"))
    for f in sorted(files, key=lambda f: os.path.relpath(f, REPO).replace("\\", "/")):
        data = open(f, "rb").read().replace(b"\r\n", b"\n")
        if os.path.basename(f) == "Plugin.cs": data = re.sub(rb'Version = "[^"]+"', b'Version = ""', data)
        h.update(os.path.relpath(f, REPO).replace("\\", "/").encode() + b"\0" + hashlib.sha256(data).digest())
    return h.hexdigest()


def load_passed():
    try: return json.load(open(PASSED, encoding="utf-8"))
    except (OSError, ValueError): return {}


def missing_for_release():
    """The Mitas who have not passed the whole check with the source as it is now (make_release.py asks this)."""
    got = load_passed().get(source_hash(), {})
    return [m for m in MITAS if m not in got]


# ---------------------------------------------------------------- the day

class Day:
    """Writes the dev script and, beside it, what each point of it has to look like."""
    def __init__(self, mita):
        self.mita, self.cmds, self.checks, self.scene = mita, [], [], ""

    def do(self, *cmds): self.cmds += cmds

    def shot(self, label, title, **expect):
        """A picture and the camera's state. expect: y=(low, high), clip=True (you are held in an animation),
        bed="the log line of lying down", says=True (she says something)"""
        self.do(f"camstate {label}", f"screenshot rc_{label}.png", "wait 0.6")
        self.checks.append(dict(kind="shot", label=label, title=title, scene=self.scene, **expect))

    def free(self, label, title):
        """After a scene: on your feet, the view turns, you can walk away."""
        self.do("wait 1.5", f"camstate {label}", f"screenshot rc_{label}.png", "wait 0.6", "turn 60", "wait 0.8", f"camstate {label}_turn",
                # (first off to 1.4 m from her: she often stands right in front of you, and the straight way leads into her)
                "walkto mita 1.4 ~8", f"camstate {label}_step", "walkto 4.6 1.5 ~25", f"camstate {label}_walk")
        self.checks.append(dict(kind="free", label=label, title=title, scene=self.scene))

    def play(self, game):
        self.do("walkto mita 1.4 ~25", "lookat mita", "wait 1", "peacemenu", "pickwhen 같이 놀자", "pickwhen 원작 미니게임", f"pickwhen {game}")

    def carrot(self):
        self.do("cook", "wait 14", "click Interactive CarrotCut", "wait 5")

    # each scene starts and ends with you free in the house

    def start(self):
        self.free("start", "시작")
        # (you meet her and she greets you: nothing in the house is open to you before that)
        self.do("walkto mita 1.4 ~40", "lookat mita", "wait 3", "greet", "wait 2", "waitidle 90", "aff 80", "peacetime 11:00")

    def cook(self):
        self.carrot()
        self.shot("cut", "당근 썰기", y=(1.36, 1.56), clip=True)
        for _ in range(45): self.do("cut", "wait 0.55")
        self.do("wait 7")
        self.shot("cook_meal", "요리 끝 → 식탁", y=(1.15, 1.42), clip=True)
        self.do("eat", "waitidle 120")
        self.free("cook_after", "요리 뒤")

    def meal(self):
        self.do("peacetime 12:30", "mealnow", "wait 10")
        self.shot("meal", "식사", y=(1.15, 1.42), clip=True)
        self.do("eat", "waitidle 120")
        self.free("meal_after", "식사 뒤")

    def cards(self):
        self.do("peacetime 15:00")
        self.play("카드 게임")
        self.do("wait 18")
        self.shot("cards", "카드 게임", y=(0.90, 1.18), clip=True)
        self.do("probe endcards", "wait 6", "waitidle 60")
        self.free("cards_after", "카드 뒤")

    def sofa(self, label, title):
        self.do("peacetime 15:00", "lounge tv", "wait 9")
        self.shot(label, title, y=(1.25, 1.50), clip=True)
        self.do("waitidle 90")
        self.free(label + "_after", title + " 뒤")

    def cutstop(self):
        self.carrot()
        self.do("cut", "wait 1", "game follow", "wait 2", "game stay", "wait 2", "waitidle 60")
        self.sofa("sofa_cut", "썰다 그만두고 소파")

    def hug(self):
        self.do("walkto mita 1.4 ~25", "lookat mita", "wait 1", "act hug", "wait 5")
        # (the mini Mita has a body of her own: she answers a hug in words, and you stand by the bed while she sleeps)
        if self.mita == "chibi": self.shot("hug", "포옹 (말로)", y=(1.60, 1.80), says=True)
        else: self.shot("hug", "포옹", y=(1.55, 1.90), clip=True)
        self.do("wait 6", "waitidle 60")
        self.sofa("sofa_hug", "포옹하고 소파")

    def tv(self):
        self.carrot()
        self.play("TV 게임")   # (you walk away from the half cut carrot)
        self.do("wait 24")
        self.shot("tv", "썰다 말고 TV 게임", y=(1.20, 1.52), clip=True)
        self.do("probe endtv", "wait 10", "waitidle 60")
        self.free("tv_after", "TV 뒤")
        self.sofa("sofa_tv", "TV 게임하고 소파")

    def sleep(self):
        self.do("peacetime 23:10", "sleepnow", "wait 12")
        self.shot("bed", "잠자리", bed="pose: body MitaPerson" if self.mita == "chibi" else "you lie down facing her")
        self.do("waitidle 150")
        self.free("wake", "일어난 뒤")


SCENES = ["start", "cook", "meal", "cards", "cutstop", "hug", "tv", "sleep"]


def make_day(mita, scenes, broken=None):
    d = Day(mita)
    d.do("name", "screen 960 540")
    if broken: d.do(f"blendtest {broken}")
    d.do("calm", "wait 22", f"peace {mita}", "waitready 240", "wait 3", "waitimports 300")
    for s in ["start"] + [s for s in scenes if s != "start"]:
        d.scene = s
        d.do(f"camstate scene_{s}")   # (where this scene's part of the log begins)
        getattr(d, s)()
    d.do("camstate the_end", "quit")
    return d


# ---------------------------------------------------------------- the verdict

CAM = re.compile(r"\[dev\] camstate (\w+): bodyYaw=([-\d.]+) camYaw=([-\d.]+).*?animRun=(\w+) dontMove=(\w+) stopMouse=(\w+) "
                 r"camParent=(.*?) fwdDot=\S+ body=\(([^)]*)\) cam=\(([^)]*)\)")
# (known and harmless: BepInEx's note at every start, strokes on a carrot that is already cut, sounds of the weather,
#  her walking put back on by the safety net)
HARMLESS = re.compile(r"is not registered in il2cpp|\[dev\] cut: System\.IndexOutOfRange|\[weather\] rain sound|\[safety\] her agent was off"
                      r"|Il2CppInterop\] (Method|Class)|\[lang\] no \w+ table")
TROUBLE = re.compile(r"^\[(Error|Fatal)|^\[Warning:MiSide Peace Mode\].*(Exception|timed out|not ready|failed)", re.I)


def judge(log, day):
    """[(title, ok, why)] for every check, plus one row for errors and one for the run itself; log: its text"""
    lines = log.splitlines()
    states, at = {}, {}
    for i, l in enumerate(lines):
        m = CAM.search(l)
        if not m: continue
        label, body_yaw, cam_yaw, run, dont, stop, parent, body, cam = m.groups()
        vec = lambda s: tuple(float(x) for x in s.split(","))
        states[label] = dict(yaw=float(body_yaw), run=run == "True", held=dont == "True" or stop == "True", parent=parent.strip(),
                             body=vec(body), cam=vec(cam))
        at[label] = i
    rows, seen_scenes = [], set()

    def standing(s):
        why = []
        if not STAND[0] <= s["cam"][1] <= STAND[1]: why.append(f"카메라 높이 {s['cam'][1]:.2f}")
        if s["run"]: why.append("아직 장면에 묶여 있음")
        if s["held"]: why.append("움직임이 잠겨 있음")
        if s["parent"] != "HeadPlayer": why.append(f"카메라가 {s['parent']}에 붙어 있음")
        return why

    for c in day.checks:
        label, why = c["label"], []
        s = states.get(label)
        if s is None: rows.append((label, c["title"], False, "여기까지 못 감")); continue
        if c["kind"] == "free":
            why += standing(s)
            turned, stepped, walked = (states.get(label + x) for x in ("_turn", "_step", "_walk"))
            if turned is None or walked is None: why.append("돌아보기·걷기를 못 함")
            else:
                deg = abs((turned["yaw"] - s["yaw"] + 180) % 360 - 180)
                if deg < 40: why.append(f"시점이 안 돌아감 ({deg:.0f}°)")
                moved = max(math.hypot(w["body"][0] - s["body"][0], w["body"][2] - s["body"][2]) for w in (stepped or walked, walked))
                if moved < 0.3: why.append(f"못 걸어감 ({moved:.2f} m)")
                why += [x for x in standing(walked) if x not in why]   # (and nothing takes the view away again)
        else:
            if "y" in c and not c["y"][0] <= s["cam"][1] <= c["y"][1]:
                why.append(f"카메라 높이 {s['cam'][1]:.2f} (정상 {c['y'][0]:.2f}~{c['y'][1]:.2f})")
            if c.get("clip") and not s["run"]: why.append("장면이 시작되지 않음")
            if c.get("bed") or c.get("says"):
                part = "\n".join(lines[at.get("scene_" + c["scene"], 0):at[label]])
                if c.get("bed") and c["bed"] not in part: why.append("눕지 않음")
                if c.get("says") and "] say t=" not in part: why.append("대답이 없음")
        rows.append((label, c["title"], not why, ", ".join(why)))

    trouble = {}
    for l in lines:
        if not TROUBLE.search(l) or HARMLESS.search(l): continue
        trouble[l.strip()[:200]] = trouble.get(l.strip()[:200], 0) + 1
    rows.append(("errors", "새 오류", not trouble, " / ".join(f"{k} (x{n})" for k, n in list(trouble.items())[:4])))
    ended = "the_end" in states and "save folder restored" in log
    rows.append(("end", "끝까지 진행", ended, "" if ended else "중간에 멈춤"))
    return rows


# ---------------------------------------------------------------- the pictures

def make_sheet(mita, day, rows, folder, out):
    from PIL import Image, ImageDraw, ImageFont
    verdict = {r[0]: r for r in rows}
    try: font = ImageFont.truetype("malgun.ttf", 15)
    except OSError: font = ImageFont.load_default()
    w, h, cap, cols = 480, 270, 26, 4
    n = len(day.checks)
    sheet = Image.new("RGB", (w * cols, (h + cap) * ((n + cols - 1) // cols)), (18, 18, 24))
    draw = ImageDraw.Draw(sheet)
    for i, c in enumerate(day.checks):
        x, y = i % cols * w, i // cols * (h + cap)
        f = os.path.join(folder, c["label"] + ".png")
        if os.path.exists(f): sheet.paste(Image.open(f).convert("RGB").resize((w - 4, h - 2)), (x, y + cap))
        _, title, ok, why = verdict[c["label"]]
        draw.text((x + 6, y + 3), f"{'O' if ok else 'X'} {title}  {why}"[:60], font=font, fill=(150, 230, 160) if ok else (255, 110, 110))
    sheet.save(out, quality=88)


# ---------------------------------------------------------------- the game

def running(name):
    out = subprocess.run(["tasklist", "/FI", f"IMAGENAME eq {name}", "/NH"], capture_output=True).stdout
    return name.lower().encode() in out.lower()


def find_game():
    for g in (os.path.dirname(REPO), r"D:\SteamLibrary\steamapps\common\MiSide", r"C:\Program Files (x86)\Steam\steamapps\common\MiSide"):
        if os.path.exists(os.path.join(g, "MiSideFull.exe")): return g
    sys.exit("MiSide not found")


def build(game):
    out = os.path.join(OUT, "bin")
    subprocess.run(["dotnet", "build", os.path.join(REPO, "PeaceMode", "MiSidePeaceMode.csproj"), "-c", "Release", "-o", out,
                    "-p:PeaceDev=true", f"-p:GameDir={game}", "-v", "q", "-nologo"], check=True, stdout=subprocess.DEVNULL)
    return os.path.join(out, "MiSidePeaceMode.dll")


def run_game(game, script, timeout):
    """One game with that dev script; returns its log ('' if the mod never loaded)."""
    config = os.path.join(game, "BepInEx", "config")
    log = os.path.join(game, "BepInEx", "LogOutput.log")
    with open(os.path.join(config, "peacemode_dev.txt"), "w", encoding="utf-8") as f: f.write("\n".join(script) + "\n")
    t0 = time.time()
    p = subprocess.Popen(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", os.path.join(REPO, "PeaceMode", "run_dev.ps1"),
                          "-Timeout", str(timeout), "-GameDir", game], stdout=subprocess.DEVNULL)
    loaded = False
    while p.poll() is None:
        time.sleep(2)
        if loaded or time.time() - t0 < 80: continue
        text = open(log, encoding="utf-8", errors="replace").read() if os.path.getmtime(log) > t0 else ""
        loaded = "MiSide Peace" in text
        if not loaded:   # (now and then the game comes up without its mods: close it - it is the one started here)
            subprocess.run(["taskkill", "/F", "/IM", "MiSideFull.exe"], capture_output=True)
            p.wait()
            return ""
    return open(log, encoding="utf-8", errors="replace").read() if os.path.getmtime(log) > t0 else ""


def check_mita(game, mita, scenes, broken):
    day = make_day(mita, scenes, broken)
    config = os.path.join(game, "BepInEx", "config")
    name = mita + (f"_{broken}" if broken else "")
    folder = os.path.join(OUT, name)
    shutil.rmtree(folder, ignore_errors=True)
    os.makedirs(folder)
    for f in glob.glob(os.path.join(config, "rc_*.png")): os.remove(f)
    log = run_game(game, day.cmds, 1500) or run_game(game, day.cmds, 1500)
    open(os.path.join(OUT, name + ".log"), "w", encoding="utf-8").write(log)
    for f in glob.glob(os.path.join(config, "rc_*.png")): shutil.move(f, os.path.join(folder, os.path.basename(f)[3:]))
    rows = judge(log, day)
    make_sheet(mita, day, rows, folder, os.path.join(OUT, name + "_sheet.jpg"))
    return rows


def show(mita, rows, minutes=None):
    bad = [r for r in rows if not r[2]]
    lines = [f"{'통과' if not bad else '실패'}  {MITAS[mita]} ({mita})  {len(rows) - len(bad)}/{len(rows)}" + (f"  {minutes:.1f}분" if minutes else "")]
    lines += [f"    X {title}: {why}" for _, title, ok, why in rows if not ok]
    return "\n".join(lines)


def main():
    sys.stdout.reconfigure(encoding="utf-8", line_buffering=True)
    a = argparse.ArgumentParser()
    a.add_argument("--mita"); a.add_argument("--scenes"); a.add_argument("--break", dest="broken", choices=["headnull", "stillbody"])
    a.add_argument("--judge"); a.add_argument("--status", action="store_true")
    a = a.parse_args()
    mitas = a.mita.split(",") if a.mita else list(MITAS)
    scenes = a.scenes.split(",") if a.scenes else SCENES
    if any(m not in MITAS for m in mitas) or any(s not in SCENES for s in scenes): sys.exit(f"mitas: {list(MITAS)}, scenes: {SCENES}")
    if a.status:
        left = missing_for_release()
        print("출시 가능: 7명 모두 지금 코드로 통과" if not left else "아직 통과 안 함: " + ", ".join(MITAS[m] for m in left))
        return 0 if not left else 1
    if a.judge:
        rows = judge(open(a.judge, encoding="utf-8", errors="replace").read(), make_day(mitas[0], scenes, a.broken))
        print(show(mitas[0], rows))
        return 0 if all(r[2] for r in rows) else 1

    game = find_game()
    plugin = os.path.join(game, "BepInEx", "plugins", "MiSidePeaceMode.dll")
    kept = os.path.join(OUT, "installed_before.dll")   # (still there: the last check was cut short, this is the real one)
    if running("MiSideFull.exe"): sys.exit("게임이 켜져 있어요. 끄고 다시 실행하세요.")
    if not running("steam.exe"): sys.exit("Steam이 꺼져 있어요.")
    os.makedirs(OUT, exist_ok=True)
    source = source_hash()
    dll = build(game)
    if not os.path.exists(kept): shutil.copy2(plugin, kept)
    report, all_ok = [], True
    try:
        for m in mitas:
            if running("MiSideFull.exe"): report.append("게임이 켜져 있어서 멈춤"); print(report[-1]); all_ok = False; break
            shutil.copy2(dll, plugin)
            t = time.time()
            rows = check_mita(game, m, scenes, a.broken)
            ok = all(r[2] for r in rows)
            all_ok &= ok
            report.append(show(m, rows, (time.time() - t) / 60))
            print(report[-1])
            if scenes == SCENES and not a.broken and source_hash() == source:
                passed = load_passed()
                got = passed.setdefault(source, {})
                got.pop(m, None)
                if ok: got[m] = time.strftime("%Y-%m-%d %H:%M")
                json.dump(passed, open(PASSED, "w", encoding="utf-8"), indent=1)
    finally:
        if not running("MiSideFull.exe"):
            shutil.copy2(kept, plugin)
            os.remove(kept)
        dev = os.path.join(game, "BepInEx", "config", "peacemode_dev.txt")
        if os.path.exists(dev): os.remove(dev)
        open(os.path.join(OUT, "report" + (f"_{a.broken}" if a.broken else "") + ".txt"), "w", encoding="utf-8").write("\n".join(report) + "\n")
    return 0 if all_ok else 1


if __name__ == "__main__": sys.exit(main())
