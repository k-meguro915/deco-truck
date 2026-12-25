"""
『デコトラ・レジェンド』運転席の内装 v2（Blender 5.x / bpy）。2026-12-25 に全部新しくモデリング。
トラック本体の FBX とは別のファイルにして、Unity（TruckController）が本体の古い内装と入れ替える。
  CabInterior.fbx     大型（標準・ショート・ロング共通）
  CabInterior_4t.fbx  4t
座標は Unity の向き（x=右, y=上, z=前、m）で書く。原点は接地面の中心。
オブジェクト名・材質名（DT_〜）は TruckController / TruckStyler / ChaseCamera が見ているので変えない。
使い方: python3 make_interior.py -- 出力フォルダ      （4t の内張りは make_truck4t.py の形を使う）
"""
import bpy, bmesh, math, os, sys, random
import numpy as np
from mathutils import Vector
A = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else ["."]
OUT = os.path.abspath(A[0]); HERE = os.path.dirname(os.path.abspath(__file__))
pi, sin, cos = math.pi, math.sin, math.cos
TILE = dict(Kinkazan=.42, Botan=.36, Leopard=.42, Sakura=.34, Suede=.30, Velvet=.5, Wood=.30, Marble=.4, FloorMat=.6)
def V(*p): return np.array(p if len(p) > 1 else p[0], float)
def nz(v): v = np.asarray(v, float); return v/np.linalg.norm(v)

# ------------------------------------------------------------------ 形をためる箱
class G:
    parts = {}; T = staticmethod(lambda P: P); name = "Interior"
def put(P, F, m, uv=None, group=None, ref=None):
    """P: 点(N,3)、F: 面のリスト、m: 材質名（面ごとのリストでもよい）。ref を渡すと、その点の方へ面を向ける"""
    P = np.asarray(P, float); g = G.parts.setdefault(group or G.name, dict(P=[], F=[], M=[], UV=[], n=0))
    ms = m if isinstance(m, (list, tuple)) else [m]*len(F)
    if ref is not None:
        ref = V(ref)       # 面の並びはそろっているので、全体でまとめて表裏を決める（ひだの急な面だけ裏返らないように）
        def nw(f): q = P[list(f)]; return np.cross(q, np.roll(q, -1, 0)).sum(0)
        if sum(np.dot(nw(f), nz(ref-P[f[0]])) for f in F) < 0:
            F = [tuple(f[::-1]) for f in F]; uv = [u[::-1] for u in uv] if uv else None
    for i, f in enumerate(F):
        if uv: g["UV"].append(uv[i])
        else:
            t = TILE.get(ms[i], .5); q = P[list(f)]; n = np.abs(np.cross(q[1]-q[0], q[-1]-q[0])); k = int(np.argmax(n)); ab = ((2, 1), (0, 2), (0, 1))[k]
            g["UV"].append([(p[ab[0]]/t, p[ab[1]]/t) for p in q])
    g["P"].append(G.T(P)); g["F"] += [tuple(j+g["n"] for j in f) for f in F]; g["M"] += ms; g["n"] += len(P)
def solid(P, F, m, bevel=0, seg=2, group=None, ang=35):
    """閉じた形。面の向きを外へそろえ、角を丸める"""
    bm = bmesh.new(); vs = [bm.verts.new(tuple(p)) for p in P]
    for f in F:
        try: bm.faces.new([vs[i] for i in f])
        except ValueError: pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel:
        es = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(ang)]
        bmesh.ops.bevel(bm, geom=es, offset=bevel, segments=seg, affect="EDGES", profile=.5, clamp_overlap=True)
    bm.verts.index_update(); put([tuple(v.co) for v in bm.verts], [tuple(v.index for v in f.verts) for f in bm.faces], m, group=group); bm.free()
def axes(R): return (V(1, 0, 0), V(0, 1, 0), V(0, 0, 1)) if R is None else R
def box(c, s, m, bevel=.004, R=None, seg=2, group=None):
    a, b, d = axes(R); c = V(c); h = [v/2 for v in s]
    P = [c+a*h[0]*i+b*h[1]*j+d*h[2]*k for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)]
    solid(P, [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)], m, min(bevel, min(s)*.45), seg, group)
def plate(c, w, h, r, t, m, R=None, bevel=.002, group=None, n=6):
    """角の丸い板。R=(右, 上, 手前)。手前へ t の厚み"""
    a, b, d = axes(R); c = V(c); O = rrect(w, h, r, n); N = len(O)
    P = [c+a*x+b*y for x, y in O]+[c+a*x+b*y+d*t for x, y in O]
    solid(P, [tuple(range(N)), tuple(range(2*N-1, N-1, -1))]+[(i, (i+1) % N, N+(i+1) % N, N+i) for i in range(N)], m, bevel, 2, group)
def rrect(w, h, r, n=6):
    r = min(r, w*.499, h*.499); out = []
    for cx, cy, a in ((w/2-r, h/2-r, 0), (-w/2+r, h/2-r, pi/2), (-w/2+r, -h/2+r, pi), (w/2-r, -h/2+r, 1.5*pi)):
        out += [(cx+r*cos(a+pi/2*k/n), cy+r*sin(a+pi/2*k/n)) for k in range(n+1)]
    return out
def frame(d):
    w = nz(d); t = V(0, 1, 0) if abs(w[1]) < .9 else V(1, 0, 0); u = nz(np.cross(t, w)); return u, np.cross(w, u), w
def lathe(o, d, prof, m, n=24, group=None, ref=None):
    """prof=[(軸の位置, 半径)]"""
    u, v, w = frame(d); o = V(o); P = []; F = []
    for t, r in prof: P += [o+w*t+(u*cos(2*pi*k/n)+v*sin(2*pi*k/n))*max(r, 1e-5) for k in range(n)]
    ms = []
    for i in range(len(prof)-1):
        F += [(i*n+k, i*n+(k+1) % n, (i+1)*n+(k+1) % n, (i+1)*n+k) for k in range(n)]; ms += [m[i] if isinstance(m, (list, tuple)) else m]*n
    if ref is not None: put(P, F, ms, None, group, ref); return
    # 外向き：断面の進む向きから決める
    A2 = sum((prof[i][0]*prof[(i+1) % len(prof)][1]-prof[(i+1) % len(prof)][0]*prof[i][1]) for i in range(len(prof)))
    put(P, [f[::-1] for f in F] if A2 > 0 else F, ms, None, group)
def tube(pts, r, m, n=8, group=None, closed=False, flat=1., up=None):
    P0 = [V(p) for p in pts]; N = len(P0); P = []; u = None
    for i, p in enumerate(P0):
        t = nz((P0[(i+1) % N]-P0[i-1]) if closed else (P0[min(i+1, N-1)]-P0[max(i-1, 0)]))
        if up is not None: u = nz(np.cross(V(up), t))
        elif u is None: u = frame(t)[0]
        else: u = nz(u-t*np.dot(u, t))
        v = np.cross(t, u); rr = r[i] if isinstance(r, (list, tuple, np.ndarray)) else r
        P += [p+(u*cos(2*pi*k/n)+v*sin(2*pi*k/n)*flat)*rr for k in range(n)]
    F = [(i*n+k, i*n+(k+1) % n, ((i+1) % N)*n+(k+1) % n, ((i+1) % N)*n+k) for i in range(N if closed else N-1) for k in range(n)]
    if not closed: F += [tuple(range(n))[::-1], tuple(range((N-1)*n, N*n))]
    put(P, F, m, None, group)
def ringtube(c, nrm, R, r, m, n=40, k=8, group=None):
    u, v, w = frame(nrm); tube([V(c)+(u*cos(2*pi*i/n)+v*sin(2*pi*i/n))*R for i in range(n)], r, m, k, group, True)
def sheet(fn, nu, nv, m, ref, group=None, uvs=None):
    """fn(u,v)->点 の面。ref の方へ向ける。m は (u,v)->材質 でもよい"""
    P = [fn(i/nu, j/nv) for j in range(nv+1) for i in range(nu+1)]; F = []; ms = []; uv = []; w = nu+1
    for j in range(nv):
        for i in range(nu):
            F.append((j*w+i, j*w+i+1, (j+1)*w+i+1, (j+1)*w+i)); ms.append(m((i+.5)/nu, (j+.5)/nv) if callable(m) else m)
            if uvs: uv.append([(a*uvs[0], b*uvs[1]) for a, b in ((i/nu, j/nv), ((i+1)/nu, j/nv), ((i+1)/nu, (j+1)/nv), (i/nu, (j+1)/nv))])
    put(P, F, ms, uv or None, group, ref)
def pic(c, R, w, h, m, uv=(0, 0, 1, 1), group=None):
    """R=(右, 上, 手前)。手前（見る人）を向いた絵の板"""
    a, b, d = R; c = V(c); u0, v0, u1, v1 = uv
    put([c-a*w/2-b*h/2, c+a*w/2-b*h/2, c+a*w/2+b*h/2, c-a*w/2+b*h/2], [(0, 1, 2, 3)], m, [[(u0, v0), (u1, v0), (u1, v1), (u0, v1)]], group, c+d)
def dial(c, d, r, m, group=None, n=40):
    """丸い絵（メーター）。d は見る人の方。右は -z を見る人から見て +x"""
    P = [V(c)+V(r*cos(2*pi*k/n), r*sin(2*pi*k/n), 0) for k in range(n)]
    put(P, [tuple(range(n))], m, [[(.5+.5*cos(2*pi*k/n), .5+.5*sin(2*pi*k/n)) for k in range(n)]], group, V(c)+V(d))
# ---- 同じ形をたくさん並べる
_s = {}
def bead(c, r, m, group=None, sy=1., n=6, k=4):
    key = (n, k)
    if key not in _s:
        P = [(sin(pi*j/k)*cos(2*pi*i/n), cos(pi*j/k), sin(pi*j/k)*sin(2*pi*i/n)) for j in range(1, k) for i in range(n)]+[(0, 1, 0), (0, -1, 0)]
        F = [(j*n+i, j*n+(i+1) % n, (j+1)*n+(i+1) % n, (j+1)*n+i) for j in range(k-2) for i in range(n)]
        F += [(len(P)-2, (i+1) % n, i) for i in range(n)]+[(len(P)-1, (k-2)*n+i, (k-2)*n+(i+1) % n) for i in range(n)]; _s[key] = (np.array(P), F)
    P, F = _s[key]; q = P*np.array([r, r*sy, r])+V(c); put(q, F, m, group=group)
