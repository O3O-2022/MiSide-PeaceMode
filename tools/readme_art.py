"""The read-me's pictures from stills of the running game (dev_output/readme_art/src: cut-outs, screenshots, frames), laid
out in PhotoCraft (layered; the .psd files stay in dev_output/readme_art/out): the banner, a card per Mita, her emotions,
the photo poses; and with PIL the screenshots and the two moving pictures. No words but the mod's name in the pictures,
so every language's page can use them.
usage: python tools/readme_art.py [banner cards emotions photos screens moving]"""
import math, os, sys
from PIL import Image, ImageEnhance
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "video"))
from pc import PhotoCraft
REPO = os.path.dirname(HERE); WORK = os.path.join(REPO, "dev_output", "readme_art"); SRC = os.path.join(WORK, "src"); OUT = os.path.join(WORK, "out")
MEDIA = os.path.join(REPO, "docs", "media")
DARK = "#2a0a2e"


def cutout(name, h, box=None):
    """a cut-out trimmed to her, brightened a little, `h` high -> its file (under WORK) and size; box = (top, bottom) part of her height"""
    im = Image.open(os.path.join(SRC, "cut", name + ".png")).convert("RGBA"); im = im.crop(im.getchannel("A").getbbox())
    if box: im = im.crop((0, int(im.height * box[0]), im.width, int(im.height * box[1])))
    im = im.resize((round(im.width * h / im.height), h), Image.LANCZOS); a = im.getchannel("A")
    k = 1.0 if name.startswith("Chibi") else 1.13
    rgb = ImageEnhance.Color(ImageEnhance.Brightness(im.convert("RGB")).enhance(k)).enhance(1.0 if k == 1 else 1.22); rgb.putalpha(a)
    f = f"tmp_{name}_{h}.png"; rgb.save(os.path.join(WORK, f)); return f, rgb.size


def bounds(pc, layer): return next(l["bounds"] for l in pc.run("layer.list")["layers"] if l["id"] == layer)


def place(pc, f, x, y):
    r = pc.call("doc.place", {"path": f}); top = r.get("layer") if isinstance(r, dict) else None
    if top is None: top = pc.run("layer.list")["layers"][0]["id"]
    b = bounds(pc, top); pc.run("layer.translate", {"layer": top, "dx": round(x - b[0]), "dy": round(y - b[1])}); return top


def sticker(pc, w=7):
    pc.run("layer.layerStyle.stroke", {"size": w, "position": "outside", "color": "#ffffff"})
    pc.run("layer.layerStyle.dropShadow", {"color": DARK, "opacity": 45, "distance": 6, "size": 16, "angle": 100, "add": True})


def grad(a, b, angle=-60, style="linear"): return {"gradient": {"stops": [[0, a], [1, b]], "angle": angle, "style": style}}


def rays(pc, W, H, cx, cy, n=14, op=.13):
    R = W + H; subs = []
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + .5) / n
        subs.append({"knots": [[cx, cy], [cx + R * math.cos(a), cy + R * math.sin(a)], [cx + R * math.cos(b), cy + R * math.sin(b)]]})
    l = pc.run("shape.create", {"kind": "path", "fill": "#ffffff", "path": {"subpaths": subs}})["layer"]; pc.run("layer.setProps", {"layer": l, "opacity": op})


def words(pc, s, cx, y, size, color, font="Noto Sans KR", weight=900, stroke=0, shadow=True):
    l = pc.run("type.create", {"x": 0, "y": 200, "text": s, "font": font, "size": size, "color": color})["layer"]; pc.run("type.setStyle", {"layer": l, "weight": weight}, check=False)
    if stroke: pc.run("layer.layerStyle.stroke", {"size": stroke, "position": "outside", "color": DARK})
    if shadow: pc.run("layer.layerStyle.dropShadow", {"color": "#000000", "opacity": 55, "distance": 6, "size": 12, "angle": 100, "add": True})
    b = bounds(pc, l); pc.run("layer.translate", {"layer": l, "dx": round(cx - b[2] / 2 - b[0]), "dy": round(y - b[1])}); return l


