"""ご当地の届け先（漁港・温泉街）の看板とのれんの画像を作る。Resources/Signs/*.png"""
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "DekotoraLegend", "Resources", "Signs")
FONT = "/usr/share/fonts/opentype/noto/NotoSerifCJK-Black.ttc"
if not os.path.exists(FONT):
    FONT = "/usr/share/fonts/opentype/noto/NotoSansCJK-Black.ttc"
SANS = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"


def font(path, size):
    return ImageFont.truetype(path, size, index=0)


def board(name, w, h, text, bg, fg, edge, sub=None, size=None, glow=None):
    S = 2
    img = Image.new("RGB", (w * S, h * S), bg)
    d = ImageDraw.Draw(img)
    d.rectangle((6 * S, 6 * S, (w - 6) * S, (h - 6) * S), outline=edge, width=6 * S)
    d.rectangle((16 * S, 16 * S, (w - 16) * S, (h - 16) * S), outline=edge, width=2 * S)
    fs = size or int(h * 0.55)
    f = font(FONT, fs * S)
    cy = h * 0.5 if sub is None else h * 0.42
    if glow:
        g = Image.new("RGB", img.size, (0, 0, 0))
        gd = ImageDraw.Draw(g)
        gd.text((w * S / 2, cy * S), text, font=f, fill=glow, anchor="mm")
        g = g.filter(ImageFilter.GaussianBlur(10 * S))
        img = Image.blend(img, Image.composite(g, img, g.convert("L")), 0.6)
        d = ImageDraw.Draw(img)
    d.text((w * S / 2, cy * S), text, font=f, fill=fg, anchor="mm")
    if sub:
        d.text((w * S / 2, h * 0.8 * S), sub, font=font(SANS, int(h * 0.15) * S), fill=fg, anchor="mm")
    img = img.resize((w, h), Image.LANCZOS)
    img.save(os.path.join(OUT, name + ".png"))
    print("saved", name)


# 漁港：紺地に白、波の色の縁
board("port_gate", 1024, 160, "夜街道漁港", (12, 30, 70), (245, 250, 255), (90, 170, 230), size=104)
board("fish_market", 1024, 200, "夜街道漁協　魚市場", (240, 240, 236), (20, 40, 90), (30, 60, 120), sub="荷受け・セリ場　大型車はこちら", size=96)
# 温泉街：こげ茶の木の板に金の文字
board("onsen_gate", 1024, 180, "♨ 湯けむり温泉街", (58, 30, 16), (255, 214, 120), (190, 140, 60), size=104, glow=(255, 150, 40))
board("ryokan", 768, 200, "湯けむり旅館", (40, 22, 12), (255, 230, 170), (170, 120, 50), sub="創業明治二十年　御宿", size=104)

# のれん：藍色に白の「ゆ」、下に切れ込み
S = 2
w, h = 256, 320
img = Image.new("RGBA", (w * S, h * S), (24, 40, 88, 255))
d = ImageDraw.Draw(img)
d.text((w * S / 2, h * 0.45 * S), "ゆ", font=font(FONT, 200 * S), fill=(245, 245, 240, 255), anchor="mm")
for x in (w // 3, 2 * w // 3):
    d.rectangle(((x - 2) * S, int(h * 0.55) * S, (x + 2) * S, h * S), fill=(0, 0, 0, 0))
img = img.resize((w, h), Image.LANCZOS)
img.save(os.path.join(OUT, "noren.png"))
print("saved noren")