def drop(c, r, L, m, group=None, n=6):
    """しずく形のクリスタル。c は上の端"""
    c = V(c); P = [c, c-V(0, L, 0)]+[c+V(r*.45*cos(2*pi*i/n), -L*.25, r*.45*sin(2*pi*i/n)) for i in range(n)]+[c+V(r*cos(2*pi*i/n), -L*.68, r*sin(2*pi*i/n)) for i in range(n)]
    F = [(0, 2+(i+1) % n, 2+i) for i in range(n)]+[(2+i, 2+(i+1) % n, 2+n+(i+1) % n, 2+n+i) for i in range(n)]+[(1, 2+n+i, 2+n+(i+1) % n) for i in range(n)]
    put(P, F, m, group=group)
def strand(top, L, r, m, m2=None, group=None, every=4, tip=True):
    n = max(1, int(L/(r*2.0))); t = V(top)
    for i in range(n): bead(t-V(0, r*(2*i+1), 0), r, m2 if m2 and i % every == every-1 else m, group, n=5, k=3)
    if tip: drop(t-V(0, n*2*r, 0), r*1.25, r*5, m2 or m, group, 5)
def swag(a, b, sag, r, m, m2=None, group=None):
    a, b = V(a), V(b); L = np.linalg.norm(b-a)+sag*1.2; n = max(3, int(L/(r*2)))
    for i in range(n+1): t = i/n; bead(a*(1-t)+b*t-V(0, sag*4*t*(1-t), 0), r, m2 if m2 and i % 4 == 0 else m, group, n=5, k=3)
def cushion(c, R, sz, m, ex=.38, nu=28, nv=16, group=None, fn=None):
    """ふっくらしたクッション（超楕円）。fn(x,y,z)->ふくらみの倍率"""
    a, b, d = axes(R); c = V(c); hx, hy, hz = (s/2 for s in sz); sp = lambda v: math.copysign(abs(v)**ex, v); P = []; F = []
    for j in range(nv+1):
        ph = -pi/2+pi*j/nv
        for i in range(nu):
            th = 2*pi*i/nu; x, y, z = sp(cos(ph))*sp(cos(th)), sp(sin(ph)), sp(cos(ph))*sp(sin(th))
            if fn: x, y, z = fn(x, y, z)
            P.append(c+a*x*hx+b*y*hy+d*z*hz)
    for j in range(nv): F += [(j*nu+i, (j+1)*nu+i, (j+1)*nu+(i+1) % nu, j*nu+(i+1) % nu) for i in range(nu)]
    put(P, F if np.dot(np.cross(a, b), d) > 0 else [f[::-1] for f in F], m, group=group)
def tuft(o, u, v, w, h, nrm, cell, depth, m, eye, group="InteriorTuft", res=8, edge=.05, btn="Gold"):
    """ひし形のボタン留め。折り目は斜めの格子、交点に金のボタン"""
    o, u, v, nrm = V(o), V(u), V(v), V(nrm); nx = max(1, round(w/cell)); ny = max(1, round(h/(cell*1.25))); cu, cv = w/nx, h/ny
    def H(x, y):
        a = x/cu+y/cv; b = x/cu-y/cv; e = min(1, min(x, w-x, y, h-y)/edge); e = max(e, 0)**.5
        return depth*(.10+.90*(abs(sin(pi*a))*abs(sin(pi*b)))**.42)*(.25+.75*e)
    sheet(lambda s, t: o+u*s*w+v*t*h+nrm*H(s*w, t*h), nx*res, ny*res, m, eye, group)
    for j in range(2*ny+1):
        for i in range(2*nx+1):
            if (i+j) % 2: continue
            x, y = i*cu/2, j*cv/2
            if .02 < x < w-.02 and .02 < y < h-.02: lathe(o+u*x+v*y+nrm*depth*.02, nrm, [(0, .011), (.006, .011), (.011, .007), (.013, 0)], btn, 8, group)
def fringe(a, b, L, m="Gold", group=None, step=.011, out=(0, 0, 0)):
    """房。a から b の線に、細い撚り糸を並べる"""
    a, b = V(a), V(b); n = int(np.linalg.norm(b-a)/step); d = nz(b-a); q = nz(np.cross(d, V(0, 1, 0))); P = []; F = []
    for i in range(n):
        p = a+d*(i+.5)*step; l = L*(1-.05*((i*7) % 3)); w = step*.36; k = len(P)
        P += [p-d*w*.6-q*w, p+d*w*.6-q*w, p+d*w*.6+q*w, p-d*w*.6+q*w]; e = p-V(0, l, 0); P += [e-d*w*1.3-q*w*1.3, e+d*w*1.3-q*w*1.3, e+d*w*1.3+q*w*1.3, e-d*w*1.3+q*w*1.3]
        F += [(k, k+1, k+5, k+4), (k+1, k+2, k+6, k+5), (k+2, k+3, k+7, k+6), (k+3, k, k+4, k+7), (k+4, k+5, k+6, k+7)]
    s = np.dot(np.cross(d, q), V(0, 1, 0)); put(P, F if s < 0 else [f[::-1] for f in F], m, group=group)
def tassel(p, L, m="Gold", group=None, r=.013):
    lathe(p, (0, -1, 0), [(0, 0), (0, r*.5), (L*.12, r), (L*.22, r*.55), (L*.27, r*.8), (L*.4, r*1.15), (L*.9, r*1.55), (L, r*1.45), (L, 0)], m, 10, group)

# ------------------------------------------------------------------ 部品
class C: pass     # 車種ごとの寸法（部品を作るときの枠の中の値）
def loft(st, m, ref, group):
    """st = [[点…], …] の断面をつなぐ。m は断面の区間ごとの材質"""
    k = len(st[0]); P = [p for s in st for p in s]; F = []; ms = []
    for i in range(len(st)-1):
        for j in range(k-1): F.append((i*k+j, i*k+j+1, (i+1)*k+j+1, (i+1)*k+j)); ms.append(m[j] if isinstance(m, (list, tuple)) else m)
    put(P, F, ms, None, group, None if ref is None else ref)

