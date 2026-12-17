# 首都高 3号（東京IC → 大橋JCT）→ 大橋JCT のループ → 中央環状線（C2・山手トンネル）外回り（新宿方面）を、1 本の路線データにする。
# あわせて、大橋JCT の「選ばなかった方の道」（分かれ道）のデータを書き出す。
#
#   入力：Assets/DekotoraLegend/Resources/Highways/tomei_meishin.json（首都高3号の点・沿道の地面・遠景をそのまま使う）
#         data/osm_ohashi.json（OpenStreetMap、Overpass API で 大橋〜西新宿 の motorway・motorway_link を取ったもの）
#         data/c2_elev.json（国土地理院 標高API で、C2 の道筋に沿って 250m ごとに取った地面の標高）
#   出力：Resources/Highways/shuto_c2.json（路線データ。点の並びは 西新宿側 → 大橋 → 東京IC。東京IC から上り（dir=-1）で走る）
#         Resources/Highways/jct_branches.json（分かれ道：どの路線の何点目で、左右どちらへ、どんな形で分かれるか）
#
# 出典：© OpenStreetMap contributors（ODbL）／国土地理院 標高API
# 使い方：python c2_composite.py   （このフォルダで。numpy は使わない）
import json, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
RES = os.path.join(HERE, '..', '..', 'Assets', 'DekotoraLegend', 'Resources', 'Highways')
R = 6371000.0; rad = math.pi / 180; LON0, LAT0 = 137.5, 35.0
DEPTH = 36.0          # 山手トンネルの深さ（地面から。実寸 m。地面の高さは 1/10 の縮尺）
                      # 実際の大橋JCT：3号は地上 約35m、中央環状線は地下 約36m、高低差 約71m をループ 2 周で結ぶ
STEP = 10.0           # 点の間隔（首都高は実寸 10m ごと）
POST = 1500.0         # 初台南出口より先に作る長さ

def proj(lon, lat): return (R * (lon - LON0) * rad * math.cos(LAT0 * rad), R * (lat - LAT0) * rad)

base = json.load(open(os.path.join(RES, 'tomei_meishin.json'), encoding='utf-8-sig'))
osm = json.load(open(os.path.join(HERE, 'data', 'osm_ohashi.json'), encoding='utf-8'))
elev = json.load(open(os.path.join(HERE, 'data', 'c2_elev.json'), encoding='utf-8'))
ST = base['stride']; BP = base['points']; NB = len(BP) // ST
def bpt(i): return BP[i * ST:(i + 1) * ST]
# 実寸 → ゲーム座標のずらし（大橋JCT の目印から逆算。東京タワーでも一致する）
o = proj(139.68773, 35.65132)
T = (base['landmarkX'][1] - o[0], base['landmarkZ'][1] - o[1])
def G(lon, lat): p = proj(lon, lat); return (p[0] + T[0], p[1] + T[1])

# ---- OSM の道（点どうしの有向グラフ）----
W = {e['id']: ([(q['lon'], q['lat']) for q in e['geometry']], e['tags']) for e in osm['elements']}
adj = {}
for wid, (g, t) in W.items():
    for a, b in zip(g, g[1:]): adj.setdefault(a, []).append((b, wid))
def walk(start, ways):
    """start から、ways の順に道をたどった点の列。"""
    out = [start]; cur = start
    for wid in ways:
        g = W[wid][0]
        k = g.index(cur)
        out += g[k + 1:]; cur = g[-1]
    return out

DIVERGE = (139.6845169, 35.6507233)     # 3号上りから大橋JCT のループへ分かれる所
LOOP_IN = (139.6880736, 35.6513718)     # ループの建物に入る所（ここから先はふたの下）
MERGE = (139.6899723, 35.654814)        # C2 外回りに合流する所
SHIBUYA_WAYS = [254992124]
C2_WAYS = [78334077, 94938038, 593674931, 78334073, 766679040, 78334072, 78334074, 331922707, 78334071,
           331922705, 863812378, 863812379, 863812380, 863812381, 90184161]
SHINAGAWA_WAYS = [766677827, 766679041, 768600219]      # ループの途中から C2 内回り（品川方面）へ
HATSUDAI = 381972981                                     # 初台南出口
path = walk(DIVERGE, C2_WAYS)

