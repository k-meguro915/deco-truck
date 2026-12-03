"""車内ナビの右側のメニュー（地図・高速道・実車・連絡・撮影）の画像を作る。Resources/NavMenu.png"""
import os
from PIL import Image, ImageDraw, ImageFont

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "DekotoraLegend", "Resources", "NavMenu.png")
FONT = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
W, H = 704, 256   # 縦長タブレットの下の帯（地図の下に横一列）
S = 2
img = Image.new("RGB", (W * S, H * S), (14, 18, 24))
d = ImageDraw.Draw(img)
f = ImageFont.truetype(FONT, 30 * S, index=0)
fs = ImageFont.truetype(FONT, 20 * S, index=0)

items = ["地図", "高速道", "実車", "連絡", "撮影"]
bw, gap, x0, y0, bh = 128, 9, 10, 14, 228
for i, name in enumerate(items):
    x = x0 + i * (bw + gap)
    on = i == 0
    fill = (0, 132, 110) if on else (34, 44, 54)
    d.rounded_rectangle((x * S, y0 * S, (x + bw) * S, (y0 + bh) * S), radius=14 * S, fill=fill, outline=(70, 90, 100), width=2 * S)
    cx, cy = (x + bw / 2) * S, (y0 + 82) * S
    col = (240, 245, 245)
    k = 1.5
    def P(a, b):
        return (cx + a * S * k, cy + b * S * k)
    if i == 0:      # 地図
        d.polygon([P(-22, -18), P(-7, -24), P(7, -18), P(22, -24), P(22, 18), P(7, 24), P(-7, 18), P(-22, 24)], outline=col, width=4 * S)
    elif i == 1:    # 高速道
        d.polygon([P(-6, -22), P(6, -22), P(22, 22), P(-22, 22)], outline=col, width=4 * S)
        d.line((*P(0, -16), *P(0, 18)), fill=col, width=4 * S)
    elif i == 2:    # 実車
        d.rectangle((*P(-24, -14), *P(6, 10)), outline=col, width=4 * S)
        d.rectangle((*P(6, -4), *P(22, 10)), outline=col, width=4 * S)
        for xx in (-14, 14):
            d.ellipse((*P(xx - 6, 8), *P(xx + 6, 20)), outline=col, width=4 * S)
    elif i == 3:    # 連絡
        d.arc((*P(-22, -22), *P(22, 22)), 120, 330, fill=col, width=8 * S)
    else:           # 撮影
        d.rounded_rectangle((*P(-22, -14), *P(22, 18)), radius=5 * S, outline=col, width=4 * S)
        d.ellipse((*P(-9, -6), *P(9, 12)), outline=col, width=4 * S)
        d.rectangle((*P(-8, -20), *P(6, -14)), fill=col)
    d.text(((x + bw / 2) * S, (y0 + 182) * S), name, font=f, fill=(245, 250, 250), anchor="mm")

img = img.resize((W, H), Image.LANCZOS)
img.save(OUT)
print("saved", OUT)