def dash():
    G.name = "DashBody"; hw, dx = C.hw, C.dx; eye = V(dx, 2.6, 3.9)
    # 手前の縁の線：運転席の前はへこみ、助手席側とドア側は手前へ回り込む
    def zf(x):
        z = 4.40+.045*math.exp(-((x-dx)/.42)**4)
        z -= .10*max(0, (x-(dx+.36))/(hw-dx-.36))**2 if x > dx+.36 else 0
        z -= .035*max(0, (-x-.25)/(hw-.25)); return z
    top = lambda x: 1.985+.012*cos(pi*x/hw/2)
    st = []; N = 72
    for i in range(N+1):
        x = -hw+2*hw*i/N; z = zf(x); y = top(x)
        S = [(5.02, y+.012), (4.92, y+.030), (4.75, y+.036), (4.60, y+.024), (z+.085, y+.006), (z+.040, y-.004)]
        S += [(z+.040-.040*sin(t), y-.044+.040*cos(t)) for t in np.linspace(.3, pi/2, 6)]
        S += [(z+.002, y-.075), (z+.018, y-.095), (z+.030, y-.10), (z+.030, y-.215), (z+.012, y-.225), (z+.002, y-.245), (z+.004, y-.33), (z+.03, y-.52), (z+.09, y-.66), (z+.16, y-.72), (4.95, y-.74)]
        st.append([V(x, b, a) for a, b in S])
    k = len(st[0])-1; m = ["Leopard"]*5+["Leopard"]*6+["Dash"]*(k-11); m[14] = "Sakura"
    m = ["Leopard"]*11+["Dash", "Dash", "Dash", "Sakura"]+["Dash"]*(k-15)
    loft(st[::-1], m[:k], None, "DashBody")
    # 縁の金のパイピングと帯のモール
    G.name = "InteriorProps"
    tube([(x, top(x)-.078, zf(x)-.001) for x in np.linspace(-hw+.01, hw-.01, 60)], .0065, "Gold", 8)
    for dy in (-.103, -.218): tube([(x, top(x)+dy, zf(x)+.026) for x in np.linspace(-hw+.01, hw-.01, 60)], .0045, "Chrome", 6)
    # 助手席側の房
    for a, b in ((-hw+.02, -.42),):
        xs = np.linspace(a, b, 12)
        for p, q in zip(xs, xs[1:]): fringe((p, top(p)-.082, zf(p)-.002), (q, top(q)-.082, zf(q)-.002), .048)
    # 曇り止めの吹き出し口（ガラスぎわ）
    for x in np.linspace(-hw+.22, hw-.22, 6):
        plate((x, top(x)+.0335, 4.86), .26, .055, .012, .004, "Dash", (V(1, 0, 0), V(0, 0, 1), V(0, 1, 0)), .0015)
        for j in range(11): box((x-.11+j*.022, top(x)+.0385, 4.86), (.008, .003, .040), "Chassis", 0)
    # ---- メーターのフード ----
    cx, cy = dx, 1.795
    def arch(t, w, h, hb):   # t 0..1 で右下→上→左下
        a = -.28+(pi+.56)*t; c, s = cos(a), sin(a); e = .72
        return V(cx+w*math.copysign(abs(c)**e, c), cy+(h if s > 0 else hb)*math.copysign(abs(s)**e, s), 0)
    sec = [(4.315, .000), (4.300, .010), (4.302, .022), (4.320, .031), (4.36, .034), (4.44, .034), (4.56, .030)]; inn = [(4.315, .000), (4.33, -.006), (4.382, -.010)]
    for S, mm in ((sec, ["Velvet"]*3+["Velvet"]*3), (inn, ["Dash"]*2)):
        rows = []
        for i in range(49):
            t = i/48; rows.append([arch(t, .385+o, .175+o-(.05*max(0, z-4.36)/.2), .165+o)+V(0, 0, z) for z, o in S])
        loft(rows[::-1] if S is sec else rows, mm, None, "InteriorProps")
    tube([arch(t, .395, .185, .175)+V(0, 0, 4.300) for t in np.linspace(0, 1, 60)], .0055, "Gold", 8)
    # 計器の板（木目）と、丸いくぼみのメーター
    P = [arch(t, .377, .167, .157)+V(0, 0, 4.3835) for t in np.linspace(0, 1, 50)]
    put(P, [tuple(range(50))], "Wood", group="InteriorProps", ref=eye)
    for c, r, mat in ((C.sp, .108, "GaugeSpeed"), (C.ta, .108, "GaugeTach"), (C.fu, .054, "GaugeFuel")):
        x, y, z = c; dial((x, y, z+.0065), (0, 0, -1), r, mat)
        lathe((x, y, z+.012), (0, 0, -1), [(0, r*1.0), (.004, r*.985), (.022, r*1.0), (.034, r*1.055), (.036, r*1.10), (.030, r*1.15), (.012, r*1.165), (0, r*1.17)], ["Dash", "Chrome", "Chrome", "Chrome", "Gold", "Chrome", "Chrome"], 48, ref=(x, y, z-.6))
    for i, col in enumerate(("LampGreen", "LampAmber", "LampRed", "LampBlue", "LampAmber", "LampGreen", "LampRed")):
        x = cx-.057+i*.019; box((x, 1.868, 4.381), (.012, .010, .006), col, .002)
    plate((cx, 1.832, 4.3825), .13, .030, .006, .006, "Dash", (V(1, 0, 0), V(0, 1, 0), V(0, 0, -1))); pic((cx, 1.832, 4.3755), (V(1, 0, 0), V(0, 1, 0), V(0, 0, -1)), .11, .016, "Display")
    # メーターの両わきのスイッチ（ロッカースイッチ 2×3）
    for sx in (-1, 1):
        for j in range(3):
            box((cx+sx*.343, 1.855-j*.040, 4.379), (.026, .030, .012), "Dash", .004); box((cx+sx*.343, 1.862-j*.040, 4.3715), (.010, .004, .002), ("LampGreen", "LampAmber", "LampBlue")[j], 0)
    # ---- 吹き出し口（丸いルーバー）----
    def vent(x, y, z, r=.062, yaw=0):
        d = nz((sin(yaw), .10, -cos(yaw))); a, b, w = frame(d); a = nz(np.cross(V(0, 1, 0), d)); b = np.cross(d, a); c = V(x, y, z)
        lathe(c, d, [(-.03, 0), (-.03, r*.86), (.004, r*.9), (.012, r*.97), (.012, r*1.08), (.004, r*1.16), (-.012, r*1.18)], ["Chassis", "Dash", "Chrome", "Gold", "Chrome", "Chrome"], 32, ref=c+d*.6)
        for j in range(-3, 4):
            y1 = j*r*.235; l = math.sqrt(max(0, (r*.88)**2-y1*y1)); box(c+b*y1-d*.004, (2*l, .004, .020), "Chrome" if j == 0 else "Dash", .001, (a, nz(b+d*.5), nz(d-b*.5)))
        lathe(c-d*.002, d, [(0, .010), (.012, .010), (.016, .006), (.016, 0)], "Chrome", 12)
    vz = lambda x: zf(x)+.004
    for x in (-hw+.12, -hw+.30, -.44, hw-.10): vent(x, top(x)-.160, vz(x)+.006, .050, 0)
    # ---- 助手席側：小物入れとつかまる棒 ----
    x0 = (-hw-.36)/2-.02; R = (V(1, 0, 0), nz((0, 1, -.06)), nz((0, -.06, -1))); z = zf(x0)
    plate((x0, 1.60, z+.012), hw-.52, .22, .03, .020, "Dash", R, .006); plate((x0, 1.60, z-.0075), hw-.60, .165, .022, .006, "Sakura", R, .003)
    for a in (0,): plate((x0, 1.675, z-.016), .12, .026, .012, .010, "Chrome", R, .003); plate((x0, 1.675, z-.026), .05, .010, .004, .003, "Gold", R, .001)
    L = hw-.62; tube([(x0-L/2, 1.755, z+.01), (x0-L/2+.015, 1.757, z-.045), (x0-L/2+.05, 1.758, z-.055), (x0+L/2-.05, 1.758, z-.055), (x0+L/2-.015, 1.757, z-.045), (x0+L/2, 1.755, z+.01)], .011, "Chrome", 12)
    # ---- まん中の操作盤（運転席へ向ける）----
    c0 = V(C.cx, 1.60, zf(C.cx)-.012); ya = math.radians(20); f = nz((sin(ya), .10, -cos(ya))); r = nz(np.cross(V(0, 1, 0), f))*-1
    if r[0] < 0: r = -r
    u = nz(np.cross(f, r)); u = u if u[1] > 0 else -u; S = (r, u, f); W, H = .37, .56; q = lambda x, y, d=0: c0+r*x+u*y+f*d
    plate(q(0, 0, -.10), W+.05, H+.04, .045, .112, "Sakura", S, .010); plate(q(0, 0, .012), W+.012, H, .034, .006, "Gold", S, .002); plate(q(0, 0, .013), W, H-.012, .030, .009, "Wood", S, .003); e = .022
    for sx in (-1, 1):   # 上：吹き出し口2つ
        plate(q(sx*.090, .222, e-.002), .165, .088, .016, .010, "Chrome", S, .003); plate(q(sx*.090, .222, e+.004), .145, .068, .010, .005, "Chassis", S, .001)
        for j in range(5): box(q(sx*.090, .196+j*.013, e+.012), (.140, .003, .012), "Dash", .001, (r, nz(u+f*.6), nz(f-u*.6)))
        box(q(sx*.090, .222, e+.018), (.010, .022, .006), "Chrome", .002, S)
    def unit(y, h, disp, knobs):   # 1DIN
        plate(q(0, y, e-.004), .340, h+.008, .006, .004, "Chrome", S, .001); plate(q(0, y, e-.002), .330, h, .005, .012, "Dash", S, .002)
        pic(q(disp[0], y+disp[1], e+.0115), S, disp[2], disp[3], "Display")
        for x, rr in knobs:
            lathe(q(x, y, e+.010), f, [(0, rr*1.12), (.003, rr*1.12), (.003, rr), (.018, rr*.94), (.021, rr*.8), (.021, 0)], ["Gold", "Gold", "Chrome", "Chrome", "Chrome"], 24); box(q(x, y+rr*.55, e+.0315), (.003, rr*.7, .0015), "Red", 0, S)
    unit(.135, .058, (.01, .008, .15, .024), ((-.135, .020), (.135, .020)))
    for i in range(6): box(q(-.055+i*.026, .113, e+.012), (.020, .009, .006), "Chrome", .002, S)
    unit(.062, .058, (-.07, .012, .11, .018), ((.110, .017), (.142, .010)))   # アンプ：レベル表示
    for i in range(10): box(q(-.012+i*.0085, .062, e+.0115), (.005, .008+.028*abs(sin(i*1.3+.6)), .002), "LampGreen" if i < 7 else "LampRed", 0, S)
    for i in range(5): box(q(-.135+i*.026, .044, e+.012), (.020, .010, .006), "Chrome", .002, S)
    for i, x in enumerate((-.115, 0, .115)):   # エアコンの丸つまみ
        lathe(q(x, -.030, e-.002), f, [(0, .046), (.006, .046), (.010, .040), (.010, .031), (.026, .028), (.030, .024), (.030, 0)], ["Chrome", "Chrome", "Dash", "Rubber", "Chrome", "Chrome"], 32)
        box(q(x, -.012, e+.029), (.004, .020, .003), "White", .001, S)
        for k in range(9): a = math.radians(-120+30*k); box(q(x+.0365*sin(a), -.030+.0365*cos(a), e+.0085), (.0025, .0025, .001), "LampAmber" if k > 5 else "White", 0, S)
    for j in range(2):   # トグルスイッチ 6×2（メッキのレバーと表示灯）
        for i in range(6):
            x, y = -.140+i*.056, -.108-j*.062; lathe(q(x, y, e-.001), f, [(0, .014), (.004, .014), (.004, .010), (.010, .009), (.010, 0)], "Chrome", 12)
            on = (i*3+j) % 4 != 0; d = nz(f+u*(.55 if on else -.55)); lathe(q(x, y, e+.008), d, [(0, .0028), (.018, .0038), (.024, .0045), (.027, .003), (.028, 0)], "Chrome", 8)
            lathe(q(x, y+.026, e), f, [(0, .0055), (.004, .005), (.006, 0)], (("LampGreen", "LampBlue")[j] if on else "LampRed"), 10)
    plate(q(0, -.232, e-.004), .30, .062, .010, .010, "Chrome", S, .003); plate(q(0, -.232, e+.004), .27, .040, .006, .004, "Dash", S, .001); box(q(0, -.212, e+.012), (.10, .008, .010), "Gold", .003, S)
    # ---- ナビ：ダッシュの上に立てた横長の画面。走行中は Unity がこの画面に地図を映す（DT_NavMap）----
    n = V(C.nav); ev = V(dx, 2.49, 3.94); f = nz(ev-n); r = nz(np.cross(f, V(0, 1, 0))); r = r if r[0] > 0 else -r; u = np.cross(f, r); u = u if u[1] > 0 else -u; S = (r, u, f)
    plate(n-f*.030, .336, .226, .018, .024, "Dash", S, .006); plate(n-f*.007, .330, .220, .016, .006, "Gold", S, .002); plate(n-f*.004, .318, .208, .012, .004, "Chassis", S, .001)
    pic(n+u*.019+f*.0012, S, .296, .148, "NavMap", (0, .25, 1, .75)); pic(n-u*.077+f*.0012, S, .296, .036, "NavMenu")
    p0 = n-f*.03-u*.06; b0 = V(n[0], top(n[0])+.03, n[2]+.07); tube([p0, p0-f*.03-u*.02, b0+V(0, .05, 0), b0], .013, "Chrome", 12); lathe(b0-V(0, .006, 0), (0, 1, 0), [(0, .055), (.010, .052), (.016, .035), (.022, .016), (.022, 0)], "Dash", 24)
    # ---- ハンドルの柱 ----
    w = V(C.wh); n = nz((0, .766, -.643)); G.name = "DashBody"
    lathe(w-n*.52, n, [(0, 0), (0, .085), (.10, .100), (.25, .104), (.36, .094), (.43, .080), (.455, .070), (.46, 0)], "Sakura", 32); lathe(w-n*.075, n, [(-.002, .072), (.004, .076), (.012, .074), (.016, .062), (.016, 0)], "Chrome", 32)
    G.name = "CabDetails"; e1 = V(1, 0, 0); e2 = nz(np.cross(n, e1)); e2 = e2 if e2[1] > 0 else -e2; s0 = w-n*.105
    for sx in (-1, 1):
        a = s0+e1*sx*.07; b = s0+e1*sx*.215+e2*.018; tube([a, a*.4+b*.6, b], [.009, .0075, .0065], "Dash", 10); tube([b, b+(b-a)*.10, b+(b-a)*.34, b+(b-a)*.38], [.008, .012, .011, .006], "Dash", 12); tube([b+(b-a)*.12, b+(b-a)*.16], .0125, "Chrome", 12)
    # 駐車ブレーキの引き手とキー
    lathe((dx+.30, 1.575, zf(dx+.30)+.02), (0, -.1, -1), [(0, .016), (.02, .012), (.055, .010), (.060, .026), (.085, .028), (.092, .020), (.092, 0)], ["Chrome", "Chrome", "Chrome", "Yellow", "Yellow", "Yellow"], 20)
    for sx, m in ((-.30, "Chrome"),): lathe((dx+sx+.06, 1.60, zf(dx)+.01), (0, 0, -1), [(0, .02), (.012, .018), (.012, 0)], m, 20); box((dx+sx+.06, 1.60, zf(dx)-.018), (.005, .026, .03), "Gold", .002); tassel((dx+sx+.06, 1.585, zf(dx)-.03), .07, "Red")
    # 無線機のマイクとらせんのコード（操作盤の左）
    mc = q0 = V(C.cx-.27, 1.60, zf(C.cx-.27)-.03); f = nz((.25, 0, -1)); r = nz((1, 0, .25)); u = V(0, 1, 0); S = (r, u, f)
    plate(mc-f*.012, .056, .105, .016, .026, "Dash", S, .006); box(mc+u*.064, (.020, .03, .016), "Chrome", .003, S)
    for j in range(5): box(mc+u*(.034-j*.008)+f*.0145, (.032, .003, .002), "Chrome", 0, S)
    for j in range(3):
        for i in range(3): box(mc+u*(-.012-j*.012)+r*(i-1)*.013+f*.0145, (.009, .008, .003), "White", .001, S)
    P = []; a, b, d = mc-u*.055, mc+V(.05, -.36, .02), mc+V(.16, -.10, .05)
    for i in range(361):
        t = i/360; c = a*(1-t)**2+b*2*t*(1-t)+d*t*t; tn = nz((b-a)*(1-t)+(d-b)*t); x1, y1, _ = frame(tn); k = .009*min(1, t*20, (1-t)*20); P.append(c+(x1*cos(t*2*pi*40)+y1*sin(t*2*pi*40))*k)
    tube(P, .0024, "Rubber", 5)
    # 足元の灯り（ネオンの色はガレージの設定と同じ）
    G.name = "InteriorProps"; tube([(x, 1.27, zf(x)+.085) for x in np.linspace(-hw+.05, hw-.05, 30)], .006, "Neon", 6)
    # ペダル
    for x, wd, h in ((dx-.17, .075, .085), (dx+.02, .095, .085), (dx+.20, .065, .17)):
        R = (V(1, 0, 0), nz((0, .85, .5)), nz((0, .5, -.85))); plate((x, 1.20, 4.36), wd, h, .012, .010, "Chrome", R, .003)
        for j in range(int(h/.02)): box(V(x, 1.20, 4.36)+R[1]*(-h/2+.014+j*.02)+R[2]*.011, (wd*.8, .008, .005), "Rubber", .002, R)
        tube([V(x, 1.20, 4.36)-R[2]*.002, (x, 1.28, 4.46), (x, 1.45, 4.50)], .009, "Chassis", 8)
    return zf, top

