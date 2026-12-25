"""
建物を部品から組み立てる（2026-12-25 に新しくモデリング）。敷地の形（反時計回りの点）と高さから、家・店・マンション・事務所・倉庫を作る。
窓はくぼみ・枠・窓台つき、ほかにベランダ・手すり・玄関・ひさし・雨どい・瓦の段・室外機・貯水タンク・看板・シャッターなど。
出力は {材質: (頂点, UV, 三角形)}。座標は Unity（x, y=上, z）。
  dress(B, A, …)  … 下道のデータ（bake.py）で、道の近くの建物を差し替える
  単体で実行       … 高速の沿道や夜街道に置く建物の型 bldkit.bytes を書き出す
"""
import math, random, json, struct
import numpy as np
from shapely.geometry import Polygon, Point, LineString, LinearRing
from shapely import STRtree, prepared
import mapbox_earcut as ec
PAL_ = dict(white=0, light=1, gray=2, dark=3, black=4, brown=5, wood=6, cream=7, sand=8, slate=9, navy=10, red=11, green=12, orange=13, yellow=14, alu=15)
T_ = 2.4          # 外壁の画像 1 枚の大きさ（m）
def puv(c): k = PAL_[c]; u, v = (k % 4+.5)/4, 1-(k//4+.5)/4; return [(u, v)]*4
def atl(x, y, w, h): e = 2/2048; return (x/2048+e, 1-(y+h)/2048+e, (x+w)/2048-e, 1-y/2048-e)
def ruv(r): a, b, c, d = r; return [(a, b), (c, b), (c, d), (a, d)]
SHUT = [atl(j*256, 0, 256, 256) for j in range(4)]; DOOR = [atl((4+j)*256, 0, 256, 256) for j in range(4)]; ACF, LOUV, VEND = (atl(j*256, 256, 256, 256) for j in range(3)); ROOM = [atl(j*256, 256, 256, 256) for j in range(3, 8)]
HS = [atl(k % 4*512, 512+k//4*128, 512, 128) for k in range(24)]; VS = [atl(k*128, 1280, 128, 512) for k in range(16)]; AWN = [atl(k*256, 1792, 256, 256) for k in range(4)]; NOREN = [atl(k*256, 1792, 256, 256) for k in (4, 5)]; POST = atl(6*256, 1792, 256, 256); SOLAR = atl(7*256, 1792, 256, 256)
def WIN(k): return (k % 4/4+.002, 1-(k//4+1)/4+.002, (k % 4+1)/4-.002, 1-(k//4)/4-.002)

class Bld:
    def __init__(s, seed, full=True): s.r = random.Random(seed); s.M = {}; s.full = full
    def face(s, m, P, uv):          # 外から見て 左下・右下・右上・左上
        e = s.M.setdefault(m, [[], [], []]); n = len(e[0]); P = [tuple(p) for p in P]; uv = list(uv); P, uv = (P, uv) if len(P) == 4 else (P+P[2:], uv+uv[2:]); e[0] += P; e[1] += uv; e[2] += [n, n+3, n+2, n, n+2, n+1]
    def poly(s, m, ring, y, t=1.):  # 上向きの面
        p = np.array(ring[:-1] if tuple(ring[0]) == tuple(ring[-1]) else ring, float); t3 = ec.triangulate_float64(p, np.array([len(p)], np.uint32)).reshape(-1, 3); e = s.M.setdefault(m, [[], [], []]); n = len(e[0]); e[0] += [(a, y, b) for a, b in p]; e[1] += [(a/t, b/t) if m != 'bpal' else puv('gray')[0] for a, b in p]
        for a, b, c in t3:
            q = (p[b][0]-p[a][0])*(p[c][1]-p[a][1])-(p[b][1]-p[a][1])*(p[c][0]-p[a][0]); e[2] += [n+a, n+c, n+b] if q > 0 else [n+a, n+b, n+c]
    def box3(s, o, ax, ay, az, c, m='bpal', uvf=None, faces='FBLRTD'):
        """o=中心、ax/ay/az=半分の辺。F は +az の面"""
        o, ax, ay, az = (np.asarray(v, float) for v in (o, ax, ay, az)); u = puv(c); ax = ax if np.dot(np.cross(ay, -az), ax) > 0 else -ax      # Unity（左手系）で、手前から見て右が ax
        for f in faces:
            q = {'F': (az, ax, ay), 'B': (-az, -ax, ay), 'R': (ax, -az, ay), 'L': (-ax, az, ay), 'T': (ay, ax, -az), 'D': (-ay, ax, az)}[f]; k = o+q[0]; P = [k-q[1]-q[2], k+q[1]-q[2], k+q[1]+q[2], k-q[1]+q[2]]
            if f == 'F' and uvf: s.face('batlas', P, ruv(uvf))
            else: s.face(m, P, u)
class Wall_:
    """外壁 1 面。s=横, y=高さ, d=外への出っぱり"""
    def __init__(w, b, a, c):
        w.b = b; w.a = np.array(a, float); w.L = math.dist(a, c); w.u = (np.array(c, float)-w.a)/w.L; w.n = np.array([w.u[1], -w.u[0]])
    def P(w, s, y, d=0): q = w.a+w.u*s+w.n*d; return (q[0], y, q[1])
    def rect(w, m, s0, s1, y0, y1, d, uv): w.b.face(m, [w.P(s0, y0, d), w.P(s1, y0, d), w.P(s1, y1, d), w.P(s0, y1, d)], uv)
    def pal(w, c, s0, s1, y0, y1, d): w.rect('bpal', s0, s1, y0, y1, d, puv(c))
    def box(w, c, s0, s1, y0, y1, d0, d1, faces='FLRTD', uvf=None, m='bpal'):
        w.b.box3(w.P((s0+s1)/2, (y0+y1)/2, (d0+d1)/2), (w.u[0]*(s1-s0)/2, 0, w.u[1]*(s1-s0)/2), (0, (y1-y0)/2, 0), (w.n[0]*(d1-d0)/2, 0, w.n[1]*(d1-d0)/2), c, m, uvf, faces)
    def skin(w, m, y0, y1, holes, s0=0., s1=None, d=0.):
        """窓の穴をあけた外壁"""
        s1 = w.L if s1 is None else s1; ys = sorted({y0, y1, *[min(max(v, y0), y1) for h in holes for v in h[2:4]]}); o = (w.a[0]*w.u[0]+w.a[1]*w.u[1])/T_
        for a, b in zip(ys, ys[1:]):
            if b-a < 1e-4: continue
            ym = (a+b)/2; hs = sorted((max(h[0], s0), min(h[1], s1)) for h in holes if h[2] < ym < h[3] and h[1] > s0 and h[0] < s1); x = s0
            for p, q in hs+[(s1, s1)]:
                if p-x > 1e-3: w.rect(m, x, p, a, b, d, [(o+x/T_, a/T_), (o+p/T_, a/T_), (o+p/T_, b/T_), (o+x/T_, b/T_)])
                x = max(x, q)
    def window(w, s0, s1, y0, y1, fr='alu', dp=.11, mul=1, sill=True, rev='light', tran=0, d=0.):
        b = w.b; k = b.r.randrange(16); g = d-dp; P = w.P; t = .05
        w.rect('bwin', s0, s1, y0, y1, g, ruv(WIN(k)))
        for q in ([P(s0, y0, g), P(s0, y0, d), P(s0, y1, d), P(s0, y1, g)][::-1], [P(s1, y0, g), P(s1, y0, d), P(s1, y1, d), P(s1, y1, g)], [P(s0, y1, d), P(s1, y1, d), P(s1, y1, g), P(s0, y1, g)][::-1], [P(s0, y0, g), P(s1, y0, g), P(s1, y0, d), P(s0, y0, d)]): b.face('bpal', q if q is None else q[::-1], puv(rev))
        f = g+.03
        for a, c, e, h in ((s0, s1, y0, y0+t), (s0, s1, y1-t, y1), (s0, s0+t, y0+t, y1-t), (s1-t, s1, y0+t, y1-t)): w.pal(fr, a, c, e, h, f)
        for i in range(1, mul+1): x = s0+(s1-s0)*i/(mul+1); w.pal(fr, x-.03, x+.03, y0+t, y1-t, f+.012)
        if tran: w.pal(fr, s0+t, s1-t, tran-.03, tran+.03, f+.01)
        if sill: w.box(fr, s0-.05, s1+.05, y0-.05, y0, d-.02, d+.07, 'FTLRD')
        return (s0, s1, y0, y1)
    def rail(w, s0, s1, y0, y1, d, c='alu', step=.13):
        w.box(c, s0, s1, y1-.05, y1, d-.03, d+.03, 'FTBD'); w.box(c, s0, s1, y0, y0+.04, d-.02, d+.02, 'FTB')
        n = max(2, int((s1-s0)/step))
        for i in range(n+1): x = s0+(s1-s0)*i/n; w.box(c, max(s0, x-.012), min(s1, x+.012), y0, y1-.04, d-.012, d+.012, 'FB' if i % 8 else 'FBLR')
    def ac(w, s, y, d=.05):
        w.box('light', s-.4, s+.4, y, y+.62, d, d+.32, 'FLRT', ACF); w.box('gray', s-.38, s+.38, y-.06, y, d, d+.30, 'FLR')
    def pipe(w, s, y0, y1, c='light', r=.045): w.box(c, s-r, s+r, y0, y1, 0, .10, 'FLR')

def finish_ring(ring): p = [tuple(q) for q in ring]; p = p if p[0] == p[-1] else p+[p[0]]; return p if LinearRing(p).is_ccw else p[::-1]
def cap(b, ring, y0, y1, t, c, m='bpal'):
    """パラペット：外側の面・天端・内側の面"""
    p = Polygon(ring); q = p.buffer(-t, join_style=2)
    if q.geom_type != 'Polygon' or q.is_empty or len(q.exterior.coords) != len(ring): q = None
    for a, c2 in zip(ring, ring[1:]):
        L = math.dist(a, c2)
        if L < .05: continue
        w = Wall_(b, a, c2); w.box(c, -.04, L+.04, y1-.10, y1, -t, .06, 'FTBD'); w.pal(c, t, L-t, y0, y1-.1, 0) if m == 'bpal' else w.skin(m, y0, y1-.1, [])
        b.face('bpal', [w.P(L-t, y0, -t), w.P(t, y0, -t), w.P(t, y1-.1, -t), w.P(L-t, y1-.1, -t)], puv('gray'))
def cyl(b, c, r, y0, y1, col, n=10, top=True):
    P = [(c[0]+r*math.cos(2*math.pi*k/n), c[1]+r*math.sin(2*math.pi*k/n)) for k in range(n+1)]
    for p, q in zip(P, P[1:]): b.face('bpal', [(p[0], y0, p[1]), (q[0], y0, q[1]), (q[0], y1, q[1]), (p[0], y1, p[1])], puv(col))
    if top:
        for p, q in zip(P, P[1:]): b.face('bpal', [(p[0], y1, p[1]), (q[0], y1, q[1]), (c[0], y1+r*.18, c[1])], puv(col)[:3])

# ---------------------------------------------------------------- 屋根
def slope(b, m, P, Q, R0, R1, cs):
    """P-Q が軒、R0-R1 が棟。瓦の段をつける。cs=段の幅（0 なら平ら）"""
    P, Q, R0, R1 = (np.array(v, float) for v in (P, Q, R0, R1)); L = np.linalg.norm(Q-P); sl = np.linalg.norm(R0+(0 if np.linalg.norm(R1-R0) > .1 else 0)-P); hi = np.linalg.norm(np.cross(Q-P, R0-P))/L; n = max(1, int(hi/cs)) if cs else 1; nn = np.cross(R0-P, Q-P); nn = nn/np.linalg.norm(nn); nn = nn if nn[1] > 0 else -nn; dn = (P+(Q-P)*np.dot(R0-P, Q-P)/L**2-R0); dn = dn/np.linalg.norm(dn); e = (Q-P)/L; o = np.dot(R0-P, e)
    U = lambda X: (np.dot(X-P, e), np.dot(X-P, -dn))
    for i in range(n):
        a, c = i/n, (i+1)/n; lift = nn*.035 if n > 1 else nn*0; A0, B0 = P+(R0-P)*a+lift, Q+(R1-Q)*a+lift; A1, B1 = P+(R0-P)*c, Q+(R1-Q)*c
        if np.linalg.norm(B1-A1) < .02: b.face(m, [A0, B0, A1], [U(A0), U(B0), U(A1)])
        else: b.face(m, [A0, B0, B1, A1], [U(A0), U(B0), U(B1), U(A1)])
        if n > 1: b.face(m, [A0-lift*1.2, B0-lift*1.2, B0, A0], [U(A0), U(B0), U(B0), U(A0)])
def roof(b, r, h, rise, ov, mat, wm, hip, hi):
    """r: 0-1 が長辺の四角形。切妻か寄棟"""
    a, c, d, e = [np.array(p, float) for p in r]; ux = (c-a)/np.linalg.norm(c-a); uz = (e-a)/np.linalg.norm(e-a); W, D = np.linalg.norm(c-a), np.linalg.norm(e-a); k = ov*rise/(D/2); T = lambda p, y: np.array([p[0], y, p[1]]); y0 = h-k+.12; y1 = h+rise+.12
    A0, B0, C0, D0 = a-uz*ov-ux*ov, c-uz*ov+ux*ov, d+uz*ov+ux*ov, e+uz*ov-ux*ov; cs = .42 if hi else 0; m0, m1 = (a+e)/2, (c+d)/2
    b.poly('eave_dn', [tuple(v) for v in (A0, B0, C0, D0)], y0-.02) if False else None
    for p, q in ((A0, B0), (B0, C0), (C0, D0), (D0, A0)):     # 軒先の板と雨どい
        w = Wall_(b, p, q); L = w.L; along = (p is A0) or (p is C0)
        if hip or along: w.box('white', 0, L, y0-.16, y0, -.03, .0, 'FB'); w.box('gray', 0, L, y0-.11, y0-.01, .0, .10, 'FTLRD')
    if hip and W > D*1.05:
        b.face('bpal', [T(B0, y0-.14), T(A0, y0-.14), T(D0, y0-.14), T(C0, y0-.14)][::-1], puv('cream'))
        o = D/2; e0, e1 = m0+ux*(o-0), m1-ux*(o-0); R0, R1 = T(e0, y1), T(e1, y1)
        slope(b, mat, T(A0, y0), T(B0, y0), R0, R1, cs); slope(b, mat, T(C0, y0), T(D0, y0), R1, R0, cs); slope(b, mat, T(B0, y0), T(C0, y0), R1, R1, cs); slope(b, mat, T(D0, y0), T(A0, y0), R0, R0, cs); rd = [(T(A0, y0), R0), (T(B0, y0), R1), (T(C0, y0), R1), (T(D0, y0), R0), (R0, R1)]
    else:
        e0, e1 = m0-ux*ov, m1+ux*ov; R0, R1 = T(e0, y1), T(e1, y1); slope(b, mat, T(A0, y0), T(B0, y0), R0, R1, cs); slope(b, mat, T(C0, y0), T(D0, y0), R1, R0, cs); rd = [(R0, R1)]
        for p, q, g0, g1 in ((A0, B0, R0, R1), (C0, D0, R1, R0)): z = np.array([0, .03, 0]); b.face('bpal', [T(q, y0)-z, T(p, y0)-z, g0-z, g1-z], puv('cream'))      # 軒裏
        for p, q, t, s in ((c, d, m1, 1), (e, a, m0, -1)):    # 妻壁・破風板・換気口
            w = Wall_(b, p, q); L = w.L; q0 = (w.a@w.u)/T_; b.face(wm, [w.P(0, h), w.P(L, h), w.P(L/2, h+rise)], [(q0, h/T_), (q0+L/T_, h/T_), (q0+L/2/T_, (h+rise)/T_)])
            for g0, g1 in ((w.P(-ov, y0, ov), w.P(L/2, y1, ov)), (w.P(L/2, y1, ov), w.P(L+ov, y0, ov))): g0, g1 = np.array(g0), np.array(g1); z = np.array([0, .20, 0]); b.face('bpal', [g0-z, g1-z, g1+[0, .03, 0], g0+[0, .03, 0]], puv('white')); b.face('bpal', [g1-z-T(w.n, 0)*.03, g0-z-T(w.n, 0)*.03, g0-T(w.n, 0)*.03, g1-T(w.n, 0)*.03], puv('white'))
            if hi: w.box('gray', L/2-.25, L/2+.25, h+rise*.45, h+rise*.45+.3, 0, .04, 'FLRT', LOUV)
    for g0, g1 in rd:       # 棟の瓦
        v = g1-g0; l = np.linalg.norm(v)
        if l < .2: continue
        v = v/l; sd = np.cross(v, [0, 1, 0]); sd = sd/np.linalg.norm(sd); up = np.cross(sd, v); b.box3((g0+g1)/2+up*.05, v*l/2, up*.09, sd*.13, 'dark' if 'dark' in mat or 'gray' in mat else 'gray', faces='FBTLR')
    return y1

# ---------------------------------------------------------------- 家
def house(b, ring, rect, h, rf, front, blocked, low=0.):
    r = b.r; fl = 3 if h > 7 else 2 if h > 4 else 1; fh = h/fl; wm = r.choice(['bw0', 'bw0', 'bw0', 'bw1', 'bw1', 'bw4', 'bw5', 'bw3']); w2 = r.choice([wm, wm, wm, 'bw5', 'bw2', 'bw1']) if fl > 1 else wm; fr = r.choice(['alu', 'alu', 'brown', 'black', 'white']); P = finish_ring([tuple(p) for p in rect] if rect is not None else ring); hi = b.full
    walls = [Wall_(b, a, c) for a, c in zip(P, P[1:]) if math.dist(a, c) > .05]; F = front(walls); big = [i for i in range(len(walls)) if walls[i].L > 4.2 and i != F and not blocked(walls[i])]; south = min(big, key=lambda i: walls[i].n[1]) if big else F
    for i, w in enumerate(walls):
        L = w.L; H = [[] for _ in range(fl)]; bl = blocked(w); w.rect('concrete', 0, L, low, .32, .02, [(0, low/6), (L/6, low/6), (L/6, .05), (0, .05)])
        if L > 1.6 and not bl:
            n = max(1, int(L/2.6)); sb = L/n; door = r.randrange(n) if i == F else -1
            for f in range(fl):
                y = .32+f*fh if f == 0 else f*fh
                for k in range(n):
                    c = sb*(k+.5)
                    if f == 0 and k == door:      # 玄関：扉・ポーチ・ひさし・灯り
                        x0, x1 = c-.48, c+.48; w.rect('batlas', x0, x1, .32, 2.42, -.18, ruv(r.choice(DOOR[:3]))); H[0].append((x0, x1, .32, 2.42)); Q = w.P
                        for q in ([Q(x0, .32, 0), Q(x0, .32, -.18), Q(x0, 2.42, -.18), Q(x0, 2.42, 0)], [Q(x1, .32, -.18), Q(x1, .32, 0), Q(x1, 2.42, 0), Q(x1, 2.42, -.18)]): b.face('bpal', q, puv('light'))
                        w.box('sand', c-.95, c+.95, low, .28, 0, 1.0, 'FTLR'); w.box('light', c-.95, c+.95, low, .14, 1.0, 1.32, 'FTLR'); w.box('white', c-1.05, c+1.05, 2.62, 2.76, 0, 1.05, 'FTLRD'); w.box('yellow', x1+.16, x1+.28, 1.95, 2.15, 0, .12)
                        if r.random() < .5: [w.box('white', c+e-.06, c+e+.06, .28, 2.62, .88, 1.0, 'FBLR') for e in (-.95, .95)]
                        continue
                    if r.random() < (.30 if i not in (F, south) else .10): continue
                    wide = i == south or (i == F and f > 0) or r.random() < .3
                    if f == 0 and i == south and sb > 2.2: ww, y0, y1 = 1.70, .42, 2.35
                    elif wide and sb > 2.0: ww, y0, y1 = 1.65, y+.95, y+2.10
                    else: ww, y0, y1 = r.choice([.60, .78, .78]), y+1.15, y+2.05
                    ww = min(ww, sb-.4); x0, x1 = c-ww/2, c+ww/2; bal = i == south and f > 0 and ww > 1.4
                    if bal: y0, y1 = y+.18, y+2.05
                    H[f].append(w.window(x0, x1, y0, y1, fr, mul=1 if ww > 1 else 0, sill=not bal))
                    if hi and ww > 1.4 and not bal and r.random() < .55: w.box(fr if fr != 'black' else 'gray', x0-.06, x1+.06, y1, y1+.20, 0, .16, 'FTLRD')     # シャッターの箱
                    elif hi and ww < 1 and r.random() < .3: w.box('white', x0-.12, x1+.12, y1+.10, y1+.15, 0, .30, 'FTLRD')
            if i == south and fl > 1:               # ベランダ
                for f in range(1, fl):
                    x0, x1 = (.3, L-.3) if L < 6 else (L*.18, L*.82); y = f*fh; w.box('light', x0, x1, y-.10, y+.08, 0, 1.05, 'FTLRD')
                    if r.random() < .45 and hi: w.rail(x0, x1, y+.08, y+1.10, 1.0, fr if fr != 'black' else 'dark'); [w.box(fr, e-.02, e+.02, y+1.05, y+1.10, 0, 1.0, 'FTLRD') for e in (x0, x1)]
                    else:
                        q0 = 0; w.skin(w2, y+.02, y+1.05, [], x0, x1, 1.05); w.pal('light', x0, x1, y+.02, y+1.05, .97) if False else None; b.face('bpal', [w.P(x1, y+.05, .95), w.P(x0, y+.05, .95), w.P(x0, y+1.05, .95), w.P(x1, y+1.05, .95)], puv('light')); w.box(fr, x0-.02, x1+.02, y+1.05, y+1.12, .93, 1.07, 'FTBLRD')
                        for e, sg in ((x0, 1), (x1, -1)): q = [w.P(e, y+.02, 0), w.P(e, y+.02, 1.05), w.P(e, y+1.05, 1.05), w.P(e, y+1.05, 0)]; b.face(w2, q if sg > 0 else q[::-1], [(0, 0), (.44, 0), (.44, .43), (0, .43)] if sg > 0 else [(0, .43), (.44, .43), (.44, 0), (0, 0)])
            if hi:
                if r.random() < .7 and i != F: s = r.uniform(.6, max(.7, L-.6)); w.ac(s, .06, .10); w.pipe(s+.45, .4, fh*r.choice([1, min(fl, 2)])-.6, 'cream', .03)
                w.pipe(.10, low, h-.1, 'cream' if wm != 'bw5' else 'brown', .035)
                if r.random() < .3: w.box('gray', .5, .75, 1.35, 1.75, 0, .12, 'FLRT')
        for f in range(fl):
            y0, y1 = (.32 if f == 0 else f*fh), (f+1)*fh; w.skin(wm if f == 0 else w2, y0, y1, H[f])
            if f and w2 != wm: w.box('white', 0, L, y0-.06, y0+.06, 0, .03, 'FTD')
    if rect is not None and not (h > 7 and r.random() < .5):
        D = math.dist(P[1], P[2]); top = roof(b, P[:4], h, D*.5*r.choice([.40, .45, .5]), .48, 'tile_'+rf, w2, r.random() < .38, hi)
        if hi and r.random() < .22:       # 太陽光パネル（屋根の面に沿わせる）
            a, c, e = np.array(P[0]), np.array(P[1]), np.array(P[3]); W = math.dist(a, c); ux, uz = (c-a)/W, (e-a)/D; ri = (top-.12-h)/(D/2)
            if W > 5: q = [(W*.25, D*.10), (W*.75, D*.10), (W*.75, D*.40), (W*.25, D*.40)]; b.face('batlas', [((a+ux*s+uz*t)[0], h+.24+t*ri, (a+ux*s+uz*t)[1]) for s, t in q], ruv(SOLAR))
        if hi and r.random() < .4: c = np.mean(P[:4], 0); b.box3((c[0], top+.8, c[1]), (.02, 0, 0), (0, .9, 0), (0, 0, .02), 'alu', faces='FBLR'); [b.box3((c[0], top+1.2+k*.14, c[1]), (.5-.08*k, 0, 0), (0, .012, 0), (0, 0, .012), 'alu', faces='FBTD') for k in range(4)]
    else: b.poly('roof_gray', P, h+.02); cap(b, P, h, h+.45, .15, r.choice(['white', 'dark', 'gray']))

# ---------------------------------------------------------------- 店・事務所・マンション
def shopfront(w, r, x0, x1, H, hi, sd=0., sy=2.80):
    """1 階の店先：ガラス・扉・腰・看板・日よけ・のれん"""
    b = w.b; holes = [(x0, x1, .0, 2.75)]; g = -.45; n = max(2, round((x1-x0)/1.3)); room = r.choice(ROOM); st = (x1-x0)/n; dr = r.randrange(n); fr = r.choice(['alu', 'black', 'brown', 'dark'])
    shut = r.random() < .16
    if shut: w.rect('batlas', x0, x1, 0, 2.75, -.12, ruv(r.choice(SHUT)))
    else:
        for k in range(n):
            a, c = x0+st*k, x0+st*(k+1); q = [room[0]+(room[2]-room[0])*((k % 4)/4), room[1], room[0]+(room[2]-room[0])*((k % 4+1)/4), room[3]]; w.rect('batlas', a, c, 0, 2.75, g-.01, ruv(q)); y = .06 if k == dr else .42
            w.pal(fr, a, c, 0, y, g+.03); w.pal(fr, a, a+.05, y, 2.75, g+.04); w.pal(fr, a, c, 2.12, 2.18, g+.035)
        w.pal(fr, x1-.05, x1, 0, 2.75, g+.04); w.pal(fr, x0, x1, 2.68, 2.75, g+.04); a = x0+st*dr; w.pal('alu', a+st-.14, a+st-.10, .9, 1.4, g+.08)
        if hi and r.random() < .35: w.rect('batlas', a-.1, a+st+.1, 1.75, 2.35, .05, ruv(r.choice(NOREN))); b.face('batlas', [w.P(a+st+.1, 1.75, .045), w.P(a-.1, 1.75, .045), w.P(a-.1, 2.35, .045), w.P(a+st+.1, 2.35, .045)], ruv(NOREN[0]))
    P = w.P; q = -.12 if shut else g
    for f in ([P(x0, 0, 0), P(x0, 0, q), P(x0, 2.75, q), P(x0, 2.75, 0)], [P(x1, 0, q), P(x1, 0, 0), P(x1, 2.75, 0), P(x1, 2.75, q)], [P(x0, 2.75, 0), P(x0, 2.75, q), P(x1, 2.75, q), P(x1, 2.75, 0)]): b.face('bpal', f, puv('light'))
    W = x1-x0; sw = min(W-.2, 3.8); c = (x0+x1)/2; k = r.randrange(24) if r.random() < .3 else r.randrange(16)
    if not shut or r.random() < .5: w.box('dark', x0+.05, x1-.05, sy, sy+sw/4+.10, sd, sd+.20 if not sd else sd+.10, 'FTLRD'); w.rect('batlas', c-sw/2, c+sw/2, sy+.05, sy+.05+sw/4, sd+(.115 if sd else .215), ruv(HS[k]))
    if not shut and r.random() < .4:
        a = r.choice(AWN); m = max(1, round(W/1.8))
        for i in range(m): p, z = x0+W*i/m, x0+W*(i+1)/m; b.face('batlas', [P(p, 2.30, 1.15), P(z, 2.30, 1.15), P(z, 2.78, .2), P(p, 2.78, .2)], ruv(a)); b.face('batlas', [P(z, 2.30, 1.15), P(p, 2.30, 1.15), P(p, 2.78, .2), P(z, 2.78, .2)], ruv(a)); b.face('batlas', [P(p, 2.12, 1.15), P(z, 2.12, 1.15), P(z, 2.30, 1.15), P(p, 2.30, 1.15)], ruv((a[0], a[1], a[2], a[1]+.02)))
    if hi and r.random() < .3: s = r.choice([x0-.6, x1+.6]); (w.box('red', s-.5, s+.5, 0, 1.83, .08, .80, 'FLRT', VEND) if .5 < s < w.L-.5 else None)
    return holes
def vsign(w, s, y, H, k, o=0.):
    """道へ突き出した縦看板"""
    b = w.b; W = H/4; P = lambda a, c, d: w.P(a, c, d+o); w.box('dark', s-.10, s+.10, y-.05, y+H+.05, o+.15, o+.25+W, 'FTDLRB')
    for sg in (1, -1): x = s+sg*.112; q = [P(x, y, .20+(0 if sg > 0 else W)), P(x, y, .20+(W if sg > 0 else 0)), P(x, y+H, .20+(W if sg > 0 else 0)), P(x, y+H, .20+(0 if sg > 0 else W))]; b.face('batlas', q[::-1] if False else ([q[1], q[0], q[3], q[2]] if sg > 0 else [q[1], q[0], q[3], q[2]]), ruv(VS[k]))
    for h in (y+.4, y+H-.4): w.box('gray', s-.04, s+.04, h-.04, h+.04, o, o+.16, 'TDLR')
def rooftop(b, ring, h, r, hi, sign=None):
    """屋上：手すり壁・階段室・貯水タンク・室外機・看板"""
    b.poly('concrete', ring, h+.02, 6.); cap(b, ring, h, h+.95, .20, 'light'); p = Polygon(ring); q = p.buffer(-2.4, join_style=2)
    if q.is_empty or q.geom_type != 'Polygon' or q.area < 6: return
    e = max(zip(ring, ring[1:]), key=lambda s: math.dist(*s)); u = (np.array(e[1])-e[0])/math.dist(*e); n = np.array([-u[1], u[0]]); c = np.array(q.representative_point().coords[0]); ok = lambda P, m: q.buffer(1.2).contains(Point(P).buffer(m)); A = np.array([u[0], 0, u[1]]); Bz = np.array([n[0], 0, n[1]])
    if p.area > 70 and ok(c, 1.0): b.box3((c[0], h+1.4, c[1]), A*1.5, (0, 1.4, 0), Bz*1.9, 'light', faces='FBLRT'); f = c-n*1.92; b.box3((f[0], h+1.1, f[1]), -A*.45, (0, 1.05, 0), -Bz*.03, 'gray', uvf=DOOR[3], faces='F'); b.box3((c[0], h+2.86, c[1]), A*1.62, (0, .07, 0), Bz*2.02, 'gray', faces='FBLRTD')
    t = c+u*4.2
    if hi and p.area > 90 and ok(t, 1.3) and r.random() < .75:
        [b.box3((t[0]+a*.8, h+.55, t[1]+d*.8), (.06, 0, 0), (0, .55, 0), (0, 0, .06), 'dark', faces='FBLR') for a in (-1, 1) for d in (-1, 1)]
        if r.random() < .5: cyl(b, t, 1.05, h+1.1, h+2.9, 'cream', 12)
        else: b.box3((t[0], h+2.0, t[1]), A*1.1, (0, .9, 0), Bz*1.1, 'cream', faces='FBLRTD'); [b.box3((t[0], h+1.4+k*.6, t[1]), A*1.13, (0, .03, 0), Bz*1.13, 'light', faces='FBLRTD') for k in range(3)]
    for k in range(r.randint(2, 5)):
        t = c-u*(3.0+1.25*k)+n*(.4 if k % 2 else -.4)
        if ok(t, .5): b.box3((t[0], h+.62, t[1]), A*.45, (0, .55, 0), Bz*.36, 'light', uvf=ACF, faces='FBLRT')
    if hi and r.random() < .4: t = c+n*2.2; b.box3((t[0], h+3.0, t[1]), (.03, 0, 0), (0, 3.0, 0), (0, 0, .03), 'alu', faces='FBLR'); [b.box3((t[0], h+4.6+k*.3, t[1]), A*(.7-.12*k), (0, .015, 0), Bz*.015, 'alu', faces='FBTD') for k in range(4)]
def rc(b, ring, h, front, blocked, shops, low=0., kind=None):
    """鉄筋の建物：マンションか事務所。shops なら 1 階は店"""
    r = b.r; fl = max(1, round(h/3.3)); fh = h/fl; hi = b.full; P = finish_ring(ring); walls = [Wall_(b, a, c) for a, c in zip(P, P[1:]) if math.dist(a, c) > .05]; F = front(walls); kind = kind or r.choice(['apt', 'apt', 'office', 'office', 'office2']); wm = r.choice(dict(apt=['bw4', 'bw1', 'bw2', 'bw4'], office=['bw3', 'bw4', 'bw2', 'bw3'], office2=['bw3', 'bw1'])[kind]); fr = r.choice(['alu', 'black', 'dark']); acc = r.choice(['light', 'white', 'cream', 'slate'])
    far = [i for i in range(len(walls)) if i != F and walls[i].L > 6 and float(walls[i].n@walls[F].n) < -.7]; bk = max(far, key=lambda i: walls[i].L) if far else -1
    balw = F if kind == 'apt' else -1
    for i, w in enumerate(walls):
        L = w.L; bl = blocked(w); H = []; w.rect('concrete', 0, L, min(low, -.4), .0, .02, [(0, low/6), (L/6, low/6), (L/6, 0), (0, 0)])
        street = i == F or (shops and L > 7 and not bl and float(w.n@walls[F].n) > -.3 and r.random() < .35)
        if bl or L < 2.2: w.skin(wm, 0, h, []); continue
        f0 = 0
        if street:                                       # 1 階
            f0 = 1; m = max(1, round((L-.6)/5.2)) if shops else 1; g = (L-.6)/m
            if shops:
                for k in range(m): H += shopfront(w, r, .3+g*k+.18, .3+g*(k+1)-.18, fh, hi, *((1.36, fh+.04) if i == balw and L > 5 and fl > 1 else ()))
            else:                                        # 玄関ホール
                c = L*r.choice([.25, .5, .75]); x0, x1 = max(.4, c-1.4), min(L-.4, c+1.4); H += shopfront_plain(w, r, x0, x1, fr); [H.append(w.window(a, a+1.6, .9, 2.4, fr, mul=1)) for a in np.arange(.6, L-2.2, 2.6) if a+1.6 < x0-.3 or a > x1+.3]
        if i == balw and L > 5 and fl > 1:               # ベランダのある面
            m = max(1, round(L/5.6)); g = L/m; dp = 1.35; gl = r.random() < .35
            for f in range(f0, fl):
                y = f*fh
                for k in range(m):
                    a = g*k; H.append(w.window(a+.45, a+g*.50, y+.12, y+2.15, fr, mul=1, sill=False)); H.append(w.window(a+g*.56, a+g-.55, y+.12, y+2.15, fr, mul=1, sill=False))
                    if hi: w.ac(a+g*.53, y+.10, .10); w.box('light', a+g-.03, a+g+.03, y+.1, y+2.0, 0, dp-.1, 'LRF') if k < m-1 else None
                if f == 0: continue
                w.box(acc, 0, L, y-.16, y+.06, 0, dp, 'FTLRD')
                if gl and hi: w.rail(.05, L-.05, y+.06, y+1.15, dp-.05, fr)
                elif gl: w.pal('slate', .05, L-.05, y+.1, y+1.1, dp-.05); w.box(fr, .05, L-.05, y+1.1, y+1.16, dp-.08, dp-.02, 'FTB')
                else:
                    w.skin(wm if r.random() < 2 and wm != 'bw2' else 'bw4', y+.06, y+1.05, [], 0, L, dp); b.face('bpal', [w.P(L, y+.06, dp-.12), w.P(0, y+.06, dp-.12), w.P(0, y+1.05, dp-.12), w.P(L, y+1.05, dp-.12)], puv('light')); w.box('alu', 0, L, y+1.12, y+1.17, dp-.09, dp-.03, 'FTB'); w.pal('light', 0, L, y+1.05, y+1.055, dp-.0) if False else None; b.face('bpal', [w.P(0, y+1.05, dp), w.P(L, y+1.05, dp), w.P(L, y+1.05, dp-.12), w.P(0, y+1.05, dp-.12)], puv('light'))
                for e in (0, L): q = [w.P(e, y+.06, 0), w.P(e, y+.06, dp), w.P(e, y+1.05, dp), w.P(e, y+1.05, 0)]; b.face('bpal', q if e == 0 else q[::-1], puv(acc)); b.face('bpal', q[::-1] if e == 0 else q, puv(acc))
            for k in range(1, m): w.box(acc, g*k-.12, g*k+.12, f0*fh, h, 0, .30, 'FLR') if kind == 'apt' and False else None
            w.box(acc, 0, L, h-.12, h+.08, 0, dp, 'FTLRD')
        elif kind == 'apt' and i == bk and hi:           # 廊下側：扉と小窓と手すり
            m = max(1, round(L/5.6)); g = L/m
            for f in range(fl):
                y = f*fh
                for k in range(m): a = g*k+g*.2; w.rect('batlas', a, a+.9, y+.06, y+2.1, .015, ruv(DOOR[3])); H.append(w.window(a+1.5, a+2.4, y+1.1, y+2.0, fr, mul=0)) if a+2.5 < L else None
                if f: w.box(acc, 0, L, y-.14, y+.04, 0, 1.3, 'FTLRD'); w.pal(acc, 0, L, y+.04, y+1.1, 1.3); b.face('bpal', [w.P(L, y+.04, 1.2), w.P(0, y+.04, 1.2), w.P(0, y+1.1, 1.2), w.P(L, y+1.1, 1.2)], puv(acc)); w.box('alu', 0, L, y+1.1, y+1.15, 1.2, 1.3, 'FTB')
        else:
            if kind == 'office2' and L > 5:              # 横に連なる窓
                m = max(1, round((L-.8)/1.5)); g = (L-.8)/m
                for f in range(f0, fl):
                    y = f*fh; k = 0
                    while k < m: c = min(m-k, 3); H.append(w.window(.4+g*k, .4+g*(k+c)-(.0 if k+c < m else 0), y+.95, y+2.65, fr, dp=.14, mul=c-1, sill=False)); k += c
                    w.box(acc, .3, L-.3, y+.80, y+.92, 0, .10, 'FTLRD'); w.box(acc, .3, L-.3, y+2.68, y+2.80, 0, .16, 'FTLRD')
            else:
                bay = 3.4 if kind != 'apt' else 4.2; m = max(1, round(L/bay)); g = L/m; ww = min(g-.9, 2.1 if kind != 'apt' else 1.1)
                for f in range(f0, fl):
                    y = f*fh
                    for k in range(m):
                        c = g*(k+.5)
                        if ww > .5 and (kind != 'apt' or r.random() < .8): H.append(w.window(c-ww/2, c+ww/2, y+.95, y+(2.65 if kind != 'apt' else 2.0), fr, dp=.16, mul=1 if ww > 1.2 else 0, tran=y+2.15 if kind != 'apt' and hi else 0))
                if kind == 'office' and L > 6: [w.box(acc, g*k-.18, g*k+.18, (4.05 if street else 0), h, 0, .26, 'FLR') for k in range(1, m)]
            if hi and L > 5: w.pipe(.25, 0, h, 'light', .05); (w.ac(L-.9, .1, .1) if not street else None)
        w.skin(wm, 0, h, H)
        if street and shops and i != balw: w.box(acc, 0, L, 3.92, 4.08, 0, .28, 'FTLRD')
        if street and shops and fl > 2 and r.random() < .8: vsign(w, r.choice([.5, L-.5]), fh+1.15, min(4.4, (fl-1)*fh-1.4), r.randrange(16), 1.36 if i == balw else 0)
    side = [w for i, w in enumerate(walls) if i not in (F, bk) and w.L > 7.5 and not blocked(w)]
    if side and fl >= 3 and hi and r.random() < .45:     # 外階段
        w = side[0]; x0, x1 = w.L*.5-2.3, w.L*.5+2.3
        for f in range(fl):
            y = f*fh
            for k, (a, c, d0, d1, ya, yb) in enumerate(((x0+1, x1-1, .15, 1.05, y, y+fh/2), (x1-1, x0+1, 1.10, 2.0, y+fh/2, y+fh))):
                A, B = np.array(w.P(a, ya, (d0+d1)/2)), np.array(w.P(c, yb, (d0+d1)/2)); v = B-A; l = np.linalg.norm(v); v = v/l; sd = np.array([w.n[0], 0, w.n[1]]); up = np.cross(v, sd); up = up if up[1] > 0 else -up; b.box3((A+B)/2+up*.06, v*l/2, up*.07, sd*.45, 'slate', faces='TDFB'); b.box3((A+B)/2+up*1.0+sd*(.45 if k else -.45)*1, v*l/2, up*.025, sd*.025, 'slate', faces='TDFB')
            w.box('slate', x1-1, x1, y+fh/2-.08, y+fh/2+.02, .1, 2.05, 'FTLRD'); w.box('slate', x0, x0+1, y+fh-.08, y+fh+.02, 0, 2.05, 'FTLRD'); w.rail(x0, x1, y+fh, y+fh+1.0, 2.03, 'slate', .4)
        for a in (x0, x1): w.box('slate', a-.06, a+.06, 0, h, 1.95, 2.07, 'FBLR')
    rooftop(b, P, h, r, hi)
def shopfront_plain(w, r, x0, x1, fr):
    b = w.b; w.rect('batlas', x0, x1, .05, 2.5, -.6, ruv(ROOM[1])); [w.pal(fr, x-.03, x+.03, .05, 2.5, -.55) for x in np.linspace(x0+.03, x1-.03, 4)]; w.pal(fr, x0, x1, 2.1, 2.18, -.55); P = w.P
    for f in ([P(x0, 0, 0), P(x0, 0, -.6), P(x0, 2.5, -.6), P(x0, 2.5, 0)], [P(x1, 0, -.6), P(x1, 0, 0), P(x1, 2.5, 0), P(x1, 2.5, -.6)], [P(x0, 2.5, 0), P(x0, 2.5, -.6), P(x1, 2.5, -.6), P(x1, 2.5, 0)], [P(x0, .05, 0), P(x1, .05, 0), P(x1, .05, -.6), P(x0, .05, -.6)]): b.face('bpal', f, puv('sand'))
    w.box('dark', x0-.3, x1+.3, 2.62, 2.80, 0, 1.4, 'FTLRD'); return [(x0, x1, .0, 2.5)]

# ---------------------------------------------------------------- 倉庫・工場
def ware(b, ring, rect, h, rf, front, blocked, low=0.):
    r = b.r; P = finish_ring([tuple(p) for p in rect] if rect is not None else ring); hi = b.full; wm = r.choice(['bw6', 'bw6', 'bw7', 'bw6']); tr = r.choice(['navy', 'white', 'green', 'red', 'gray']); walls = [Wall_(b, a, c) for a, c in zip(P, P[1:]) if math.dist(a, c) > .05]; F = front(walls); lo = r.random() < .5 and h > 6
    for i, w in enumerate(walls):
        L = w.L; H = []; bl = blocked(w); w.rect('concrete', 0, L, low, .9, .06, [(0, low/6), (L/6, low/6), (L/6, .15), (0, .15)]); w.box('light', 0, L, .86, .92, 0, .07, 'FT')
        if not bl and L > 5:
            if i == F or (L > 24 and r.random() < .4):       # シャッターの並び
                sw, sh = (3.6, min(4.2, h-1.6)) if h > 6 else (2.8, 2.9); n = max(1, min(8, int((L-3)/(sw+1.6)))); g = (L-2.4)/n; c0 = r.choice(SHUT)
                for k in range(n):
                    c = .6+g*(k+.5); x0, x1 = c-sw/2, c+sw/2; op = r.random() < .22; H.append((x0, x1, .0, sh)); w.rect('batlas', x0, x1, .9+(sh-.9)*(.55 if op else 0) if op else 0, sh, -.14, ruv(c0)) if not op else (w.rect('batlas', x0, x1, 0, sh*.62, -1.6, ruv(ROOM[4])), w.rect('batlas', x0, x1, sh*.62, sh, -.14, ruv(c0)))
                    for q in ([w.P(x0, 0, 0), w.P(x0, 0, -.16), w.P(x0, sh, -.16), w.P(x0, sh, 0)], [w.P(x1, 0, -.16), w.P(x1, 0, 0), w.P(x1, sh, 0), w.P(x1, sh, -.16)]): b.face('bpal', q, puv('gray'))
                    w.box(tr, x0-.14, x0, 0, sh+.14, 0, .10, 'FLR'); w.box(tr, x1, x1+.14, 0, sh+.14, 0, .10, 'FLR'); w.box(tr, x0-.14, x1+.14, sh, sh+.32, 0, .16, 'FTLRD'); [w.box('yellow', e-.07, e+.07, 0, .9, .35, .49, 'FLRTB') for e in (x0-.25, x1+.25)] if hi else None
                w.box('light', .4, L-.4, sh+.55, sh+.72, 0, 2.6, 'FTLRD') if h > sh+1.6 else None
                if hi and h > sh+1.6: [w.box('gray', x-.03, x+.03, sh+.72, min(h-.4, sh+2.0), 1.2, 1.26, 'FBLR') for x in np.linspace(1, L-1, max(2, int(L/6)))]
                if h > sh+2.4: S = min(8., L*.6); s = S/4; y = h-.5-s; y > sh+.8 and (w.box('white', L/2-S/2-.1, L/2+S/2+.1, y-.08, y+s+.08, 0, .10, 'FTLRD'), w.rect('batlas', L/2-S/2, L/2+S/2, y, y+s, .115, ruv(HS[r.randrange(16, 22)])))
            else:
                x = r.uniform(1, L-2); w.rect('batlas', x, x+.95, .05, 2.15, .02, ruv(DOOR[3])); w.box(tr, x-.2, x+1.15, 2.3, 2.4, 0, .9, 'FTLRD'); H.append((x-.001, x, 0, .01))
                for k in range(int(L/4.2)):
                    c = 2.1+k*4.2
                    if abs(c-x-.5) > 1.9 and r.random() < .85: H.append(w.window(c-.85, c+.85, 1.5, 2.6, 'alu', dp=.08, mul=1))
            if lo: [H.append(w.window(c-.9, c+.9, h-1.5, h-.7, 'alu', dp=.08, mul=2, sill=False)) for c in np.arange(2.4, L-1.4, 4.8)] if i != F else None
            [w.pipe(x, .9, h, 'light', .06) for x in np.arange(.3, L, 12)] if hi else None
        w.skin(wm, .0 if any(q[2] == 0 for q in H) else .5, h, H)
        w.box(tr, -.05, L+.05, h-.22, h+.30, -.05, .14, 'FTLRDB')
    if rect is not None:
        D = math.dist(P[1], P[2]); top = roof(b, P[:4], h+.18, min(2.6, D*.5*.14), .10, 'roof_'+rf, wm, False, False); c = np.array(P[0]); u = (np.array(P[1])-c)/math.dist(P[0], P[1]); m = (np.array(P[0])+np.array(P[3]))/2
        for s in np.arange(5, math.dist(P[0], P[1])-3, 9) if hi else (): q = m+u*s; cyl(b, q, .38, top-.1, top+.75, 'alu', 8)
    else: b.poly('roof_'+rf, P, h+.05)
def canopy(b, ring, h, rf):
    """柱と屋根だけの建物"""
    P = finish_ring(ring); b.poly('roof_'+rf, P, h+.30); b.poly('eave', P, h); e = b.M['eave']; e[2] = [e[2][i+j] for i in range(0, len(e[2]), 3) for j in (0, 2, 1)]
    for a, c in zip(P, P[1:]):
        L = math.dist(a, c)
        if L < .1: continue
        w = Wall_(b, a, c); w.box('white', 0, L, h-.05, h+.36, -.05, .05, 'FTBD'); w.box('gray', 0, L, h-.35, h-.05, -.55, -.40, 'FBD')
        for s in np.linspace(.6, max(.6, L-.6), max(1, int(L/6)+1)): w.box('gray', s-.10, s+.10, -.3, h-.05, -.58, -.38, 'FBLR')

# ---------------------------------------------------------------- 下道のデータ（bake.py）から使う
def rect4(g):
    m = g.minimum_rotated_rectangle; c = list(m.exterior.coords)[:4]; c = c if LinearRing(c).is_ccw else c[::-1]
    return (c[1:]+c[:1] if math.dist(c[0], c[1]) < math.dist(c[1], c[2]) else c), g.area/m.area
class Dress:
    def __init__(s, B, A, meta, road, on=None, skirt=-3.):
        m = json.load(open(meta)); R = np.array(m['route']).reshape(-1, 3); s.route = LineString(R[:, [0, 2]]); s.A = A; s.B = list(B); s.G = [q[0] for q in s.B]; s.t = STRtree(s.G); s.road = road; s.on = on; s.skirt = skirt; s.n = [0, 0, 0]
        for q in m.get('streams', []): pass
    def __iter__(s):
        A = s.A
        for i, it in enumerate(s.B):
            sn = {k: (len(v[0]), len(v[2]), v[3]) for k, v in A.items()}; yield it
            g = it[0]; d = s.route.distance(g)
            if d > 95 or g.area < 12: s.n[2] += 1; continue
            new = {k: v for k, v in A.items() if len(v[0]) > sn.get(k, (0,))[0]}; kinds = {k[2]: v[0][sn.get(k, (0,))[0]] for k, v in new.items()}
            rf = next((k.split('_')[1] for k in kinds if k[:5] in ('roof_', 'tile_')), 'gray'); wk = next((k for k in kinds if k.startswith(('house', 'rc', 'ware', 'shed'))), None); ring = finish_ring(list(g.exterior.coords)[:]); y0 = min(s.on(*p) for p in ring) if s.on else 0.
            top = max(q[1] for q in kinds[wk]) if wk else max(float(np.max(v[:, 1])) for v in kinds.values())-.3
            for k in new: v = A[k]; q = sn.get(k, (0, 0, 0)); del v[0][q[0]:]; del v[1][q[0]:]; del v[2][q[1]:]; v[3] = q[2]
            for k in [k for k in new if not A[k][0]]: del A[k]
            full = d < 38; s.n[0 if full else 1] += 1; b = Bld(int(g.centroid.x*131+g.centroid.y*977) & 0xffffff, full); h = round(top-y0, 2); rc4, fit = rect4(g); low = s.skirt if s.on else -.1
            gg = [s.G[j] for j in s.t.query(g.buffer(2)) if j != i]
            def blocked(w): p = LineString([w.P(w.L*.15, 0, .7)[::2], w.P(w.L*.85, 0, .7)[::2]]); return any(q.intersects(p) and q.intersection(p).length > .35*p.length for q in gg)
            def front(ws): return min(range(len(ws)), key=lambda j: (ws[j].L < 3.2)*60+(blocked(ws[j]))*40+s.road.distance(Point(ws[j].P(ws[j].L/2, 0, .5)[::2]))+min(20, s.route.distance(Point(ws[j].P(ws[j].L/2, 0, .5)[::2])))*.3)
            if wk is None: canopy(b, ring, h, rf)
            elif wk.startswith('rc') or (wk.startswith('ware') and h < 6 and d < 40 and g.area < 260): rc(b, ring, h, front, blocked, s.road.distance(g) < 18 and b.r.random() < .8, low)
            elif wk.startswith('ware'): ware(b, ring, rc4 if fit > .92 else None, h, rf, front, blocked, low)
            else: house(b, ring, rc4 if fit > .78 else None, max(2.7, h), {'white': 'gray', 'green': 'dark'}.get(rf, rf), front, blocked, low)
            key = (g.centroid.x, g.centroid.y)
            for m, (V, UV, T) in b.M.items(): V = np.array(V, float); V[:, 1] += y0; A.add(m, V, UV, T, key)
        print('建物：細かい', s.n[0], '中くらい', s.n[1], '遠く（元のまま）', s.n[2])

# ---------------------------------------------------------------- 置き物用の型（高速の沿道・夜街道・練習コース）
def kit(out):
    items = []; seed = 11
    def add(w, d, h, fn):
        nonlocal seed; seed += 7; b = Bld(seed, True); R = [(-w/2, -d/2), (w/2, -d/2), (w/2, d/2), (-w/2, d/2)]; fr = lambda ws: max(range(len(ws)), key=lambda j: ws[j].n[0]); fn(b, R, fr); items.append((w, d, h, b.M))      # 正面は +x
    no = lambda w: False; L = lambda R, w, d: ([R[1], R[2], R[3], R[0]] if d > w else R)
    for w, d, h in ((10, 10, 6), (10, 13, 6), (12, 11, 6), (10, 9, 6), (11, 15, 6)): add(w, d, h+0, lambda b, R, f, w=w, d=d, h=h: house(b, R, L(R, w, d), h, b.r.choice(['gray', 'dark', 'brown', 'blue']), f, no, -.6))
    for w, d, h in ((12, 9, 9.9), (12, 12, 9.9), (14, 16, 9.9), (13, 11, 13.2), (15, 14, 13.2), (14, 18, 13.2), (14, 10, 19.8), (16, 14, 19.8), (17, 18, 19.8), (20, 16, 19.8), (16, 15, 26.4), (18, 20, 26.4), (20, 15, 29.7), (17, 17, 36.3), (20, 22, 39.6), (22, 18, 49.5), (20, 20, 62.7)): add(w, d, h, lambda b, R, f, h=h: rc(b, R, h, f, no, h < 37 or b.r.random() < .5, -.6, None if h < 30 else b.r.choice(['office', 'office2', 'apt'])))
    names = sorted({m for i in items for m in i[3]}); o = bytearray(struct.pack('<4sii', b'BKT1', len(names), len(items)))
    for m in names: q = m.encode(); o += struct.pack('<B', len(q))+q
    tt = 0
    for w, d, h, M in items:
        top = max(max(p[1] for p in v[0]) for v in M.values()); o += struct.pack('<ffffi', w, d, h, top, len(M))
        for m, (V, UV, T) in M.items(): V = np.array(V, '<f4'); o += struct.pack('<iii', names.index(m), len(V), len(T))+V.tobytes()+np.array(UV, '<f4').tobytes()+np.array(T, '<i4').tobytes(); tt += len(T)//3
    open(out, 'wb').write(o); print('型', len(items), '三角形', tt, 'MB', len(o)/1e6, names); return items
if __name__ == '__main__': import sys; kit(sys.argv[1] if len(sys.argv) > 1 else 'res/bldkit.bytes')
