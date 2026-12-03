"""
高速道路の案内標識・看板のテクスチャを作る。Pillow が必要。
  python make_signs.py 出力フォルダ
"""
import os
import sys

from PIL import Image, ImageDraw

from make_mural import load_font

GREEN = (0, 96, 60)
WHITE = (250, 250, 250)
YELLOW = (250, 205, 20)
ORANGE = (240, 110, 10)
BLACK = (15, 15, 15)


def board(w, h, bg, border, radius=28, width=10):
    img = Image.new("RGB", (w, h), bg)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([8, 8, w - 9, h - 9], radius=radius, outline=border, width=width)
    return img, d


def centered(d, box, text, size, fill):
    f = load_font(size)
    x0, y0, x1, y1 = box
    bb = d.textbbox((0, 0), text, font=f)
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    d.text((x0 + (x1 - x0 - tw) / 2 - bb[0], y0 + (y1 - y0 - th) / 2 - bb[1]), text, font=f, fill=fill)


def arrow_up_left(d, cx, cy, size, fill):
    """左斜め上を指す矢印。"""
    s = size
    d.polygon([(cx - s, cy - s), (cx + s * 0.1, cy - s), (cx - s * 0.25, cy - s * 0.65),
               (cx + s, cy + s * 0.6), (cx + s * 0.6, cy + s), (cx - s * 0.65, cy - s * 0.25),
               (cx - s, cy + s * 0.1)], fill=fill)


def make_all(out):
    os.makedirs(out, exist_ok=True)

    img, d = board(1050, 400, GREEN, WHITE)
    centered(d, (0, 30, 1050, 230), "夜街道 入口", 150, WHITE)
    centered(d, (0, 240, 1050, 370), "港・市場 方面", 84, WHITE)
    img.save(os.path.join(out, "entry.png"))

    img, d = board(512, 512, YELLOW, BLACK, radius=40, width=14)
    centered(d, (0, 60, 512, 260), "合流", 170, BLACK)
    centered(d, (0, 260, 512, 460), "注意", 170, BLACK)
    img.save(os.path.join(out, "merge.png"))

    img, d = board(1500, 480, YELLOW, BLACK, width=14)
    d.rectangle([40, 40, 430, 440], fill=ORANGE)
    centered(d, (40, 40, 430, 440), "工事中", 120, BLACK)
    centered(d, (450, 40, 1470, 240), "左2車線 規制", 140, BLACK)
    centered(d, (450, 240, 1470, 440), "右車線へ →", 140, BLACK)
    img.save(os.path.join(out, "work_ahead.png"))

    img = Image.new("RGB", (512, 512), BLACK)
    d = ImageDraw.Draw(img)
    for i in range(3):
        x = 60 + i * 140
        d.polygon([(x, 70), (x + 90, 70), (x + 230, 256), (x + 90, 442), (x, 442), (x + 140, 256)], fill=ORANGE)
    d.rectangle([4, 4, 507, 507], outline=YELLOW, width=10)
    img.save(os.path.join(out, "arrow_right.png"))

    for name, dist in (("exit_800", "800m"), ("exit_500", "500m")):
        img, d = board(1500, 480, GREEN, WHITE)
        centered(d, (40, 40, 980, 260), "市場 出口", 190, WHITE)
        centered(d, (40, 270, 980, 440), "中央卸売市場", 96, WHITE)
        d.line([(1000, 60), (1000, 420)], fill=WHITE, width=8)
        centered(d, (1010, 40, 1470, 440), dist, 170, WHITE)
        img.save(os.path.join(out, name + ".png"))

    img, d = board(1500, 480, GREEN, WHITE)
    arrow_up_left(d, 220, 240, 150, WHITE)
    centered(d, (420, 40, 1470, 260), "市場 出口", 190, WHITE)
    centered(d, (420, 270, 1470, 440), "左車線へ", 120, YELLOW)
    img.save(os.path.join(out, "exit_now.png"))

    img, d = board(512, 512, GREEN, WHITE, radius=40)
    arrow_up_left(d, 256, 190, 130, WHITE)
    centered(d, (0, 330, 512, 490), "出口", 150, WHITE)
    img.save(os.path.join(out, "exit_gore.png"))

    img, d = board(1500, 480, GREEN, WHITE)
    centered(d, (40, 40, 1470, 250), "次の出口", 170, WHITE)
    centered(d, (40, 250, 1470, 440), "30 km", 170, WHITE)
    img.save(os.path.join(out, "next_exit.png"))

    img, d = board(1600, 260, (245, 232, 200), (120, 30, 20), radius=10, width=12)
    centered(d, (0, 0, 1600, 260), "夜街道 中央卸売市場", 150, (90, 20, 15))
    img.save(os.path.join(out, "market.png"))

    img, d = board(1500, 250, (20, 50, 110), WHITE, radius=10, width=10)
    centered(d, (0, 0, 1500, 250), "夜街道運送 車庫", 150, WHITE)
    img.save(os.path.join(out, "depot.png"))
    print("done:", out)