def wheel():
    G.name = "SteeringWheel"; c = V(C.wh); n = nz((0, .766, -.643)); e1 = V(1, 0, 0); e2 = nz(np.cross(n, e1)); e2 = e2 if e2[1] > 0 else -e2; R = .232
    N = 96; P = []; F = []; UV = []; k = 14
    for i in range(N):      # 木の輪：手のかかる裏側に指の形の波
        a = 2*pi*i/N; d = e1*cos(a)+e2*sin(a)
        for j in range(k):
            t = 2*pi*j/k; r = .0185*(1+.10*max(0, -sin(t))*cos(a*36)); P.append(c+d*(R+r*cos(t))+n*r*sin(t))
    for i in range(N):
        for j in range(k): F.append((i*k+j, ((i+1) % N)*k+j, ((i+1) % N)*k+(j+1) % k, i*k+(j+1) % k)); UV.append([(i*.16, j/k), ((i+1)*.16, j/k), ((i+1)*.16, (j+1)/k), (i*.16, (j+1)/k)])
    q = np.array(P); f0 = F[0]; nn = np.cross(q[f0[1]]-q[f0[0]], q[f0[2]]-q[f0[0]]); out = q[f0[0]]-(c+e1*R); fl = np.dot(nn, out) < 0
    put(P, [f[::-1] for f in F] if fl else F, "Wood", [u[::-1] for u in UV] if fl else UV)
    ringtube(c+n*.013, n, R-.0165, .0045, "Gold", 80, 8); ringtube(c-n*.004, n, R-.022, .006, "Chrome", 80, 8)
    for a in (-.32, pi+.32, -pi/2-.42, -pi/2+.42):       # 4本のスポーク（穴あき）
        d = e1*cos(a)+e2*sin(a); s = np.cross(n, d); B = R-.02
        for sg in (-1, 1): tube([c-n*.030+d*.05+s*sg*.020, c-n*.026+d*.10+s*sg*.017, c-n*.012+d*.17+s*sg*.011, c-n*.002+d*B+s*sg*.013], [.0085, .0075, .0065, .008], "Chrome", 10)
        for t in (.105, .135, .165): h = -.026+(t-.10)*.2; ringtube(c+d*t+n*h, n, .009, .0038, "Chrome", 14, 6)
        lathe(c+d*(R-.028)-n*.004, n, [(-.004, .008), (.008, .008), (.011, .005), (.011, 0)], "Gold", 12)
    # ホーンの大きなボタン：メッキの皿・ベルベット・金の桜
    lathe(c-n*.05, n, [(-.02, .030), (.0, .070), (.018, .080), (.030, .080), (.038, .074), (.040, .066), (.044, .062)], ["Chrome"]*4+["Gold"]*2, 40); lathe(c-n*.008, n, [(-.004, .064), (.008, .058), (.018, .044), (.024, .024), (.026, 0)], "Velvet", 32)
    sakura(c+n*.0145, n, e2, .030, "Gold"); s1 = c+(e1*-.72+e2*-.69)*R      # スピナー
    lathe(s1+n*.012, n, [(0, .020), (.006, .021), (.012, .014), (.026, .010), (.030, .014), (.031, 0)], "Chrome", 20); lathe(s1+n*.040, n, [(0, 0), (0, .014), (.010, .023), (.026, .025), (.040, .017), (.046, 0)], "CrystalPink", 8)

def sakura(c, n, up, r, m, group=None, t=.005):
    """五弁の桜の浮き彫り"""
    n = nz(n); up = nz(V(up)-n*np.dot(V(up), n)); rt = np.cross(up, n); c = V(c)
    for k in range(5):
        a = 2*pi*k/5; d = up*cos(a)+rt*sin(a); s = np.cross(n, d); O = [(0.10, 0), (.35, .22), (.62, .36), (.85, .33), (1.0, .17), (.90, 0), (1.0, -.17), (.85, -.33), (.62, -.36), (.35, -.22)]; N = len(O)
        P = [c+(d*x+s*y)*r for x, y in O]+[c+(d*(.1+(x-.1)*.86+.05)+s*y*.80)*r+n*t for x, y in O]+[c+d*r*.62+n*t*1.3]
        F = [(i, (i+1) % N, N+(i+1) % N, N+i) for i in range(N)]+[(N+i, N+(i+1) % N, 2*N) for i in range(N)]; put(P, F, m, None, group, c+n*r*6)
    lathe(c, n, [(0, r*.20), (t*1.3, r*.18), (t*2.2, r*.10), (t*2.4, 0)], m, 12, group)

def needles():
    for nm, c, L in (("NeedleSpeed", C.sp, .088), ("NeedleTach", C.ta, .088), ("NeedleFuel", C.fu, .040)):
        G.name = nm; x, y, z = c; k = L/.088
        solid([(x-.0045*k, y-.018*k, z-.002), (x+.0045*k, y-.018*k, z-.002), (x+.0014*k, y+L, z-.002), (x-.0014*k, y+L, z-.002), (x, y-.018*k, z-.006), (x, y+L, z-.004)], [(0, 1, 2, 3), (0, 4, 5, 3), (4, 1, 2, 5), (0, 1, 4), (3, 2, 5)], "Needle")
        lathe((x, y, z-.001), (0, 0, -1), [(0, .013*k+.002), (.006, .012*k+.002), (.009, .008*k), (.009, 0)], "Chrome", 20)

def seat(x, side):
    """空気ばねの運転席：横の土手・縦の畝・レースの掛け布・肘掛け"""
    G.name = "InteriorSeats"; ref = V(x, 9, 3.6)
    # 台：じゃばらと鉄の枠
    z0 = 3.63; prof = [(1.07, .19)]
    for sx in (-1, 1): box((x+sx*.20, 1.075, z0), (.030, .035, .52), "Chrome", .004)
    rows = []
    for i in range(17):
        y = 1.09+.25*i/16; o = .012*(1 if i % 2 else -1); rows.append([V(x+a, y, z0+b) for a, b in rrect(.36+2*o, .38+2*o, .06, 4)]+[V(x+rrect(.36+2*o, .38+2*o, .06, 4)[0][0], y, z0+rrect(.36+2*o, .38+2*o, .06, 4)[0][1])])
    P = [p for r_ in rows for p in r_]; k = len(rows[0]); c = V(x, 1.2, z0); F = [(i*k+j, i*k+j+1, (i+1)*k+j+1, (i+1)*k+j) for i in range(16) for j in range(k-1)]
    F2 = []
    for f in F:
        a, b, d = (np.array(P[t]) for t in f[:3]); nn = np.cross(b-a, d-a); F2.append(f if np.dot(nn, a-c) > 0 else f[::-1])
    put(P, F2, "Rubber"); box((x, 1.36, z0), (.46, .035, .47), "Dash", .012)
    def pad(o, u, v, w, W, H, T, bol, chan, mid="Suede", rim="Velvet", taper=None):
        """o=中心, u=横, v=縦, w=ふくらむ向き。横の土手と、縦の畝をもつ座ぶとん"""
        o, u, v, w = V(o), nz(u), nz(v), nz(w); nu, nv = 40, 30
        def pt(s, t):
            a, b = 2*s-1, 2*t-1; tw = taper(b) if taper else 1; e = max(0, 1-abs(a)**5)**.38*max(0, 1-abs(b)**7)**.38; aa = abs(a)
            h = T*.66 if aa < .58 else T*(.66+bol*sin(min(1, (aa-.58)/.30)*pi/2)); h *= 1-.0*b
            if aa < .56: h += .012*(abs(cos(a/.56*pi*chan/2))**.5)-.006-.010*max(0, 1-abs(abs(b)-.42)/.05)
            h -= .014*math.exp(-((aa-.57)/.022)**2); return o+u*a*W/2*tw+v*b*H/2+w*h*e
        r0 = o+w*3
        sheet(pt, nu, nv, lambda s, t: mid if abs(2*s-1) < .57 and abs(2*t-1) < .93 else rim, r0)
        sheet(lambda s, t: o+u*(2*s-1)*W/2*.985*(taper(2*t-1) if taper else 1)+v*(2*t-1)*H/2*.985-w*(T*.30*max(0, 1-abs(2*s-1)**5)**.4*max(0, 1-abs(2*t-1)**7)**.4), 16, 12, rim, o-w*3)
        for sg in (-1, 1): tube([pt(.5+sg*.285, t)+w*.004 for t in np.linspace(.06, .94, 20)], .0045, "Gold", 6)
        tube([o+(u*cos(a)*W/2*abs(cos(a))**-.62*(1) if abs(cos(a)) > 1e-3 else o*0)*(taper(math.copysign(abs(sin(a))**.38, sin(a))) if taper else 1)*.985+v*math.copysign(abs(sin(a))**.38, sin(a))*H/2*.985+w*.004 for a in np.linspace(0, 2*pi, 60, endpoint=False)], .0055, "Gold", 6, closed=True)
        return pt
    pad((x, 1.47, 3.66), (1, 0, 0), (0, -.06, 1), (0, 1, .06), .54, .52, .13, .50, 7)
    bk = nz((0, 1, -.13)); bw = nz((0, .13, 1)); tp = lambda b: 1-.10*max(0, b)**2-.03*max(0, -b)**2
    pad((x, 1.985, 3.435), (1, 0, 0), bk, bw, .54, .90, .12, .55, 7, taper=tp)
    # 頭あて（金の軸、白いレースの掛け布）
    hc = V(x, 2.565, 3.375)
    for sx in (-1, 1): tube([V(x+sx*.075, 2.40, 3.385), V(x+sx*.075, 2.52, 3.375)], .008, "Chrome", 10)
    cushion(hc, (V(1, 0, 0), bk, bw), (.30, .20, .13), "Velvet", .5); cushion(hc+bk*.028+bw*.003, (V(1, 0, 0), bk, bw), (.27, .155, .137), "White", .45)
    for i in range(11): a = -.115+i*.023; bead(hc+V(a, 0, 0)-bk*.052+bw*.062, .012, "White", sy=1.1, n=8, k=5)
    # 肘掛け（内側だけ下ろす）、シートベルト
    s = -side; a = V(x+s*.305, 1.755, 3.42); tube([a, a+V(0, .002, .10)], .02, "Chrome", 12); cushion((x+s*.305, 1.765, 3.62), None, (.065, .06, .36), "Velvet", .5); tube([(x+s*.305, 1.735, 3.47), (x+s*.305, 1.735, 3.77)], .004, "Gold", 6)
    G.name = "CabDetails"; t, b = V(x+side*.33, 2.72, 3.345), V(x+side*.30, 1.45, 3.52); d = nz(t-b); q = nz(np.cross(d, V(1, 0, 0)))
    box((t+b)/2, (.046, np.linalg.norm(t-b), .003), "Chassis", 0, (V(1, 0, 0), d, q)); box(t+V(0, .03, 0), (.055, .07, .025), "Dash", .006); box((x-side*.30, 1.53, 3.56), (.028, .10, .022), "Dash", .005); box((x-side*.30, 1.585, 3.56), (.020, .016, .018), "Red", .003)

