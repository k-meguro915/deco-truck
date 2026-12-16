# 浮世絵調の大波の荷台絵（デコトラ・レジェンド用、資料 11・12・19 枚目の赤×銀×大波の車に合わせる）
#   python3 make_wave_mural.py 出力フォルダ
#   Mural_6.png（横 4:1）・MuralRear_6.png（後ろの扉 1:1）を書き出す。文字は入れない（ゲームの中で上に描く）
import math, os, random, sys
import cairocffi as cairo
import numpy as np
from PIL import Image, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
INDIGO = (0.07, 0.12, 0.30)
PRUSSIAN = (0.13, 0.30, 0.55)
LIGHTBLUE = (0.45, 0.62, 0.80)
FOAM = (0.97, 0.97, 0.95)
SILVER_HI = (0.90, 0.91, 0.93)
SILVER_LO = (0.66, 0.69, 0.73)
CRIMSON = (0.62, 0.04, 0.07)
CRIMSON_HI = (0.80, 0.08, 0.10)


def lerp(a, b, t):
    return a + (b - a) * t


def spiral(cx, cy, r0, r1, a0, a1, n=160, sx=1.0):
    """中心 (cx,cy)、角度 a0→a1 で半径 r0→r1 の渦（画面の y は下向き）。sx で横に伸ばす。"""
    pts = []
    for i in range(n + 1):
        t = i / n
        a = lerp(a0, a1, t)
        r = lerp(r0, r1, t ** 0.9)
        pts.append((cx + math.cos(a) * r * sx, cy - math.sin(a) * r))
    return pts


def poly(ctx, pts, close=True):
    ctx.move_to(*pts[0])
    for p in pts[1:]:
        ctx.line_to(*p)
    if close:
        ctx.close_path()