def save(pc, name, psd=True):
    pc.call("doc.save", {"path": f"out/{name}.png"})
    if psd: pc.call("doc.save", {"path": f"out/{name}.psd"})
    pc.call("doc.close", {}, check=False)
    return os.path.join(OUT, name + ".png")


def webp(src, dst, size=None, q=88):
    im = Image.open(src); im = im.resize(size, Image.LANCZOS) if size else im
    im.save(os.path.join(MEDIA, dst), quality=q, method=6); print(dst, im.size, os.path.getsize(os.path.join(MEDIA, dst)) // 1024, "KB")


def banner(pc):
    W, H = 1280, 640
    pc.call("doc.new", {"width": W, "height": H})
    pc.run("shape.create", {"rect": [0, 0, W, H], "fill": grad("#ff86c8", "#7a2bd6", -70)}); rays(pc, W, H, 640, 470)
    # back row, then front
    for n, h, cx, top in [("Dreamer_v", 440, 118, 212), ("Kind_v", 440, 288, 212), ("Mila_laugh", 440, 1095, 212), ("ShortHairs_laugh", 440, 925, 212), ("cap_v", 460, 512, 212), ("Crazy_v", 460, 730, 212), ("Chibi_idle", 235, 1210, 414)]:
        f, (w, _) = cutout(n, h); place(pc, f, cx - w / 2, top); sticker(pc)
    l = words(pc, "MiSide Peace Mode", 640, 34, 104, "#ffffff", stroke=9); pc.run("type.setStyle", {"layer": l, "range": [7, 17], "color": "#ffe23d"})
    words(pc, "공포 0%, 미타와 보내는 하루  ·  A day with Mita, no horror", 640, 158, 27, "#ffffff", weight=800, stroke=5)
    p = pc.run("shape.create", {"kind": "roundedRect", "rect": [455, 588, 370, 36], "radii": 18, "fill": "#1c0e26"})["layer"]
    words(pc, "Unofficial fan mod · 비공식 팬 모드", 640, 597, 18, "#ffffff", weight=700, shadow=False)
    im = Image.open(save(pc, "banner")).convert("RGB"); im.save(os.path.join(MEDIA, "banner.png"), optimize=True); print("banner", os.path.getsize(os.path.join(MEDIA, "banner.png")) // 1024, "KB")


CARDS = [("crazy", "Crazy_wave", "#ff7a9c", "#d62a5e"), ("kind", "Kind_v", "#8fb8ff", "#4a56d8"), ("cap", "cap_v", "#6fd6ff", "#2c6fd6"), ("mila", "Mila_v", "#c6a4ff", "#7a3fd0"),
         ("sleepy", "Dreamer_v", "#ffb39a", "#d8567e"), ("short", "ShortHairs_laugh", "#ffd27a", "#f0803c"), ("chibi", "Chibi_idle", "#9df0cf", "#2fa88e")]


def cards(pc):
    W, H = 420, 480
    for mid, n, a, b in CARDS:
        pc.call("doc.new", {"width": W, "height": H, "background": "transparent"})
        for l in pc.run("layer.list")["layers"]: pc.run("layer.setProps", {"layer": l["id"], "visible": False}, check=False)
        pc.run("shape.create", {"kind": "roundedRect", "rect": [0, 0, W, H], "radii": 44, "fill": grad(a, b)})
        base = pc.run("layer.list")["layers"][0]["id"]
        rays(pc, W, H, W / 2, 210, 12, .14); pc.run("layer.createClippingMask", {})
        f, (w, h) = cutout(n, 470 if mid != "chibi" else 440); im = Image.open(os.path.join(WORK, f))
        # centred on her head: the middle of the top fifth's widest hair, not of the raised arm
        hb = im.crop((int(w * .3), 0, w, int(h * .16))).getchannel("A").getbbox(); hx = w * .3 + (hb[0] + hb[2]) / 2
        place(pc, f, (W / 2 + (W * .06 if "wave" in n else 0)) - hx, 40 if mid != "chibi" else 48); sticker(pc, 6); pc.run("layer.createClippingMask", {})
        webp(save(pc, "card_" + mid), f"mita_{mid}.webp")


def emotions(pc):
    W, H = 1280, 300; E = [("cap_laugh", "#ffd27a", "#ff8a4a"), ("cap_surprise", "#8fe3ff", "#3f8fe8"), ("cap_pout", "#ffa3b8", "#e0436f"), ("cap2_shy", "#ffb0de", "#d64bb0"), ("cap_angry", "#ff9a86", "#cf3340"), ("cap_chin", "#c6a4ff", "#7a3fd0")]
    pc.call("doc.new", {"width": W, "height": H, "background": "transparent"})
    for l in pc.run("layer.list")["layers"]: pc.run("layer.setProps", {"layer": l["id"], "visible": False}, check=False)
    for i, (n, a, b) in enumerate(E):
        x = 8 + i * 212; s = 204
        pc.run("shape.create", {"kind": "roundedRect", "rect": [x, 8, s, 284], "radii": 34, "fill": grad(a, b)})
        f, (w, h) = cutout(n, 268, (0, .66)); im = Image.open(os.path.join(WORK, f)); hb = im.crop((0, 0, w, int(h * .2))).getchannel("A").getbbox(); hx = (hb[0] + hb[2]) / 2
        place(pc, f, x + s / 2 - hx, 28); sticker(pc, 4); pc.run("layer.createClippingMask", {})
    webp(save(pc, "emotions"), "emotions.webp")


def photos(pc):
    W, H = 1280, 460
    pc.call("doc.new", {"width": W, "height": H})
    pc.run("shape.create", {"rect": [0, 0, W, H], "fill": grad("#3a1650", "#8a2f9c", -40)}); rays(pc, W, H, 640, 230, 16, .06)
    P = [("cap/v", (560, 0, 1360, 800), 36, 38, -5), ("ShortHairs/v", (520, 0, 1360, 840), 336, 22, 3), ("cap/cheer", (480, 0, 1480, 1000), 640, 38, -3), ("Mila/v", (520, 0, 1360, 840), 940, 22, 5)]
    for n, box, x, y, ang in P:
        im = Image.open(os.path.join(SRC, n + ".png")).convert("RGB").crop(box).resize((560, 560), Image.LANCZOS); im = ImageEnhance.Color(im).enhance(1.12)
        fr = Image.new("RGBA", (620, 740), "#fffaf4"); fr.paste(im, (30, 30)); fr = fr.rotate(ang, Image.BICUBIC, expand=True)
        fr = fr.resize((round(fr.width * .47), round(fr.height * .47)), Image.LANCZOS)
        f = "tmp_pol_%s.png" % n.replace("/", "_"); fr.save(os.path.join(WORK, f)); place(pc, f, x, y)
        pc.run("layer.layerStyle.dropShadow", {"color": "#000000", "opacity": 55, "distance": 10, "size": 22, "angle": 100})
    webp(save(pc, "photos"), "photo_poses.webp", q=86)


def screens(pc=None):
    for n in ("menu_ko", "menu_en", "photo_ko", "photo_en"): webp(os.path.join(SRC, "ui", n + ".png"), f"ui_{n}.webp", (1280, 720), 84)
    webp(os.path.join(SRC, "sofa", "tv_a.png"), "sofa_tv.webp", (960, 540), 84)


def moving(pc=None):
    fr = lambda n, i: Image.open(os.path.join(SRC, "fr", f"{n}_{i:03d}.png")).convert("RGB")
    def anim(frames, dst, size, ms, q):
        F = [f.resize(size, Image.LANCZOS) for f in frames]; p = os.path.join(MEDIA, dst)
        F[0].save(p, save_all=True, append_images=F[1:], duration=ms, loop=0, quality=q, method=6); print(dst, len(F), size, os.path.getsize(p) // 1024, "KB")
    anim([fr("rd_wave", i) for i in range(30)] + [fr("rd_laugh", i) for i in range(26)], "hero.webp", (800, 450), 110, 72)
    anim([fr("rd_read", i).crop((160, 0, 1120, 540)) for i in range(70, 100)], "sofa_read.webp", (640, 360), 110, 72)


if __name__ == "__main__":
    todo = sys.argv[1:] or ["screens", "moving", "banner", "cards", "emotions", "photos"]
    if set(todo) - {"screens", "moving"}:
        with PhotoCraft(WORK, WORK) as pc:
            for t in todo: globals()[t](pc)
    else:
        for t in todo: globals()[t]()