def rose(c, r, seed, group="InteriorProps"):
    """幾重にも重ねた花びらのコサージュ"""
    rnd = random.Random(seed); c = V(c); g = pi*(3-math.sqrt(5)); n = 34
    for i in range(n):
        y = 1-2*(i+.5)/n; q = math.sqrt(max(0, 1-y*y)); d = V(q*cos(g*i), y, q*sin(g*i)); u, v, w = frame(nz(d+V(*[rnd.uniform(-.25, .25) for _ in range(3)]))); s = r*rnd.uniform(.46, .60); b = c+d*r*.50
        P = [b]+[b+(u*cos(2*pi*k/10)+v*sin(2*pi*k/10))*s*.55*(1+.05*cos(5*2*pi*k/10))+w*s*.26 for k in range(10)]+[b+(u*cos(2*pi*k/10)+v*sin(2*pi*k/10))*s*(1+.10*cos(3*2*pi*k/10+i))+w*s*(.42+.10*sin(4*2*pi*k/10)) for k in range(10)]
        F = [(0, 1+k, 1+(k+1) % 10) for k in range(10)]+[(1+k, 11+k, 11+(k+1) % 10, 1+(k+1) % 10) for k in range(10)]; m = "Petal" if i % 3 else "PetalLight"
        put(P, F, m, None, group, b+w*r*9); put(np.array(P), [f[::-1] for f in F], m, None, group, b-w*r*9)

def console():
    G.name = "InteriorProps"; w, L, z0 = .33, .74, 3.80; y1 = 1.40
    rows = [[V(a, y, z0+b) for a, b in rrect(w*k, L*k2, .05, 5)] for y, k, k2 in ((1.05, .94, .97), (1.09, .90, .95), (1.33, .96, .98), (y1-.04, 1, 1))]
    P = [p for r_ in rows for p in r_]; k = len(rows[0]); F = [(i*k+j, i*k+(j+1) % k, (i+1)*k+(j+1) % k, (i+1)*k+j) for i in range(3) for j in range(k)]; c = V(0, 1.2, z0)
    put(P, [f if np.dot(np.cross(np.array(P[f[1]])-P[f[0]], np.array(P[f[2]])-P[f[0]]), P[f[0]]-c) > 0 else f[::-1] for f in F], "Sakura", group="DashBody")
    up = (V(1, 0, 0), V(0, 0, 1), V(0, 1, 0)); plate((0, y1-.04, z0), w+.03, L+.03, .06, .018, "Gold", up, .006); plate((0, y1-.024, z0), w+.012, L+.012, .052, .022, "Marble", up, .006)
    O = rrect(w-.02, .36, .04, 5)      # 後ろ半分は金の手すり付きの小卓
    tube([(a, y1+.034, 3.62+b) for a, b in O], .0045, "Gold", 8, closed=True)
    for a, b in O[::3]: lathe((a, y1-.002, 3.62+b), (0, 1, 0), [(0, .006), (.006, .004), (.015, .006), (.024, .0035), (.034, .0035)], "Gold", 8)
    for sx in (-1, 1): lathe((sx*.080, y1-.002, 3.52), (0, 1, 0), [(0, .043), (.052, .046), (.056, .043), (.054, .038), (.010, .036), (.010, 0)], ["Gold", "Gold", "Gold", "Chassis", "Chassis"], 28, ref=(sx*.080, y1+.6, 3.2))
    lathe((-.080, y1+.012, 3.52), (0, 1, 0), [(0, .030), (.10, .033), (.108, .030), (.112, .024), (.114, 0)], ["Red", "Gold", "Chrome", "Chrome"], 24)      # 缶コーヒー
    # ティッシュ箱の布カバー
    box((.0, y1+.034, 3.68), (.24, .072, .12), "Kinkazan", .012, seg=3); fringe((-.12, y1+.024, 3.617), (.12, y1+.024, 3.617), .022, step=.008); tube([(-.05, y1+.071, 3.68), (0, y1+.073, 3.683), (.05, y1+.071, 3.68)], .006, "Gold", 6)
    sheet(lambda s, t: V(-.04+.08*s, y1+.070+.05*t*(1-.3*abs(2*s-1)), 3.68+.010*sin(s*9)*t), 10, 4, "White", (0, 1.6, 3.0)); sheet(lambda s, t: V(-.04+.08*s, y1+.070+.05*t*(1-.3*abs(2*s-1)), 3.681+.010*sin(s*9)*t), 10, 4, "White", (0, 1.6, 4.4))
    # シフトレバー：革のひだと根元の輪、曲がった軸
    kx, ky, kz = C.kb; bz = 4.02
    lathe((.03, y1-.004, bz), (0, 1, 0), [(0, .088), (.010, .086), (.014, .072)], "Chrome", 32)
    rows = []
    for i in range(15): t = i/14; rr = .072*(1-t)**.8+.013; rows.append([V(.03+(kx-.03)*t*.6+(rr*(1+.10*sin(t*pi)*cos(10*a)))*cos(a), y1+.008+.125*t, bz+(kz-bz)*t*.6+(rr*(1+.10*sin(t*pi)*cos(10*a)))*sin(a)) for a in np.linspace(0, 2*pi, 41)])
    P = [p for r_ in rows for p in r_]; F = [(i*41+j, i*41+j+1, (i+1)*41+j+1, (i+1)*41+j) for i in range(14) for j in range(40)]; put(P, [f[::-1] for f in F], "Leather")
    a = V(.03+(kx-.03)*.6, y1+.12, bz+(kz-bz)*.6); tube([a, (a+V(kx, ky, kz))/2+V(0, 0, .004), V(kx, ky, kz)], .0085, "Chrome", 12); lathe(a, (0, 1, 0), [(0, .016), (.010, .018), (.020, .013), (.022, 0)], "Gold", 16)
    rose((kx, ky-.055, kz-.020), .050, 3); tassel((kx+.02, ky-.09, kz-.05), .09)
    # ---- クリスタルのシフトノブ ----
    G.name = "ShiftKnob"; b = V(kx, ky, kz)
    lathe(b, (0, 1, 0), [(0, .010), (.004, .0125), (.014, .0165), (.020, .0145), (.026, .0175), (.044, .0180), (.050, .0165), (.050, 0)], "Chrome", 28); ringtube(b+V(0, .023, 0), (0, 1, 0), .0165, .0022, "Gold", 28, 6)
    lathe(b+V(0, .050, 0), (0, 1, 0), [(0, 0), (0, .0165), (.006, .0190), (.225, .0255), (.250, .0268), (.268, .0240), (.282, .0165), (.286, 0)], "KnobCrystal", 8); lathe(b+V(0, .055, 0), (0, 1, 0), [(0, 0), (0, .003), (.24, .005), (.24, 0)], "KnobCore", 8)
    rnd = random.Random(30)
    for i in range(110): t = rnd.uniform(.015, .25); a = rnd.uniform(0, 2*pi); rr = .0145*math.sqrt(rnd.random())*(1+t); bead(b+V(cos(a)*rr, .05+t, sin(a)*rr), rnd.uniform(.0011, .0026), "KnobBubble", n=5, k=3)