if __name__ == "__main__":
    make_all(sys.argv[1] if len(sys.argv) > 1 else ".")


# =============================================================================
# 建物用：袖看板（縦長のネオン）と屋上広告。店名・社名はすべて架空
# =============================================================================
from PIL import ImageFilter  # noqa: E402

NEON_WORDS = [
    ("居酒屋", (255, 120, 40)), ("ラーメン", (255, 60, 60)), ("カラオケ", (255, 70, 200)),
    ("ホテル", (90, 200, 255)), ("喫茶", (255, 200, 90)), ("焼鳥", (255, 90, 40)),
    ("寿司", (120, 255, 200)), ("書店", (140, 170, 255)), ("薬局", (80, 255, 120)), ("銭湯", (90, 220, 255)),
]

ADS = [
    ("夜街道運送", "全国どこでも、夜通し走ります", (20, 50, 110), (255, 215, 90)),
    ("銀河ラーメン", "深夜2時まで営業中", (140, 20, 20), (255, 240, 200)),
    ("港町ビール", "今夜も、おつかれさま。", (15, 70, 60), (250, 230, 150)),
    ("月光カメラ", "夜景がきれいに撮れる", (25, 20, 50), (210, 210, 255)),
    ("流星タクシー", "呼べばすぐ来る", (200, 160, 20), (20, 20, 20)),
    ("波乗り保険", "もしもの時も、ご安心を", (240, 240, 240), (20, 60, 140)),
]


def make_neon(out):
    for i, (word, col) in enumerate(NEON_WORDS):
        w, h = 160, 600
        img = Image.new("RGB", (w, h), (8, 6, 10))
        glow = Image.new("RGB", (w, h), (0, 0, 0))
        d = ImageDraw.Draw(glow)
        n = len(word)
        size = min(120, int((h - 60) / n))
        f = load_font(size)
        for k, ch in enumerate(word):
            bb = d.textbbox((0, 0), ch, font=f)
            x = (w - (bb[2] - bb[0])) / 2 - bb[0]
            y = 30 + k * (h - 60) / n + ((h - 60) / n - (bb[3] - bb[1])) / 2 - bb[1]
            d.text((x, y), ch, font=f, fill=col)
        d.rectangle([6, 6, w - 7, h - 7], outline=col, width=5)
        blur = glow.filter(ImageFilter.GaussianBlur(9))
        img = Image.blend(img, blur, 0.75)
        img.paste(glow, (0, 0), glow.convert("L").point(lambda v: 255 if v > 40 else 0))
        img.save(os.path.join(out, "neon_%d.png" % i))


def make_ads(out):
    for i, (name, copy, bg, fg) in enumerate(ADS):
        w, h = 1200, 400
        img = Image.new("RGB", (w, h), bg)
        d = ImageDraw.Draw(img)
        d.rectangle([14, 14, w - 15, h - 15], outline=fg, width=8)
        centered(d, (40, 30, w - 40, 260), name, 170, fg)
        centered(d, (40, 260, w - 40, 370), copy, 64, fg)
        img.save(os.path.join(out, "ad_%d.png" % i))


def make_building_signs(out):
    os.makedirs(out, exist_ok=True)
    make_neon(out)
    make_ads(out)
    print("done:", out)