def normals(pts):
    out = []
    for i in range(len(pts)):
        a = pts[max(0, i - 1)]
        b = pts[min(len(pts) - 1, i + 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dx, dy) or 1.0
        out.append((dy / l, -dx / l))   # 進む向きに対して左
    return out


def offset(pts, d):
    ns = normals(pts)
    if callable(d):
        return [(p[0] + n[0] * d(i / (len(pts) - 1)), p[1] + n[1] * d(i / (len(pts) - 1))) for i, (p, n) in enumerate(zip(pts, ns))]
    return [(p[0] + n[0] * d, p[1] + n[1] * d) for p, n in zip(pts, ns)]


def claw(ctx, base, dirv, fwd, length, width, curl, rng):
    """波頭の爪（指のように分かれて前へ巻く泡）。base から dirv の向きへ伸び、fwd の側へ巻く。"""
    n = 10
    pts_l, pts_r = [], []
    x, y = base
    ang = math.atan2(dirv[1], dirv[0])
    turn = curl * (1 if (fwd[0] * -dirv[1] + fwd[1] * dirv[0]) > 0 else -1)
    step = length / n
    for i in range(n + 1):
        t = i / n
        w = width * (1 - t) ** 0.8 * 0.5
        nx, ny = -math.sin(ang), math.cos(ang)
        pts_l.append((x + nx * w, y + ny * w))
        pts_r.append((x - nx * w, y - ny * w))
        x += math.cos(ang) * step
        y += math.sin(ang) * step
        ang += turn / n * (0.6 + 1.4 * t)
    poly(ctx, pts_l + pts_r[::-1])
    ctx.fill()


def foam_edge(ctx, edge, fwd_sign, scale, rng, density=1.0, inner=None):
    """波の縁（edge は波の外側へ向かう左手の法線）に白い泡の帯と爪を描く。"""
    ns = normals(edge)
    # 帯
    band = offset(edge, lambda t: -scale * (0.10 + 0.25 * t))
    poly(ctx, edge + band[::-1])
    ctx.set_source_rgb(*FOAM)
    ctx.fill()
    # 爪
    L = 0.0
    for i in range(1, len(edge)):
        L += math.hypot(edge[i][0] - edge[i - 1][0], edge[i][1] - edge[i - 1][1])
    count = int(L / (scale * 0.22) * density)
    for k in range(count):
        t = (k + rng.uniform(0.2, 0.8)) / count
        i = min(len(edge) - 1, int(t * (len(edge) - 1)))
        p, n = edge[i], ns[i]
        j = min(len(edge) - 1, i + 1)
        tv = (edge[j][0] - edge[max(0, i - 1)][0], edge[j][1] - edge[max(0, i - 1)][1])
        tl = math.hypot(*tv) or 1
        tv = (tv[0] / tl * fwd_sign, tv[1] / tl * fwd_sign)
        size = scale * (0.18 + 0.35 * t) * rng.uniform(0.7, 1.2)
        d = (n[0] * 0.6 + tv[0] * 0.8, n[1] * 0.6 + tv[1] * 0.8)
        dl = math.hypot(*d) or 1.0
        d = (d[0] / dl, d[1] / dl)
        ctx.set_source_rgb(*FOAM)
        # 指が 3〜4 本に分かれる
        fingers = rng.randint(3, 4)
        for f in range(fingers):
            spread = (f - (fingers - 1) / 2) * 0.35
            ca, sa = math.cos(spread), math.sin(spread)
            dd = (d[0] * ca - d[1] * sa, d[0] * sa + d[1] * ca)
            claw(ctx, (p[0] - n[0] * size * 0.1, p[1] - n[1] * size * 0.1), dd, tv, size * rng.uniform(0.9, 1.3),
                 size * 0.20, rng.uniform(2.6, 3.6), rng)


def big_wave(ctx, cx, cy, R, rng, sx=1.0, direction=1, backx=None):
    """巻き込む大波。direction=1 で右へ巻く。"""
    d = direction
    # 外側の縁：後ろの裾 → 渦の外側（上を回って前へ、内へ巻き込む）
    a0 = math.pi * (0.85 if d > 0 else 0.15)
    sweep = -math.pi * 1.55 * d
    outer = spiral(cx, cy, R, R * 0.28, a0, a0 + sweep, 220, sx)
    inner = spiral(cx, cy, R * 0.74, R * 0.05, a0 + 0.25 * -d * -1, a0 + sweep + 0.1 * d, 220, sx)
    # 後ろの裾（左下へ長く伸びる斜面）
    if backx is None:
        backx = cx - d * R * 2.6 * sx
    tail_top = outer[0]
    base_y = cy + R * 1.35
    tail = [(backx, base_y)]
    for i in range(1, 25):
        t = i / 24
        x = lerp(backx, tail_top[0], t)
        y = lerp(base_y, tail_top[1], t ** 1.6)
        tail.append((x, y))
    body_outer = tail + outer[1:]
    # 体：外の縁と内の縁の間（内側の筒は背景が見える）
    inner_r = inner[::-1]
    # 前の面：内の縁の始まりから、手前へ張り出しながら裾へ下りる（くぼんだ面）
    p0 = inner[0]
    face = []
    for i in range(1, 25):
        t = i / 24
        x = p0[0] + d * R * 0.55 * sx * math.sin(t * math.pi * 0.5) ** 1.5
        y = lerp(p0[1], base_y, t)
        face.append((x, y))
    shape = body_outer + inner_r[:] + face + [(backx, base_y)]
    grad = cairo.LinearGradient(cx, cy - R, cx, base_y)
    grad.add_color_stop_rgb(0.0, *PRUSSIAN)
    grad.add_color_stop_rgb(0.55, *INDIGO)
    grad.add_color_stop_rgb(1.0, (0.04), (0.06), (0.16))
    poly(ctx, shape)
    ctx.set_source(grad)
    ctx.fill()
    # 体の中の筋（外の縁に沿った明るい線と白い細線）
    ctx.save()
    poly(ctx, shape)
    ctx.clip()
    for k in range(1, 14):
        off = R * 0.035 * k
        line = offset(body_outer, -off)
        poly(ctx, line, close=False)
        if k % 3 == 0:
            ctx.set_source_rgba(*LIGHTBLUE, 0.55)
            ctx.set_line_width(R * 0.012)
        else:
            ctx.set_source_rgba(0.85, 0.9, 0.97, 0.35)
            ctx.set_line_width(R * 0.004)
        ctx.stroke()
    # 内側の縁の明るい帯
    poly(ctx, offset(inner, R * 0.03), close=False)
    ctx.set_source_rgba(*LIGHTBLUE, 0.7)
    ctx.set_line_width(R * 0.05)
    ctx.stroke()
    ctx.restore()
    # 波頭の泡（上の縁の、頂上から巻き込みの先まで）
    i0 = len(tail) + int(len(outer) * 0.18)
    crest = body_outer[i0:]
    foam_edge(ctx, crest, 1, R * 0.55, rng, density=1.1)
    # 巻き込みの内側にも泡の帯（内の縁に沿って）
    lip = inner[: int(len(inner) * 0.35)]
    band = offset(lip, R * 0.05)
    poly(ctx, lip + band[::-1])
    ctx.set_source_rgba(*FOAM, 0.9)
    ctx.fill()
    return shape


def small_waves(ctx, W, H, y, amp, count, rng, color=INDIGO, foam=True, phase=0.0):
    """手前のうねり（鱗のように並ぶ小さな波と泡）。"""
    pts = [(-50, H + 10)]
    crests = []
    for i in range(count + 2):
        x0 = (i - 1 + phase) * W / count
        k = 0.75 + 0.5 * rng.random()
        for j in range(28):
            t = j / 27
            x = x0 + t * W / count
            # 前（右）が切り立ち、後ろがゆるい波
            s = math.sin(math.pi * t ** 1.25)
            yy = y - amp * k * s ** 1.4
            pts.append((x, yy))
        crests.append((x0, x0 + W / count))
    pts.append((W + 50, H + 10))
    grad = cairo.LinearGradient(0, y - amp, 0, H)
    grad.add_color_stop_rgb(0, *PRUSSIAN)
    grad.add_color_stop_rgb(0.5, *color)
    grad.add_color_stop_rgb(1, 0.03, 0.05, 0.13)
    poly(ctx, pts)
    ctx.set_source(grad)
    ctx.fill()
    # 筋
    for k in range(1, 6):
        poly(ctx, [(p[0], p[1] + amp * 0.22 * k) for p in pts[1:-1]], close=False)
        ctx.set_source_rgba(0.85, 0.9, 0.97, 0.25)
        ctx.set_line_width(2.0)
        ctx.stroke()
    if foam:
        for (a, b) in crests:
            seg = [p for p in pts[1:-1] if a <= p[0] <= b]
            if len(seg) < 4:
                continue
            peak = seg[: max(4, int(len(seg) * 0.7))]
            foam_edge(ctx, peak, 1, amp * 0.9, rng, density=0.8)


def spray(ctx, x0, y0, x1, y1, n, rmin, rmax, rng, alpha=0.95):
    for _ in range(n):
        x = rng.uniform(x0, x1)
        y = rng.uniform(y0, y1)
        r = rng.uniform(rmin, rmax) * (rng.random() ** 2 * 0.8 + 0.2)
        ctx.arc(x, y, r, 0, 2 * math.pi)
        ctx.set_source_rgba(*FOAM, alpha)
        ctx.fill()


def silver_ground(ctx, W, H, rng):
    g = cairo.LinearGradient(0, 0, 0, H)
    g.add_color_stop_rgb(0, *SILVER_HI)
    g.add_color_stop_rgb(0.5, 0.80, 0.82, 0.85)
    g.add_color_stop_rgb(1, *SILVER_LO)
    ctx.rectangle(0, 0, W, H)
    ctx.set_source(g)
    ctx.fill()
    # ヘアライン
    for _ in range(int(H * 1.2)):
        y = rng.uniform(0, H)
        ctx.move_to(0, y)
        ctx.line_to(W, y + rng.uniform(-2, 2))
        c = rng.uniform(-0.05, 0.05)
        ctx.set_source_rgba(0.5 + c * 5, 0.52 + c * 5, 0.55 + c * 5, 0.05)
        ctx.set_line_width(rng.uniform(0.6, 1.6))
        ctx.stroke()


def finish(surface, path, size):
    buf = surface.get_data()
    w, h = surface.get_width(), surface.get_height()
    a = np.ndarray((h, w, 4), np.uint8, buffer=buf)
    img = Image.fromarray(a[:, :, [2, 1, 0]].copy(), "RGB")
    # 和紙と顔料のざらつき
    noise = np.random.default_rng(5).normal(0, 4, (h, w, 1))
    arr = np.clip(np.asarray(img, np.float32) + noise, 0, 255).astype(np.uint8)
    img = Image.fromarray(arr).resize(size, Image.LANCZOS)
    img.save(path)
    print("書き出し:", path, img.size)


def side(path):
    W, H = 4096, 1024
    rng = random.Random(11)
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    ctx = cairo.Context(s)
    silver_ground(ctx, W, H, rng)
    # 右側の深紅の地（斜めに広がる）
    ctx.move_to(W * 0.50, 0)
    ctx.curve_to(W * 0.58, H * 0.4, W * 0.55, H * 0.7, W * 0.62, H)
    ctx.line_to(W, H)
    ctx.line_to(W, 0)
    ctx.close_path()
    g = cairo.LinearGradient(W * 0.55, 0, W, H)
    g.add_color_stop_rgb(0, *CRIMSON_HI)
    g.add_color_stop_rgb(1, *CRIMSON)
    ctx.set_source(g)
    ctx.fill()
    # 赤い地の旭日の筋（右上から放射）
    ctx.save()
    ctx.move_to(W * 0.50, 0)
    ctx.curve_to(W * 0.58, H * 0.4, W * 0.55, H * 0.7, W * 0.62, H)
    ctx.line_to(W, H)
    ctx.line_to(W, 0)
    ctx.close_path()
    ctx.clip()
    ox, oy = W * 1.02, H * 0.15
    for k in range(16):
        a0 = math.pi * 0.5 + k * math.pi / 16
        ctx.move_to(ox, oy)
        ctx.line_to(ox + math.cos(a0) * W, oy + math.sin(a0) * W)
        ctx.line_to(ox + math.cos(a0 + math.pi / 32) * W, oy + math.sin(a0 + math.pi / 32) * W)
        ctx.close_path()
        ctx.set_source_rgba(0.95, 0.25, 0.2, 0.18 if k % 2 == 0 else 0.0)
        ctx.fill()
    ctx.restore()
    # 遠くの小さな富士（大波の谷間に）
    fx, fy = W * 0.355, H * 0.78
    ctx.move_to(fx - 260, fy)
    ctx.curve_to(fx - 120, fy - 90, fx - 60, fy - 175, fx - 30, fy - 190)
    ctx.line_to(fx + 30, fy - 190)
    ctx.curve_to(fx + 60, fy - 175, fx + 120, fy - 90, fx + 260, fy)
    ctx.close_path()
    ctx.set_source_rgb(0.20, 0.27, 0.45)
    ctx.fill()
    ctx.move_to(fx - 85, fy - 120)
    ctx.line_to(fx - 30, fy - 190)
    ctx.line_to(fx + 30, fy - 190)
    ctx.line_to(fx + 85, fy - 120)
    for i in range(6):
        ctx.line_to(fx + 85 - (i + 1) * 170 / 6, fy - 120 + (18 if i % 2 == 0 else 0))
    ctx.close_path()
    ctx.set_source_rgb(*FOAM)
    ctx.fill()
    # 奥の中くらいの波（右へ巻く）
    big_wave(ctx, W * 0.70, H * 0.55, H * 0.26, rng, sx=1.25, direction=1)
    # 主役の大波（左から立ち上がって右へ巻く）
    big_wave(ctx, W * 0.37, H * 0.43, H * 0.40, rng, sx=1.35, direction=1, backx=-W * 0.05)
    # しぶき（赤い地と大波のまわり）
    spray(ctx, W * 0.42, H * 0.02, W * 0.98, H * 0.55, 900, 2, 16, rng)
    spray(ctx, W * 0.25, H * 0.0, W * 0.55, H * 0.25, 350, 2, 12, rng)
    # 手前のうねり
    small_waves(ctx, W, H, H * 0.90, H * 0.14, 9, rng, phase=0.3)
    small_waves(ctx, W, H, H * 1.02, H * 0.10, 12, rng, phase=0.6)
    finish(s, path, (2048, 512))


def rear(path):
    W = H = 2048
    rng = random.Random(23)
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    ctx = cairo.Context(s)
    silver_ground(ctx, W, H, rng)
    # 日の丸と旭日の筋
    sx, sy, sr = W * 0.5, H * 0.30, W * 0.20
    for k in range(24):
        a = k * math.pi / 12
        ctx.move_to(sx, sy)
        ctx.line_to(sx + math.cos(a) * W, sy + math.sin(a) * W)
        ctx.line_to(sx + math.cos(a + math.pi / 24) * W, sy + math.sin(a + math.pi / 24) * W)
        ctx.close_path()
        ctx.set_source_rgba(0.80, 0.10, 0.12, 0.14)
        ctx.fill()
    g = cairo.RadialGradient(sx - sr * 0.3, sy - sr * 0.3, sr * 0.1, sx, sy, sr)
    g.add_color_stop_rgb(0, 0.92, 0.18, 0.15)
    g.add_color_stop_rgb(1, 0.70, 0.04, 0.06)
    ctx.arc(sx, sy, sr, 0, 2 * math.pi)
    ctx.set_source(g)
    ctx.fill()
    # 富士山
    fx, fy = W * 0.5, H * 0.78
    ctx.move_to(fx - W * 0.55, H)
    ctx.line_to(fx - W * 0.55, fy)
    ctx.curve_to(fx - W * 0.25, fy - H * 0.12, fx - W * 0.12, fy - H * 0.30, fx - W * 0.06, fy - H * 0.34)
    ctx.line_to(fx + W * 0.06, fy - H * 0.34)
    ctx.curve_to(fx + W * 0.12, fy - H * 0.30, fx + W * 0.25, fy - H * 0.12, fx + W * 0.55, fy)
    ctx.line_to(fx + W * 0.55, H)
    ctx.close_path()
    g = cairo.LinearGradient(0, fy - H * 0.34, 0, fy)
    g.add_color_stop_rgb(0, 0.40, 0.46, 0.66)
    g.add_color_stop_rgb(1, 0.58, 0.60, 0.72)
    ctx.set_source(g)
    ctx.fill()
    # 雪
    top = fy - H * 0.34
    ctx.move_to(fx - W * 0.06, top)
    ctx.line_to(fx + W * 0.06, top)
    ctx.curve_to(fx + W * 0.10, top + H * 0.04, fx + W * 0.13, top + H * 0.08, fx + W * 0.16, top + H * 0.12)
    xs = np.linspace(fx + W * 0.16, fx - W * 0.16, 9)
    for i, x in enumerate(xs[1:]):
        ctx.line_to(x, top + H * (0.12 + (0.05 if i % 2 == 0 else 0.0) * rng.uniform(0.6, 1.2)))
    ctx.curve_to(fx - W * 0.13, top + H * 0.08, fx - W * 0.10, top + H * 0.04, fx - W * 0.06, top)
    ctx.close_path()
    ctx.set_source_rgb(*FOAM)
    ctx.fill()
    # 左右から巻く波
    big_wave(ctx, W * 0.20, H * 0.80, H * 0.17, rng, sx=1.1, direction=1, backx=-W * 0.1)
    # 右の波は左右反転で描く
    ctx.save()
    ctx.translate(W, 0)
    ctx.scale(-1, 1)
    big_wave(ctx, W * 0.20, H * 0.80, H * 0.17, random.Random(29), sx=1.1, direction=1, backx=-W * 0.1)
    ctx.restore()
    spray(ctx, 0, H * 0.45, W, H * 0.75, 500, 2, 12, rng)
    small_waves(ctx, W, H, H * 0.94, H * 0.08, 6, rng, phase=0.2)
    small_waves(ctx, W, H, H * 1.02, H * 0.06, 8, rng, phase=0.7)
    finish(s, path, (1024, 1024))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    side(os.path.join(OUT, "Mural_6.png"))
    rear(os.path.join(OUT, "MuralRear_6.png"))