def chandelier(p=(-.05, 3.0, 4.25)):
    """天井のシャンデリア：金の腕と灯り、3段の輪、たるませた玉飾り、しずく"""
    G.name = "Chandelier"; x, y, z = p; c = V(p); dn = V(0, -1, 0); at = lambda r, a, h: c+V(r*cos(a), -h, r*sin(a))
    lathe(c, dn, [(-.002, 0), (-.002, .12), (.006, .128), (.012, .118), (.016, .096), (.026, .088), (.034, .060), (.046, .040), (.060, .020), (.075, .016)], "Gold", 48)
    lathe(c, dn, [(.07, .014), (.10, .026), (.115, .034), (.13, .026), (.15, .016), (.21, .014), (.24, .030), (.26, .036), (.28, .024), (.30, .010), (.32, .014), (.33, 0)], "Gold", 24)
    for r, h, n in ((.245, .075, 24), (.170, .165, 18), (.095, .240, 12)):
        ringtube(c+dn*h, dn, r, .0065, "Gold", 60, 8); ringtube(c+dn*(h+.012), dn, r, .0035, "Gold", 60, 6)
        for k in range(n):
            a, b = 2*pi*k/n, 2*pi*(k+1)/n; strand(at(r, a, h+.008), .042 if r > .2 else .036, .0062, "Crystal", "CrystalGold")
            if k % 2 == 0: swag(at(r, a, h+.008), at(r, 2*pi*(k+2)/n, h+.008), .045 if r > .2 else .034, .0055, "Crystal", "CrystalGold")
    for k in range(8):       # 腕と、ろうそく形の灯り
        a = 2*pi*(k+.5)/8; tube([at(.02, a, .13), at(.08, a, .185), at(.15, a, .165), at(.205, a, .115), at(.213, a, .092)], .0052, "Gold", 8)
        q = at(.213, a, .094); lathe(q, (0, 1, 0), [(0, 0), (.002, .020), (.007, .022), (.010, .010), (.012, .0085), (.030, .0085), (.030, 0)], ["Gold"]*3+["White"]*3, 14); lathe(q+V(0, .030, 0), (0, 1, 0), [(0, .005), (.008, .0098), (.018, .0085), (.032, .003), (.040, 0)], "BulbWarm", 12)
        for m in range(1, 5): t = m/5; q = at(.12*(1-t)+.245*t, a, .02*(1-t)+.075*t+.03*4*t*(1-t)); bead(q, .0062, "Crystal", n=5, k=3)
        drop(at(.16, a, .172), .010, .05, "Crystal"); tube([at(.115, a, .022), at(.245, a, .075)], .0016, "Gold", 5)
    for k in range(6): a = 2*pi*k/6; tube([at(.018, a, .25), at(.06, a, .262), at(.095, a, .243)], .0032, "Gold", 6)
    drop(c+dn*.325, .024, .085, "Crystal", n=8)

def curtain(x, z, sx, y0, y1, tie, wt=.14, wb=.11, along=(0, 0, 1), group="InteriorDeco", eye=None, m="Kinkazan"):
    """ひだを寄せて、房のひもで束ねたカーテン。along は布の幅の向き"""
    al = nz(along); out = nz(np.cross(al, V(0, 1, 0))); out = out if out[0]*sx < 0 else -out; c = V(x, 0, z); nw, nh = 64, 26
    def w(y):
        if y > tie: t = (y-tie)/(y0-tie); return .042+(wt-.042)*t**.65
        t = (tie-y)/(tie-y1); return .042+(wb-.042)*(1-(1-t)**2)
    def pt(s, t):
        y = y0+(y1-y0)*t; W = w(y); a = 2*pi*7*s; d = (.009+.14*W)*(.55+.45*sin(a)); return c+al*((s-.5)*W+.010*W*cos(a))+out*d+V(0, y, 0)
    ref = c+out*3+V(0, (y0+y1)/2, 0); sheet(pt, nw, nh, m, ref, group); sheet(lambda s, t: pt(s, t), nw, nh, m, c-out*3+V(0, (y0+y1)/2, 0), group)
    k = out*(.009+.14*.042)*.6; tube([c+k+al*.033*cos(a)+out*.024*sin(a)+V(0, tie+.006*cos(a), 0) for a in np.linspace(0, 2*pi, 20, endpoint=False)], .0075, "Gold", 8, group, True)
    for s in (-.012, .014): tassel(c+k+out*.028+al*s+V(0, tie-.008, 0), .11+s, "Gold", group, .011)
    tube([c+al*(-wt/2-.01)+out*.008+V(0, y0-.004, 0), c+al*(wt/2+.01)+out*.008+V(0, y0-.004, 0)], .008, "Gold", 8, group)

def valance(path, y, depth, n, group="InteriorDeco", inward=(0, 0, -1), m="Kinkazan"):
    """窓の上の、たるませた飾り布（スワッグ）と金の房。path(t)->(x,z)、depth(t)->たるみ"""
    iw = V(inward); at = lambda t: V(path(t)[0], y, path(t)[1])
    for k in range(n):
        t0, t1 = k/n, (k+1)/n; d = depth((t0+t1)/2)
        def pt(s, v):
            a = at(t0+(t1-t0)*s); sag = d*(.30+.70*(1-(2*s-1)**2)); f = .5+.5*cos(v*pi*2*4); return a-V(0, sag*v, 0)+iw*(.010+.012*f*(1-(2*s-1)**2)*sin(pi*min(1, v*1.1)))
        mid = at((t0+t1)/2)+iw*4-V(0, .1, 0); sheet(pt, 16, 18, m, mid, group); sheet(lambda s, v: pt(s, v), 16, 18, m, at((t0+t1)/2)-iw*4, group)
        for j in range(16): a, b = pt(j/16, 1), pt((j+1)/16, 1); fringe(a+iw*.002, b+iw*.002, .030, group=group, step=.0085)
        tube([pt(j/16, 1)+iw*.003 for j in range(17)], .0035, "Gold", 6, group)
    for k in range(n+1): p = at(k/n)+iw*.026; tassel(p, .075+depth(k/n)*.2, "Gold", group, .010); sakura(p+iw*.006-V(0, .004, 0), iw, (0, 1, 0), .020, "Gold", group)
    tube([at(t)+iw*.012+V(0, .004, 0) for t in np.linspace(0, 1, 40)], .008, "Gold", 8, group)

def ornaments(zf, top):
    """ダッシュの上の置物：招き猫・だるま・行灯・大入りの額、花、お守り"""
    hw, dx = C.hw, C.dx; G.name = "InteriorProps"; eye = V(dx, 2.5, 3.9); R3 = lambda p: (lambda f: (nz(np.cross(f, V(0, 1, 0)))*(1 if nz(np.cross(f, V(0, 1, 0)))[0] > 0 else -1), V(0, 1, 0), f))(nz((eye[0]-p[0], 0, eye[2]-p[2])))
    def neko(p, s):
        p = V(p); r, u, f = R3(p); q = lambda a, b, c=0: p+(r*a+u*b+f*c)*s; S = (r, u, f)
        plate(q(0, .006), .12*s, .10*s, .03*s, .012*s, "Velvet", (r, f, u), .004); cushion(q(0, .070), S, (.105*s, .115*s, .092*s), "White", .85); cushion(q(0, .158, .004), S, (.092*s, .080*s, .080*s), "White", .9)
        for sx in (-1, 1):
            tube([q(sx*.030, .180), q(sx*.036, .206), q(sx*.037, .212)], [.014*s, .006*s, .001*s], "White", 8); tube([q(sx*.030, .184, .006), q(sx*.035, .203, .006)], [.008*s, .002*s], "Red", 6)
            lathe(q(sx*.017, .166, .040), f, [(0, .006*s), (.003*s, .005*s), (.004*s, 0)], "Dash", 10); cushion(q(sx*.028, .020, .040), S, (.034*s, .024*s, .036*s), "White", .9)
        cushion(q(0, .150, .044), S, (.010*s, .007*s, .008*s), "Red", .9); tube([q(.046, .085, .02), q(.062, .13, .025), q(.058, .185, .03)], [.016*s, .015*s, .015*s], "White", 10); cushion(q(.057, .195, .032), S, (.032*s, .032*s, .030*s), "White", .9)
        ringtube(q(0, .122, .002), u, .040*s, .006*s, "Red", 24, 8); bead(q(0, .112, .046), .010*s, "Gold", n=10, k=8); plate(q(-.018, .068, .046), .040*s, .064*s, .019*s, .006*s, "Gold", S, .002)
    def daruma(p, s):
        p = V(p); r, u, f = R3(p); S = (r, u, f); q = lambda a, b, c=0: p+(r*a+u*b+f*c)*s
        lathe(p, u, [(0, 0), (0, .034*s), (.012*s, .050*s), (.040*s, .058*s), (.070*s, .052*s), (.095*s, .036*s), (.108*s, .016*s), (.111*s, 0)], "Red", 28); cushion(q(0, .072, .030), S, (.068*s, .048*s, .046*s), "White", .9)
        for sx in (-1, 1): lathe(q(sx*.014, .076, .051), f, [(0, .008*s), (.002*s, .007*s), (.003*s, 0)], "Dash", 12); tube([q(sx*.006, .090, .048), q(sx*.018, .094, .044), q(sx*.030, .088, .034)], .003*s, "Dash", 6)
        for a in (-1, 0, 1): tube([q(a*.018, .040, .053), q(a*.022, .018, .046)], .0025*s, "Gold", 6)
    y = lambda x: top(x)+.026
    neko((-hw+.16, y(-1), 4.62), 1.05); daruma((-hw+.33, y(-1), 4.60), .95); daruma((-hw+.44, y(-1), 4.63), .62)
    # 行灯：木の枠と屋根、光る紙の絵
    ax, az = -.36, 4.84; r, u, f = R3((ax, 0, az)); S = (r, u, f); b = V(ax, y(ax), az); W = .46
    plate(b+u*.012, W, .10, .008, .012, "Wood", (r, f, u), .003); box(b+u*.085, (W-.03, .115, .06), "Chassis", .003, S); pic(b+u*.085+f*.0315, S, W-.04, .108, "Andon")
    for sx in (-1, 1): box(b+u*.085+r*sx*(W/2-.012), (.016, .135, .075), "Gold", .003, S)
    for h in (.024, .146): box(b+u*h, (W-.01, .010, .078), "Gold", .003, S)
    tube([b+u*.150+r*(-W/2-.01), b+u*.166+r*(-W/4), b+u*.170, b+u*.166+r*(W/4), b+u*.150+r*(W/2+.01)], .010, "Gold", 8, up=(0, 1, 0))
    # 大入りの額（運転席のドア側のすみ）
    p = V(hw-.13, y(1), 4.74); r, u, f = R3(p); S = (r, u, f); c = p+u*.100; plate(c-f*.02, .150, .184, .010, .020, "Gold", S, .004); plate(c, .131, .165, .005, .004, "Velvet", S, .001); pic(c+f*.0052, S, .114, .144, "Frame")
    for a, s1 in ((0, .075), (pi/2, .092), (pi, .075), (1.5*pi, .092)): sakura(c+(r*cos(a)+u*sin(a))*s1+f*.001, f, u, .013, "Gold")
    rose((hw-.055, top(1)+.075, 4.44), .060, 7); rose((hw-.10, top(1)+.055, 4.50), .040, 9)