# ---- 10m ごとに打ち直す（ゲーム座標）----
def resample(ll, step=STEP):
    q = [G(*p) for p in ll]
    cum = [0.0]
    for a, b in zip(q, q[1:]): cum.append(cum[-1] + math.dist(a, b))
    n = int(cum[-1] // step) + 1
    out = []; j = 0
    for k in range(n + 1):
        s = min(k * step, cum[-1])
        while j < len(cum) - 2 and cum[j + 1] < s: j += 1
        t = (s - cum[j]) / max(1e-6, cum[j + 1] - cum[j])
        out.append((q[j][0] + (q[j + 1][0] - q[j][0]) * t, q[j][1] + (q[j + 1][1] - q[j][1]) * t, s))
    return out, cum
pts, cum = resample(path)
def at_ll(ll):
    """元の経緯度の点 ll が、打ち直した点の何番目に当たるか。"""
    i = path.index(ll); s = cum[i]
    return min(range(len(pts)), key=lambda k: abs(pts[k][2] - s))
iLoop, iMerge = at_ll(LOOP_IN), at_ll(MERGE)
iHatsu = at_ll(W[HATSUDAI][0][0])
iShina = at_ll(W[SHINAGAWA_WAYS[0]][0][0])
iEnd = min(len(pts) - 1, iHatsu + int(POST / STEP))
pts = pts[:iEnd + 1]

# ---- 3号の分かれ目（既存データの点）と、その間のずれをならす ----
D = min(range(NB), key=lambda i: math.hypot(bpt(i)[0] - pts[0][0], bpt(i)[1] - pts[0][1]))
off = (bpt(D)[0] - pts[0][0], bpt(D)[1] - pts[0][1])
BLEND = 160.0
pts = [(x + off[0] * max(0.0, 1 - s / BLEND) ** 2, z + off[1] * max(0.0, 1 - s / BLEND) ** 2, s) for x, z, s in pts]

# ---- 高さ：3号の高架（D の高さ）から、ループを回りながら山手トンネルの深さへ ----
def ground_at(s):
    e = [(a[0], a[3]) for a in elev if isinstance(a[3], (int, float))]
    if s <= e[0][0]: return e[0][1]
    for (s0, h0), (s1, h1) in zip(e, e[1:]):
        if s <= s1: return h0 + (h1 - h0) * (s - s0) / (s1 - s0)
    return e[-1][1]
def smooth(a, r):
    out = []
    for i in range(len(a)):
        lo, hi = max(0, i - r), min(len(a), i + r + 1)
        out.append(sum(a[lo:hi]) / (hi - lo))
    return out
g = smooth([ground_at(p[2]) / base['scaleV'] for p in pts], 8)
y0 = bpt(D)[2]; sM = pts[iMerge][2]
ys = []
for k, p in enumerate(pts):
    deep = g[k] - DEPTH
    t = min(1.0, p[2] / sM)
    w = t * t * (3 - 2 * t)
    ys.append(y0 + (deep - y0) * w if k <= iMerge else deep)
ys = smooth(ys, 3); ys[0] = y0

# ---- 上の道の下をくぐる所は、車が通れる高さの差をとる ----
# ランプは分かれ目の約 140m 先で 3号（渋谷方面）の高架の下をくぐり、ループは同じ所を 2 周する（上下に重なる）。
# なめらかに下げるだけだと、くぐる所で差が 3m ほどしかなく、車高 3.6m のトラックが上の床版に当たっていた。
# 差 = 建築限界 4.5m ＋ 上の道の床版と路面の厚み・ゆとり（実際の首都高でも 6〜7m ほど）
CLEAR = 6.8
GRADE = 0.06        # 坂のきつさの上限（6%）
# 3号の分かれ目より先（渋谷方面）。点と、その向き
over = [(bpt(i)[0], bpt(i)[1], bpt(i)[2], bpt(i)[0] - bpt(i + 1)[0], bpt(i)[1] - bpt(i + 1)[1]) for i in range(1, D - 3)]
def crossing(k, dx, dz):
    """k 点目の道と、向き (dx, dz) の道が交わる角度が十分あるか（並んで走る分かれ目の近くは、くぐるのではない）。"""
    a = (pts[min(len(pts) - 1, k + 1)][0] - pts[k - 1][0], pts[min(len(pts) - 1, k + 1)][1] - pts[k - 1][1])
    la, lb = math.hypot(*a), math.hypot(dx, dz)
    return la > 0 and lb > 0 and abs(a[0] * dz - a[1] * dx) / (la * lb) > 0.25
def limits():
    lim = [1e9] * len(pts)
    for k in range(1, iMerge + 1):
        x, z = pts[k][0], pts[k][1]
        for ox, oz, oy, dx, dz in over:
            if (ox - x) ** 2 + (oz - z) ** 2 < 12.0 ** 2 and oy > ys[k] - 1.0 and crossing(k, dx, dz): lim[k] = min(lim[k], oy - CLEAR)
        for j in range(0, k - 25):         # 先に通ったループの上の周（自分の道どうしの重なり）
            if (pts[j][0] - x) ** 2 + (pts[j][1] - z) ** 2 < 12.0 ** 2: lim[k] = min(lim[k], ys[j] - CLEAR)
    return lim
# 縦の線形：坂の曲がり方（2 階差分の 2 乗の和）がいちばん小さくなる高さを解く。
#   ・分かれ目の手前は 3号の高さ（坂の向きもそのままつなぐ）、合流の先は山手トンネルの高さに固定
#   ・上の道の下をくぐる所・ループの上の周の下は、その高さ（lim）より下（超えた点をその高さに留めて解き直す）
# なめらかに下げるだけの形や、上限で切っただけの形だと、坂の変わり目が折れて、トラックが横転していた
def solve_profile(lim):
    pre = [bpt(D + 2)[2], bpt(D + 1)[2]]               # 分かれ目の手前の 3号の高さ（坂の向きをそろえる）
    n = iMerge + 12                                     # 合流の少し先まで解く
    post = ys[n + 1:n + 4]
    full = pre + ys[:n + 1] + post
    off = len(pre)
    fixed = {0: pre[0], 1: pre[1], off: y0}
    for k, v in enumerate(post): fixed[off + n + 1 + k] = v
    pinned = {}
    for _ in range(40):
        fx = dict(fixed); fx.update(pinned)
        free = [i for i in range(len(full)) if i not in fx]
        col = {v: c for c, v in enumerate(free)}
        m = len(free)
        A = [[0.0] * m for _ in range(m)]; rhs = [0.0] * m
        for r in range(1, len(full) - 1):               # 2 階差分 y[r-1] - 2y[r] + y[r+1]
            terms = [(r - 1, 1.0), (r, -2.0), (r + 1, 1.0)]
            const = sum(w * fx[i] for i, w in terms if i in fx)
            fr = [(col[i], w) for i, w in terms if i not in fx]
            for ci, wi in fr:
                rhs[ci] -= wi * const
                for cj, wj in fr: A[ci][cj] += wi * wj
        # ガウスの消去法（m は 200 ほど）
        for c in range(m):
            piv = max(range(c, m), key=lambda r: abs(A[r][c])); A[c], A[piv] = A[piv], A[c]; rhs[c], rhs[piv] = rhs[piv], rhs[c]
            for r in range(c + 1, m):
                f = A[r][c] / A[c][c]
                if f == 0.0: continue
                for j in range(c, m): A[r][j] -= f * A[c][j]
                rhs[r] -= f * rhs[c]
        x = [0.0] * m
        for c in range(m - 1, -1, -1): x[c] = (rhs[c] - sum(A[c][j] * x[j] for j in range(c + 1, m))) / A[c][c]
        y = [fx[i] if i in fx else x[col[i]] for i in range(len(full))]
        bad = [i for i in range(off + 1, off + n + 1) if y[i] > lim[i - off] + 0.01]
        if not bad: break
        for i in bad: pinned[i] = lim[i - off]
    return y[off:off + n + 1]
for it in range(4):
    lim = limits()
    sol = solve_profile(lim)
    ys = sol + ys[len(sol):]
worst = max(((ys[k - 1] - ys[k]) / STEP, k) for k in range(1, iMerge + 1))
print('ランプの坂 いちばんきつい所 %.1f%%（%d 点目）' % (worst[0] * 100, worst[1]))
gr = [(bpt(D + 1)[2] - ys[0]) / STEP] + [(ys[k - 1] - ys[k]) / STEP for k in range(1, iMerge + 10)]
bend = max((abs(gr[k] - gr[k - 1]), k) for k in range(1, len(gr)))
print('坂の変わり方 いちばん急な所 10m で %.2f%%（%d 点目）' % (bend[0] * 100, bend[1]))
for k in range(1, iMerge + 1):
    x, z = pts[k][0], pts[k][1]
    for ox, oz, oy, dx, dz in over:
        if (ox - x) ** 2 + (oz - z) ** 2 < 6.0 ** 2 and crossing(k, dx, dz): print('3号の下をくぐる所 %d 点目（分かれ目から %.0fm）：差 %.1fm' % (k, pts[k][2], oy - ys[k])); break

# ---- 点を並べる：[C2 の先 → … → 分かれ目) を逆順に、続けて 3号の D → 東京IC ----
TOKYO = base['joints'][base['jointNames'].index('東京')]
rows = []    # x, z, y, g, tunnel, bridge, urban, lanes, km, cover, street
for k in range(len(pts) - 1, 0, -1):
    x, z, s = pts[k]
    # 地面より高い所は高架（ループの中の高い所も。地形を道の高さまで盛らないように）
    rows.append([x, z, ys[k], g[k], 1 if k >= iLoop else 0, 1 if ys[k] - g[k] > 3 else 0, 1.0, 2.0, 0.0, 0, 0])
C = len(rows)                       # ここから先が 3号（既存データ D 番目 = 合成データ C 番目）
for i in range(D, TOKYO + 1):
    r = list(bpt(i)); rows.append(r)
N = len(rows)
s = 0.0
for k in range(N):
    if k: s += math.hypot(rows[k][0] - rows[k - 1][0], rows[k][1] - rows[k - 1][1])
    rows[k][8] = round(s / 1000.0, 3)
def cidx_path(k): return len(pts) - 1 - k          # 打ち直した点 k → 合成データの番号（k>=1）
def cidx_base(i): return C + (i - D)

# ---- 沿道の地面（5 点ごと）：3号は既存の行、C2 は平らな地面 ----
OF = base['offsets']; NO = len(OF); LE = base['lateralEvery']
lat = []
for k in range(0, N, LE):
    if k >= C:
        b = min(NB // LE, round((D + k - C) / LE)); lat += base['lateral'][b * NO:(b + 1) * NO]
    else: lat += [round(rows[k][3], 2)] * NO
if (N + LE - 1) // LE > len(lat) // NO: lat += lat[-NO:]

# ---- 出入口・JCT ----
J = []
def side_of(tan, d):
    """進む向き tan に対して d が右なら 1、左なら -1。"""
    return 1 if tan[1] * d[0] - tan[0] * d[1] > 0 else -1
for k, nm in enumerate(base['jointNames']):
    i = base['joints'][k]
    if nm in ('用賀', '三軒茶屋', '池尻', '東京'):
        m = lambda v: cidx_base(v)
        J.append([m(i), nm, base['jointKinds'][k], m(base['jointIn1'][k]), base['jointIn1Side'][k], m(base['jointOut1'][k]), base['jointOut1Side'][k],
                  m(base['jointIn2'][k]), base['jointIn2Side'][k], m(base['jointOut2'][k]), base['jointOut2Side'][k]])
J.append([C, '大橋JCT', 3, C, 0, C, 0, C, 0, C, 0])
h = cidx_path(iHatsu)
ex = [G(*p) for p in W[HATSUDAI][0]]
ka = min(len(pts) - 1, iHatsu + 8)
sideH = side_of((pts[ka][0] - pts[iHatsu][0], pts[ka][1] - pts[iHatsu][1]), (ex[-1][0] - pts[ka][0], ex[-1][1] - pts[ka][1]))
J.append([h, '初台南', 1, h, 0, h, 0, h, 0, h, sideH])
J.sort(key=lambda r: r[0])

flat = []
for r in rows:
    flat += [round(float(r[0]), 2), round(float(r[1]), 2), round(float(r[2]), 2), round(float(r[3]), 2), int(r[4]), int(r[5]),
             round(float(r[6]), 2), round(float(r[7]), 2), round(float(r[8]), 3), int(r[9]), int(r[10])]
# ---- ループの形（だ円に合わせる：中心・向き・半径）。建物と、地面を下げる範囲に使う ----
lp = pts[iLoop:iMerge + 1]
LX = sum(p[0] for p in lp) / len(lp); LZ = sum(p[1] for p in lp) / len(lp)
for _ in range(6):       # ループを抜けた先のまっすぐな所を外して、輪の所だけで中心を求め直す
    lp = [p for p in pts[iLoop:iMerge + 1] if math.hypot(p[0] - LX, p[1] - LZ) < 130.0]
    LX = sum(p[0] for p in lp) / len(lp); LZ = sum(p[1] for p in lp) / len(lp)
sxx = sum((p[0] - LX) ** 2 for p in lp) / len(lp); szz = sum((p[1] - LZ) ** 2 for p in lp) / len(lp)
sxz = sum((p[0] - LX) * (p[1] - LZ) for p in lp) / len(lp)
th = 0.5 * math.atan2(2 * sxz, sxx - szz)                 # 長い方の軸の向き（x 軸から）
c_, s_ = math.cos(th), math.sin(th)
ua = [abs((p[0] - LX) * c_ + (p[1] - LZ) * s_) for p in lp]; ub = [abs(-(p[0] - LX) * s_ + (p[1] - LZ) * c_) for p in lp]
LA, LB = max(ua), max(ub)
# ループの建物の中の底（輪の中を通るいちばん低い道より下。ここまで地面を下げて、建物の壁で囲む）
LFLOOR = min(ys[k] for k in range(iLoop, iMerge + 1) if math.hypot(pts[k][0] - LX, pts[k][1] - LZ) < max(LA, LB) + 12) - 3.0                                 # 道の中心までの半径（長い方・短い方）
LYAW = math.degrees(math.atan2(c_, s_))                   # Unity の yaw（z 軸から時計回り）で、長い方の軸の向き
print('ループ 中心 (%.0f, %.0f) 半径 %.0f×%.0f m 向き %.0f°' % (LX, LZ, LA, LB, LYAW))
out = dict(name='首都高 3号・中央環状線', scaleH=base['scaleH'], scaleV=base['scaleV'], points=flat, stride=ST, shutoPoints=N,
           joints=[j[0] for j in J], jointNames=[j[1] for j in J], jointKinds=[j[2] for j in J],
           jointIn1=[j[3] for j in J], jointIn1Side=[j[4] for j in J], jointOut1=[j[5] for j in J], jointOut1Side=[j[6] for j in J],
           jointIn2=[j[7] for j in J], jointIn2Side=[j[8] for j in J], jointOut2=[j[9] for j in J], jointOut2Side=[j[10] for j in J],
           restIndex=[], restNames=[], restKinds=[], restDirs=[],
           landmarkNames=[base['landmarkNames'][0]], landmarkX=[base['landmarkX'][0]], landmarkZ=[base['landmarkZ'][0]], landmarkH=[base['landmarkH'][0]],
           lateralEvery=LE, offsets=OF, lateral=lat,
           farX0=base['farX0'], farZ0=base['farZ0'], farCell=base['farCell'], farNX=base['farNX'], farNZ=base['farNZ'], far=base['far'], farU=base['farU'],
           # 沿道の建物（PLATEAU）は 3号の点の番号で入っているので、合成データの番号へずらす（D〜東京IC の分だけ）
           bldIdxOffset=C - D, bldLo=D, bldHi=TOKYO,
           # 反対車線は 3号の所だけ（ループと C2 は上下線が別の構造なので、反対車線を作らない）
           oppFrom=C,
           # 大橋JCT のループの建物（道がこの中を回る）
           loopX=round(LX, 2), loopZ=round(LZ, 2), loopYaw=round(LYAW, 2), loopA=round(LA, 1), loopB=round(LB, 1),
           loopFloor=round(LFLOOR, 2), loopTop=round(max(ys[iLoop:iMerge + 1]), 2))
json.dump(out, open(os.path.join(RES, 'shuto_c2.json'), 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))

# ---- 分かれ道 ----
def branch(route, at, travel, main_after, wrong, mainText, wrongText, mainArrow, wrongArrow):
    """route の at 番目で、travel の向きに走っているときの分かれ道。main_after・wrong は分かれ目からの点（x, y, z）。"""
    # 分かれてから 100m ほどの向きどうしで比べる（ループは先で回り込むので、遠くの点では左右が決まらない）
    m, w = main_after[min(10, len(main_after) - 1)], wrong[min(10, len(wrong) - 1)]
    t = (m[0] - main_after[0][0], m[2] - main_after[0][2])
    d = (w[0] - m[0], w[2] - m[2])
    sd = side_of(t, d)
    f = []
    for p in wrong: f += [round(p[0], 2), round(p[1], 2), round(p[2], 2)]
    return dict(route=route, at=at, dir=travel, side=sd, mainText=mainText, wrongText=wrongText, mainArrow=mainArrow, wrongArrow=wrongArrow, pts=f)
def base_xyz(i): r = bpt(i); return (r[0], r[2], r[1])
def row_xyz(k): r = rows[k]; return (r[0], r[2], r[1])
B = []
# 1) 合成データ（C2 へ行く便）：大橋JCT で 3号をまっすぐ渋谷へ行くと間違い
B.append(branch('Highways/shuto_c2', C, -1, [row_xyz(C - k) for k in range(0, 12)], [base_xyz(D - k) for k in range(0, 70)],
                'C2 新宿・品川', '3 渋谷・都心', '←', '↑'))
# 2) 合成データ：ループの中で品川方面（C2 内回り）へ行くと間違い
sh = walk(W[SHINAGAWA_WAYS[0]][0][0], SHINAGAWA_WAYS)
shp, _ = resample(sh)
ks = cidx_path(iShina)
yb = [ys[min(len(ys) - 1, iShina + k)] for k in range(len(shp))]
B.append(branch('Highways/shuto_c2', ks, -1, [row_xyz(ks - k) for k in range(0, 12)], [(p[0], yb[k], p[1]) for k, p in enumerate(shp)],
                'C2 新宿', 'C2 品川', '→', '←'))
# 3) 東名の路線データ（3号をまっすぐ行く便）：大橋JCT でループへ入ると間違い
B.append(branch('Highways/tomei_meishin', D, -1, [base_xyz(D - k) for k in range(0, 12)], [row_xyz(C - k) for k in range(0, 70)],
                '3 渋谷・都心', 'C2 新宿・品川', '↑', '←'))
# ループの建物の中を通る道の点（建物の壁を開ける所・屋根の高さを決める）
LP = []
for r in rows:
    u = (r[0] - LX) * c_ + (r[1] - LZ) * s_; v = -(r[0] - LX) * s_ + (r[1] - LZ) * c_
    if (u / (LA + 30)) ** 2 + (v / (LB + 30)) ** 2 < 1.0: LP += [round(r[0], 2), round(r[2], 2), round(r[1], 2)]
json.dump(dict(items=B, loopX=out['loopX'], loopZ=out['loopZ'], loopYaw=out['loopYaw'], loopA=out['loopA'], loopB=out['loopB'],
               loopFloor=out['loopFloor'], loopPts=LP), open(os.path.join(RES, 'jct_branches.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)

print('points', N, '(C2 側', C, '/ 3号', N - C, ')  分かれ目 D =', D, ' 合流', cidx_path(iMerge), ' ループ入口', cidx_path(iLoop))
print('初台南', h, '側', sideH, ' 実距離 東京IC→初台南 %.1f km' % ((rows[cidx_base(TOKYO)][8] - rows[h][8])))
for b in B: print('分かれ道', b['route'], b['at'], '側', b['side'], b['mainText'], '/', b['wrongText'], len(b['pts']) // 3, '点')
print('高さ: 分かれ目 %.1f 合流 %.1f 地面 %.1f' % (ys[0], ys[iMerge], g[iMerge]))
