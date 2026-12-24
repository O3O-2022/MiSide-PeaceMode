"""v1.1.4 thumbnail: Cappie waving, cut out (dev_output/video114/thumb2/hero.png), on a pink burst, with three of the
new emotions as cards. usage: python tools/video/thumb114.py -> dev_output/video114/final/thumb_v2.jpg"""
import math, os
import cv2, numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont
REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
D = os.path.join(REPO, "dev_output", "video114", "thumb2")
W, H, K = 1280, 720, 2
w, h = W * K, H * K
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/seguibl.ttf", s * K)

def hero():
    im = cv2.imread(os.path.join(D, "hero.png"), -1); bgr, a = im[..., :3].copy(), im[..., 3].copy()
    cv2.fillPoly(a, [np.array([(930, 636), (968, 570), (1040, 570), (1040, 704), (1011, 704), (983, 645)], np.int32)], 0)
    ring = np.zeros(a.shape, np.uint8); cv2.circle(ring, (640, 720), 15, 255, -1)
    bgr = cv2.inpaint(bgr, ring, 5, cv2.INPAINT_TELEA)
    p = Image.fromarray(cv2.cvtColor(np.dstack([bgr, a]), cv2.COLOR_BGRA2RGBA))
    rgb = ImageEnhance.Contrast(ImageEnhance.Color(ImageEnhance.Brightness(p.convert("RGB")).enhance(1.13)).enhance(1.25)).enhance(1.06)
    rgb.putalpha(p.getchannel("A")); return rgb

def grow(a, r): return a.filter(ImageFilter.GaussianBlur(r)).point(lambda v: min(255, max(0, (v - 18) * 9)))

def background():
    y, x = np.mgrid[0:h, 0:w].astype(np.float32); cx, cy = w * .69, h * .5
    r = np.clip(np.hypot(x - cx, y - cy) / (w * .72), 0, 1)[..., None]
    c = np.array([255, 150, 205]) * (1 - r) + np.array([122, 30, 170]) * r
    ray = (np.sin(np.arctan2(y - cy, x - cx) * 14 + 1.57) > 0)[..., None]
    im = Image.fromarray(np.clip(c + ray * 20, 0, 255).astype(np.uint8)).convert("RGBA")
    return im.filter(ImageFilter.GaussianBlur(1.5))

def card(name, box, size, angle):
    im = Image.open(os.path.join(D, name + ".png")).convert("RGB").crop(box).resize((size * K, size * K), Image.LANCZOS)
    im = ImageEnhance.Color(ImageEnhance.Brightness(im).enhance(1.12)).enhance(1.25)
    b = 7 * K; s = size * K + 2 * b
    out = Image.new("RGBA", (s, s)); d = ImageDraw.Draw(out); d.rounded_rectangle((0, 0, s - 1, s - 1), 26 * K, fill="white")
    m = Image.new("L", im.size); ImageDraw.Draw(m).rounded_rectangle((0, 0, im.width - 1, im.height - 1), 20 * K, fill=255)
    out.paste(im, (b, b), m); return out.rotate(angle, Image.BICUBIC, expand=True)

def drop(base, layer, xy, blur=14, dy=8, alpha=.55):
    full = Image.new("RGBA", base.size); full.paste(layer, (int(xy[0] * K), int(xy[1] * K)), layer)
    a = full.getchannel("A").filter(ImageFilter.GaussianBlur(blur * K)).point(lambda v: int(v * alpha))
    sh = Image.new("RGBA", base.size, (40, 0, 50, 0)); sh.putalpha(a)
    base.alpha_composite(sh.transform(base.size, Image.AFFINE, (1, 0, 0, 0, 1, -dy * K))); base.alpha_composite(full)

def words(s, size, fill, stroke):
    f = F(size); x0, y0, x1, y1 = f.getbbox(s, stroke_width=stroke * K)
    im = Image.new("RGBA", (x1 - x0, y1 - y0)); ImageDraw.Draw(im).text((-x0, -y0), s, font=f, fill=fill, stroke_width=stroke * K, stroke_fill="#2b0836"); return im

def main():
    base = background(); p = hero()
    z = .66 * K; p = p.crop((190, 80, 1190, 1440)); p = p.resize((int(p.width * z), int(p.height * z)), Image.LANCZOS)
    pad = Image.new("RGBA", (p.width + 80, p.height + 80)); pad.paste(p, (40, 40)); a = pad.getchannel("A")
    st = Image.new("RGBA", pad.size, "white"); st.putalpha(grow(a, 9 * K / 1.4))
    ol = Image.new("RGBA", pad.size, "#120818"); ol.putalpha(grow(a, 1.6 * K)); st.alpha_composite(ol); st.alpha_composite(pad)
    drop(base, st, (585, 0))
    drop(base, words("SHE FEELS", 92, "white", 9), (34, 52))
    drop(base, words("ALIVE!", 172, "#ffe23d", 12), (30, 150))
    for n, box, x, y, ang in [("pout", (1060, 160, 1520, 620), 30, 426, 4), ("surprise", (1085, 170, 1545, 630), 230, 442, -3), ("laugh", (1095, 165, 1555, 625), 430, 426, 4)]:
        drop(base, card(n, box, 188, ang), (x, y), 10, 6)
    out = os.path.join(REPO, "dev_output", "video114", "final", "thumb_v2.jpg")
    base.convert("RGB").resize((W, H), Image.LANCZOS).save(out, quality=93); print(out, os.path.getsize(out))

main()