def omamori(p, m="Red", s=1.):
    G.name = "InteriorProps"; p = V(p); tube([p, p-V(0, .07*s, 0)], .0018, "Gold", 5); c = p-V(0, .115*s, 0); plate(c+V(0, 0, .006), .050*s, .080*s, .010, .012, m, (V(1, 0, 0), V(0, 1, 0), V(0, 0, -1)), .004); box(c+V(0, -.005, -.0068), (.022*s, .045*s, .001), "White", 0); bead(c+V(0, .043*s, 0), .007, "Gold", n=8, k=6); tassel(c-V(0, .040*s, 0), .05*s, "Gold", None, .007)

def walllamp(p, f, H=.26, group="InteriorDeco"):
    """壁の灯り：金の受け皿とクリスタルの筒"""
    p = V(p); f = nz(f); c = p+f*.085; up = V(0, 1, 0); r = nz(np.cross(up, f)); plate(p, .085, H+.08, .04, .012, "Gold", (r, up, f), .004, group); sakura(p+f*.012+up*(H/2+.005), f, up, .028, "Gold", group)
    tube([p+f*.01-up*.02, p+f*.05-up*(H/2+.05), c-up*(H/2+.03)], .009, "Gold", 10, group)
    lathe(c-up*(H/2+.03), up, [(-.03, 0), (-.022, .012), (0, .010), (.010, .040), (.024, .062), (.030, .062), (.030, 0)], "Gold", 28, group); lathe(c-up*H/2, up, [(0, .028), (H*.8, .028), (H*.86, .015), (H*.86, 0)], "BulbWarm", 16, group); ringtube(c+up*H/2, up, .056, .005, "Gold", 32, 8, group)
    for k in range(18): a = 2*pi*k/18; strand(c+up*H/2+(r*cos(a)+f*sin(a))*.056, H-.03, .0066, "Crystal", "CrystalGold", group, 5)

def mirror(p, w=.30):
    G.name = "CabDetails"; p = V(p); tube([p, p-V(0, .06, .02), p-V(0, .095, .035)], .009, "Chrome", 10); c = p-V(0, .11, .045); f = nz((.12, -.05, -1)); r = nz(np.cross(f, V(0, 1, 0))); r = r if r[0] > 0 else -r; u = np.cross(f, r); u = u if u[1] > 0 else -u; S = (r, u, f)
    plate(c-f*.024, w, .085, .03, .024, "Dash", S, .008); plate(c, w-.012, .073, .026, .002, "Chrome", S, .0005); pic(c+f*.0028, S, w-.040, .060, "Mirror")

def doorpanel(sx, x, z0, z1, y0, y1, handle=True, res=8):
    """ドアの内張り：ボタン留め・肘掛け・取っ手・スピーカー・物入れ。x は内側の面"""
    eye = V(0, (y0+y1)/2, (z0+z1)/2); n = V(-sx, 0, 0); H = y1-y0; ya = y0+H*.50; G.name = "InteriorTuft"
    tuft((x, ya+.02, z0), (0, 0, 1), (0, 1, 0), z1-z0, y1-ya-.02, n, .15, .030, "Botan", eye, res=res)
    G.name = "CabDetails"; B = (V(0, 0, 1), V(0, 1, 0), n)
    plate((x, y0+H*.24, (z0+z1)/2), z1-z0-.01, H*.46, .05, .016, "Dash", B, .006); lathe((x-sx*.014, y0+H*.24, z1-.16), n, [(0, .085), (.006, .085), (.010, .078), (.006, .072)], ["Gold", "Chrome", "Chrome"], 36)
    for k, r in enumerate((.066, .052, .038, .024)): ringtube((x-sx*.021, y0+H*.24, z1-.16), n, r, .0028, "Chrome" if k % 2 else "Chassis", 28, 6)
    lathe((x-sx*.016, y0+H*.24, z1-.16), n, [(0, .07), (.001, .07), (.001, 0)], "Chassis", 28); lathe((x-sx*.018, y0+H*.24, z1-.16), n, [(0, .012), (.006, .010), (.009, 0)], "Gold", 14)
    L = (z1-z0)*.55; zc = z0+L/2+.05; box((x-sx*.030, y0+H*.16, zc), (.050, H*.22, L), "Dash", .012); tube([(x-sx*.056, y0+H*.275, zc-L/2+.01), (x-sx*.058, y0+H*.275, zc+L/2-.01)], .004, "Chrome", 6)
    La = (z1-z0)*.62; za = z0+La/2+.02; cushion((x-sx*.050, ya, za), None, (.105, .065, La), "Velvet", .42); tube([(x-sx*.102, ya+.004, z) for z in np.linspace(za-La/2+.03, za+La/2-.03, 10)], .004, "Gold", 6)
    for j in range(3): box((x-sx*.052, ya+.036, za+La*.18+j*.042), (.024, .010, .030), "Chassis", .004)
    if handle: h = V(x-sx*.006, ya+.115, z1-.20); plate(h, .16, .062, .022, .006, "Chrome", B, .003); tube([h+V(-sx*.012, 0, -.055), h+V(-sx*.030, 0, -.035), h+V(-sx*.030, 0, .055)], .008, "Gold", 10)

# ------------------------------------------------------------------ 大型
def big():
    G.parts = {}; G.T = lambda P: P; C.hw, C.dx, C.cx = 1.165, .55, -.115; C.sp, C.ta, C.fu = (.74, 1.77, 4.372), (.36, 1.77, 4.372), (.55, 1.70, 4.372); C.wh = (.55, 1.74, 4.12); C.nav = (.16, 2.185, 4.52); C.kb = (.04, 1.66, 3.98)
    W, WO, ZB, YF, YC = 1.17, 1.22, 3.30, 1.05, 3.0; y0, y1 = 2.08, 2.88; Ws, Wb = (3.47, 3.77), (3.82, 4.78); eye = (.0, 2.2, 3.95)
    fz = lambda y: (5.0+(y-.85)*(.03/1.1) if y <= 1.95 else 5.03-(y-1.95)*(.17/1.1))-.05
    G.name = "Interior"; pl = lambda P, m: put(P, [tuple(range(len(P)))], m, ref=eye)
    for s in (-1, 1):
        x = s*W; q = lambda zy, m="Botan": pl([V(x, y, z) for z, y in zy], m)
        q([(ZB, YF), (fz(YF), YF), (fz(1.95), 1.95), (fz(y0), y0), (ZB, y0)]); q([(ZB, y1), (fz(y1), y1), (fz(YC), YC), (ZB, YC)]); q([(ZB, y0), (Ws[0], y0), (Ws[0], y1), (ZB, y1)]); q([(Ws[1], y0), (Wb[0], y0), (Wb[0], y1), (Ws[1], y1)]); q([(Wb[1], y0), (fz(y0), y0), (fz(y1), y1), (Wb[1], y1)])
        for a, b in (Ws, Wb):         # 窓の奥行きと、丸みのある窓枠
            cz, cy = (a+b)/2, (y0+y1)/2; cr = [(a, y0), (b, y0), (b, y1), (a, y1)]
            for i in range(4): (z2, yy), (z3, y3) = cr[i], cr[(i+1) % 4]; put([V(s*W, yy, z2), V(s*WO, yy, z2), V(s*WO, y3, z3), V(s*W, y3, z3)], [(0, 1, 2, 3)], "Dash", ref=(0, cy, cz))
            O = rrect(b-a+.024, y1-y0+.024, .03, 4); tube([V(s*(W-.004), cy+v, cz+u) for u, v in O], .013, "Dash", 8, closed=True, flat=1); O = rrect(b-a-.002, y1-y0-.002, .02, 4); tube([V(s*(W-.012), cy+v, cz+u) for u, v in O], .0045, "Chrome", 6, closed=True)
        # 前の柱：布張りの太い柱と、つかまる棒
        P = []; ys = np.linspace(1.98, 2.98, 14)
        loft([[V(s*(1.05+.13*sin(t)), y, fz(y)+.02-.085*sin(t)*0-.10*(1-cos(t))) for t in np.linspace(0, pi/2, 8)] for y in ys], "Velvet", eye, "Interior"); tube([V(s*1.052, y, fz(y)-.002) for y in ys], .0055, "Gold", 6)
    pl([(-W, YC, ZB), (W, YC, ZB), (W, YC, fz(YC)), (-W, YC, fz(YC))], "Kinkazan"); pl([(-W, YF, ZB), (W, YF, ZB), (W, YC, ZB), (-W, YC, ZB)], "Botan"); pl([(-W, 2.94, fz(2.94)), (W, 2.94, fz(2.94)), (W, YC, fz(YC)), (-W, YC, fz(YC))], "Kinkazan")
    pl([(-W, YF, ZB), (W, YF, ZB), (W, YF, fz(YF)), (-W, YF, fz(YF))], "FloorMat")
    for x in (-.60, .60): plate((x, YF+.001, 4.12), .72, .50, .05, .012, "FloorMat", (V(1, 0, 0), V(0, 0, 1), V(0, 1, 0)), .004); tube([(x+a, YF+.013, 4.12+b) for a, b in rrect(.70, .48, .05, 4)], .006, "Gold", 6, closed=True)
    zf, top = dash(); wheel(); needles(); seat(.55, 1); seat(-.55, -1); console(); chandelier(); ornaments(zf, top)
    # 天井・背面・側面
    tuft((-W+.06, YC-.004, ZB+.06), (1, 0, 0), (0, 0, 1), 2*W-.12, 4.62-ZB-.06, (0, -1, 0), .26, .045, "Kinkazan", (0, 1.5, 4))
    tuft((-W+.03, YF+.02, ZB+.002), (1, 0, 0), (0, 1, 0), 2*W-.06, YC-YF-.09, (0, 0, 1), .22, .042, "Botan", (0, 2, 5))
    for s in (-1, 1):
        x = s*(W-.002); doorpanel(s, x, 3.50, 4.40, 1.09, 2.045); tuft((x, 1.09, ZB+.03), (0, 0, 1), (0, 1, 0), .16, .955, (-s, 0, 0), .14, .026, "Botan", (0, 1.6, 3.4)); tuft((x, y0-.03, ZB+.03), (0, 0, 1), (0, 1, 0), .125, y1-y0+.04, (-s, 0, 0), .12, .022, "Botan", (0, 2.4, 3.4))
        tube([V(s*(W-.03), YC-.030, z) for z in (ZB+.03, 4.86)], .016, "Gold", 12, "InteriorTuft"); tube([V(s*(W-.028), y, ZB+.028) for y in (YF, YC-.03)], .014, "Gold", 12, "InteriorTuft")
        # 天井のふちの灯り（電球の列）
        for k in range(12): p = V(s*(W-.062), YC-.018, 3.42+k*.115); lathe(p, (0, -1, 0), [(0, .017), (.006, .017), (.010, .012)], "Gold", 12, "InteriorDeco"); bead(p-V(0, .017, 0), .0115, "BulbWarm", "InteriorDeco", n=10, k=6)
        tube([V(s*(W-.045), 2.05, z) for z in np.linspace(3.52, 4.40, 8)], .008, "Gold", 8, "InteriorTuft")
        curtain(s*(W-.040), Wb[1]-.045, s, 2.925, 2.07, 2.36); curtain(s*(W-.040), Wb[0]-.020, s, 2.925, 2.07, 2.36, wt=.12)
        for z in np.arange(ZB+.12, Wb[1]-.12, .026):
            if abs(z-Wb[0]+.02) > .07: strand((s*(W-.030), 2.93, z), .055+.030*abs(cos((z-3.5)*pi/.26)), .0062, "Crystal", "CrystalGold", "InteriorDeco")
        walllamp((s*.90, 2.62, ZB+.045), (0, 0, 1))
        tube([V(s*1.045, 2.30, fz(2.30)-.02), V(s*1.02, 2.32, fz(2.3)-.075), V(s*1.02, 2.62, fz(2.62)-.075), V(s*1.045, 2.64, fz(2.64)-.02)], .011, "Chrome", 12, "CabDetails")
    tube([V(-W+.03, YC-.03, ZB+.028), V(W-.03, YC-.03, ZB+.028)], .016, "Gold", 12, "InteriorTuft")
    # 背面の金の桜の紋
    c = V(0, 2.62, ZB+.050); lathe(c, (0, 0, 1), [(0, .150), (.010, .150), (.016, .142), (.010, .134)], "Gold", 56, "InteriorDeco"); lathe(c, (0, 0, 1), [(.004, .136), (.005, .136), (.005, 0)], "Velvet", 48, "InteriorDeco"); sakura(c+V(0, 0, .006), (0, 0, 1), (0, 1, 0), .118, "Gold", "InteriorDeco", .014)
    for k in range(20): a = 2*pi*k/20; bead(c+V(.142*cos(a), .142*sin(a), .016), .006, "Crystal", "InteriorDeco", n=6, k=4)
    # 前の窓の上：棚（無線機・時計）・飾り布・日よけ・鏡・お守り
    G.name = "InteriorProps"; S = (V(1, 0, 0), nz((0, 1, -.25)), nz((0, -.25, -1)))
    rows = [[V(x, y, z) for z, y in [(4.90, 2.945), (4.70, 2.915), (4.62, 2.912), (4.595, 2.922), (4.590, 2.945), (4.600, 2.999)]] for x in np.linspace(-W+.02, W-.02, 24)]; loft(rows, "Kinkazan", (0, 2.2, 4.0), "InteriorDeco"); tube([V(x, 2.913, 4.605) for x in (-W+.03, W-.03)], .006, "Gold", 8, "InteriorDeco")
    valance(lambda t: (-1.03+2.06*t, 4.835), 2.935, lambda t: .115 if t < .5 else .062, 6)
    for x in (.55, -.55): plate((x, 2.905, 4.70), .50, .15, .02, .014, "Sakura", (V(1, 0, 0), nz((0, .12, 1)), V(0, -1, 0)), .005)
    mirror((-.02, 2.905, 4.78)); omamori((.285, 2.90, 4.60)); omamori((.345, 2.90, 4.62), "PetalLight", .85)
    lathe((0, 2.955, 3.68), (0, -1, 0), [(-.01, .12), (.004, .12), (.012, .112), (.014, .098)], "Gold", 40, "CabDetails"); lathe((0, 2.955, 3.68), (0, -1, 0), [(.008, .100), (.018, .085), (.026, .050), (.029, 0)], "DomeLens", 32, "CabDetails")

# ------------------------------------------------------------------ 4t
def small():
    argv = sys.argv; sys.argv = [argv[0], "--", OUT]; sys.path.insert(0, HERE); import make_truck4t as t4; sys.argv = argv; t4.GROUPS.clear()
    I = "Interior"; t4.conform(t4.prism([(-1.2, .99), (1.2, .99), (1.2, 1.335), (-1.2, 1.335)], "y", -4.6, -2), .037, .050, "wall", I); t4.conform(t4.prism([(-1.2, 2.225), (1.2, 2.225), (1.2, 2.6), (-1.2, 2.6)], "y", -4.6, -2), .037, .050, "ceil", I)
    mid = t4.conform(t4.prism([(-1.2, 1.335), (1.2, 1.335), (1.2, 2.225), (-1.2, 2.225)], "y", -4.6, -2), .037, .050, "velvet", I)
    for c in (t4.prism(t4.shrink(t4.WS, .004), "y", -4.6, -3.30), t4.prism(t4.shrink(t4.SWIN, .004), "x", .7, 1.4), t4.prism(t4.shrink(t4.SWIN, .004), "x", -.7, -1.4), t4.prism(t4.rrect(0, 1.80, 1.1, .42, .05), "y", -2.6, -1.9)): t4.boolean(mid, c); t4.kill(c)
    G.parts = {}; G.T = lambda P: P; G.name = "Interior"
    for o in t4.GROUPS[I]:
        me = o.data; P = np.array([(-v.co.x, v.co.z, -v.co.y) for v in me.vertices]); m = o.data.materials[0].name.split("_")[1].split(".")[0]
        F = []; 
        for p in me.polygons: F.append(tuple(p.vertices))      # 鏡写しの座標なので、書き出すときの向きは同じ
        put(P, [f[::-1] for f in F], m)
    eye = V(0, 1.7, 3.0); put([(-1.05, .996, 2.24), (1.05, .996, 2.24), (1.05, .996, 3.95), (-1.05, .996, 3.95)], [(0, 1, 2, 3)], "FloorMat", ref=eye); k = .8
    C.hw, C.dx, C.cx = 1.205, .625, -.03; C.sp, C.ta, C.fu = (.815, 1.77, 4.372), (.435, 1.77, 4.372), (.625, 1.70, 4.372); C.wh = (.625, 1.74, 4.12); C.nav = (.25, 2.175, 4.52); C.kb = (.04, 1.66, 3.98)
    G.T = lambda P: np.stack([P[:, 0]*k, 1.53+(P[:, 1]-2.03)*k, 3.885+(P[:, 2]-4.99)*k], 1); zf, top = dash(); wheel(); needles(); ornaments(zf, top)
    G.T = lambda P: np.stack([P[:, 0]*.8, np.maximum(.997, 1.20+(P[:, 1]-1.60)*.74), 2.300+(P[:, 2]-3.30)*.8], 1); seat(.625, 1); seat(-.625, -1)
    G.T = lambda P: np.stack([P[:, 0]*k, np.maximum(.997, 1.18+(P[:, 1]-1.40)*k), 3.885+(P[:, 2]-4.99)*k], 1); console()
    G.T = lambda P: (P-V(-.05, 3.0, 4.25))*.62+V(-.10, 2.408, 3.10); chandelier(); G.T = lambda P: P
    tuft((-.70, 2.413, 2.62), (1, 0, 0), (0, 0, 1), 1.40, .62, (0, -1, 0), .20, .026, "Kinkazan", (0, 1, 3)); tuft((-.90, 1.02, 2.300), (1, 0, 0), (0, 1, 0), 1.80, .54, (0, 0, 1), .18, .030, "Botan", (0, 1.5, 4))
    for s in (-1, 1):
        box((s*1.008, 1.01, 2.90), (.03, .05, 1.30), 'Dash', .006, group='CabDetails'); doorpanel(s, s*1.012, 2.46, 3.36, 1.02, 1.325, False); curtain(s*.965, 2.50, s, 2.165, 1.37, 1.60, wt=.11, wb=.09); curtain(s*.950, 3.33, s, 2.165, 1.40, 1.62, wt=.10, wb=.08); walllamp((s*.74, 1.90, 2.315), (0, 0, 1), .20)
        for z in np.arange(2.60, 3.25, .024): strand((s*.945, 2.155, z), .040+.022*abs(cos((z-2.6)*pi/.22)), .0052, "Crystal", "CrystalGold", "InteriorDeco")
        tube([V(s*.948, 2.158, z) for z in (2.44, 3.36)], .007, "Gold", 8, "InteriorDeco")
    zw = lambda x: -(float(t4.YF(2.19))+.055*(x/1.0)**2)-.075-(.05*max(0, abs(x)-.6)/.25)
    valance(lambda t: (-.80+1.60*t, zw(-.80+1.60*t)), 2.205, lambda t: .080 if t < .5 else .042, 5); mirror((-.05, 2.20, zw(0)-.03), .24); omamori((.22, 2.20, zw(.2)-.06), "Red", .8)
    lathe((0, 2.395, 2.72), (0, -1, 0), [(-.02, .09), (.004, .09), (.010, .084), (.012, .074)], "Gold", 36, "CabDetails"); lathe((0, 2.395, 2.72), (0, -1, 0), [(.006, .076), (.014, .060), (.022, 0)], "DomeLens", 28, "CabDetails")

# ------------------------------------------------------------------ 書き出し
def finish(fn):
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; root = bpy.data.objects.new("InteriorModel", None); sc.collection.objects.link(root); tot = 0
    for name, g in G.parts.items():
        P = np.concatenate(g["P"]); B = np.stack([-P[:, 0], -P[:, 2], P[:, 1]], 1); names = sorted(set(g["M"])); me = bpy.data.meshes.new(name)
        # Unity（左手系）→ Blender（右手系）は鏡写し。面の並びを逆にして表を保つ
        me.from_pydata(B.tolist(), [], [f[::-1] for f in g["F"]]); l = me.uv_layers.new(name="UVMap"); uv = [c for q in g["UV"] for c in q[::-1]]; l.data.foreach_set("uv", np.array(uv, "f").ravel())
        for n in names: me.materials.append(bpy.data.materials.get("DT_"+n) or bpy.data.materials.new("DT_"+n))
        ix = {n: i for i, n in enumerate(names)}; me.polygons.foreach_set("material_index", np.array([ix[m] for m in g["M"]], np.int32)); me.polygons.foreach_set("use_smooth", [True]*len(me.polygons)); me.update()
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges); bm.to_mesh(me); bm.free(); me.set_sharp_from_angle(angle=math.radians(42))
        o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); o.parent = root; md = o.modifiers.new("Tri", "TRIANGULATE"); md.keep_custom_normals = True; bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.modifier_apply(modifier="Tri"); t = len(o.data.polygons); tot += t; print(f"{name:14s} {t}")
    print("合計", tot); bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, fn), use_selection=True, object_types={"EMPTY", "MESH"}, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
if __name__ == "__main__":
    w = A[1] if len(A) > 1 else "all"
    if w in ("all", "big"): big(); finish("CabInterior.fbx")
    if w in ("all", "4t"): small(); finish("CabInterior_4t.fbx")
