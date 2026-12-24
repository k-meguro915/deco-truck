"""
『デコトラ・レジェンド』4t デコトラ（Blender 5.2 以降）。キャブから新しく作ったモデル。
座標は Blender の向き（-Y が前、Z が上、X が左右、m）。原点は接地面の中心。
全長 約8.4m・荷台の幅2.24m・後ろ1軸（ダブルタイヤ）・右ハンドル。材質の名前は大型と同じ DT_〜。
Unity の x は Blender の -x（右ハンドルの運転席は Blender の -x 側）。
ハンドル・シート・シャンデリア・シフトノブ・針は、大型のモデル（DekotoraTruck.fbx）から借りて縮める。
使い方: python3 make_truck4t.py -- 出力フォルダ DekotoraTruck.fbx の場所
      （出力フォルダに DekotoraTruck_4t.fbx と truck4t.blend ができる。要 bpy・numpy・scipy）
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix
import numpy as np
from scipy.interpolate import PchipInterpolator as PI

OUT = os.path.abspath(sys.argv[sys.argv.index("--")+1]) if "--" in sys.argv else os.getcwd()
_a = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
BIG = os.path.abspath(_a[1]) if len(_a) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "DekotoraLegend", "Resources", "DekotoraTruck.fbx")
TEX = os.path.dirname(BIG)
bpy.ops.wm.read_factory_settings(use_empty=True)
SC = bpy.context.scene
GROUPS = {}

# ------------------------------------------------------------------ 材質
def mat(name, c, metal=0., rough=.5, emi=0., tex=None, coat=0., alpha=1.):
    m = bpy.data.materials.new(name); m.use_nodes = True; m.diffuse_color = (*c, 1)
    nt = m.node_tree; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough; b.inputs["Coat Weight"].default_value = coat
    b.inputs["Coat Roughness"].default_value = .04
    if emi: b.inputs["Emission Color"].default_value = (*c, 1); b.inputs["Emission Strength"].default_value = emi
    if alpha < 1: b.inputs["Transmission Weight"].default_value = 1 - alpha
    if tex and os.path.exists(os.path.join(TEX, tex)):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(TEX, tex))
        nt.links.new(t.outputs[0], b.inputs["Base Color"])
        if emi: nt.links.new(t.outputs[0], b.inputs["Emission Color"])
    return m
M = dict(
    paint=mat("DT_CabPaint", (.012, .05, .30), .35, .28, coat=1.), chassis=mat("DT_Chassis", (.025, .025, .03), .3, .55),
    chrome=mat("DT_Chrome", (.86, .87, .89), 1., .07), alu=mat("DT_Aluminum", (.5, .52, .55), 1., .32),
    cargo=mat("DT_Cargo", (.72, .74, .77), .2, .35, coat=.3), glass=mat("DT_GlassCab", (.86, .94, .94), 0., .01, alpha=.02),
    wall=mat("DT_Botan", (.35, .03, .05), 0., .5, 0, "Botan.png"), ceil=mat("DT_Kinkazan", (.5, .04, .08), .2, .45, 0, "Kinkazan.png"), leopard=mat("DT_Leopard", (.5, .3, .1), 0., .6, 0, "Leopard.png"),
    sakura=mat("DT_Sakura", (.8, .4, .5), 0., .6, 0, "Sakura.png"), floor=mat("DT_FloorMat", (.1, .02, .02), 0., .9, 0, "FloorMat.png"), velvet=mat("DT_Velvet", (.35, .02, .03), 0., .7),
    g_speed=mat("DT_GaugeSpeed", (1, 1, 1), 0., .4, .8, "GaugeSpeed.png"), g_tach=mat("DT_GaugeTach", (1, 1, 1), 0., .4, .8, "GaugeTach.png"), g_fuel=mat("DT_GaugeFuel", (1, 1, 1), 0., .4, .8, "GaugeFuel.png"),
    crystal=mat("DT_CrystalGold", (1., .8, .45), 0., .05, .6), marble=mat("DT_Marble", (.2, .12, .08), 0., .1), dome=mat("DT_DomeLens", (1., .9, .75), 0., .3, 1.2), yellow=mat("DT_Yellow", (.9, .5, .05), 0., .35),
    rubber=mat("DT_Rubber", (.015, .015, .016), 0., .7), tire=mat("DT_Tire", (.018, .018, .019), 0., .85),
    head=mat("DT_HeadLight", (1., .90, .70), 0., .2, 2.2), lens=mat("DT_Lens", (.95, .97, 1.), 0., .02, alpha=.05),
    amber=mat("DT_BulbAmber", (1., .36, .02), 0., .3, 1.7), red=mat("DT_BulbRed", (1., .03, .015), 0., .3, 1.7),
    blue=mat("DT_BulbBlue", (.05, .22, 1.), 0., .3, 1.9), tail=mat("DT_TailLight", (.8, .02, .015), 0., .2, 1.6),
    side=mat("DT_SidePaint", (.012, .05, .30), .35, .28, coat=1.), gold=mat("DT_Gold", (1., .70, .28), 1., .18),
    seat=mat("DT_Leather", (.33, .02, .03), 0., .45), dash=mat("DT_Dash", (.03, .03, .035), 0., .6),
    mural=mat("DT_Mural", (.9, .9, .9), 0., .4, .12, "DekotoraMural.png"),
    mural_rear=mat("DT_MuralRear", (.9, .9, .9), 0., .4, .12, "DekotoraMuralRear.png"),
    andon=mat("DT_Andon", (1., .9, .8), 0., .4, 1.6, "DekotoraAndon.png"),
)

# ------------------------------------------------------------------ 道具
def obj(name, verts, faces, m, group=None, smooth=35, uv=None, bevel=0, seg=2):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in verts], [], faces); me.update()
    o = bpy.data.objects.new(name, me); SC.collection.objects.link(o)
    if m: me.materials.append(M[m])
    if uv:
        l = me.uv_layers.new(name="UVMap")
        for p in me.polygons:
            for k, li in enumerate(p.loop_indices): l.data[li].uv = uv[p.index][k]
        o["uv"] = 1
    else: fix(o)
    if bevel: mod(o, "BEVEL", width=bevel, segments=seg, limit_method="ANGLE", angle_limit=math.radians(40), harden_normals=False)
    if smooth: shade(o, smooth)
    if group: GROUPS.setdefault(group, []).append(o)
    return o
def fix(o):
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if all(len(e.link_faces) == 2 for e in bm.edges) and bm.calc_volume(signed=True) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(o.data); bm.free()
def shade(o, deg): o.data.polygons.foreach_set("use_smooth", [True]*len(o.data.polygons)); o.data.set_sharp_from_angle(angle=math.radians(deg))
def mod(o, t, **k):
    md = o.modifiers.new(t, t)
    for a, v in k.items(): setattr(md, a, v)
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), depsgraph=dg)
    o.modifiers.clear(); old = o.data; o.data = me; bpy.data.meshes.remove(old); return o
def boolean(o, c, op="DIFFERENCE"): return mod(o, "BOOLEAN", object=c, operation=op, solver="MANIFOLD")
def dup(o):
    n = bpy.data.objects.new(o.name, o.data.copy()); SC.collection.objects.link(n); return n
def kill(*os_):
    for o in os_: bpy.data.objects.remove(o, do_unlink=True)

def box(c, s, m, g, bevel=.006, rot=None, seg=2):
    x, y, z = (v/2 for v in s); vs = [Vector((a*x, b*y, d*z)) for a in (-1, 1) for b in (-1, 1) for d in (-1, 1)]
    if rot: R = Matrix.Rotation(rot[1], 3, rot[0]); vs = [R @ v for v in vs]
    vs = [v+Vector(c) for v in vs]
    return obj("box", vs, [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)], m, g, bevel=min(bevel, min(s)*.45), seg=seg)
def prism(poly, axis, a, b, m=None, g=None, bevel=0, smooth=35):
    """poly は axis に垂直な面の点。x軸→(y,z)、y軸→(x,z)、z軸→(x,y)"""
    f = {"x": lambda t, p: (t, *p), "y": lambda t, p: (p[0], t, p[1]), "z": lambda t, p: (*p, t)}[axis]
    n = len(poly); vs = [f(a, p) for p in poly]+[f(b, p) for p in poly]
    fs = [tuple(range(n)), tuple(range(2*n-1, n-1, -1))]+[(i, (i+1) % n, n+(i+1) % n, n+i) for i in range(n)]
    return obj("prism", vs, fs, m, g, bevel=bevel, smooth=smooth)
def rpoly(pts, r, n=6):
    """角を丸めた多角形"""
    out = []; N = len(pts); rs = r if isinstance(r, (list, tuple)) else [r]*N
    for i in range(N):
        p, a, b = Vector(pts[i]), Vector(pts[i-1]), Vector(pts[(i+1) % N]); u, v = (a-p).normalized(), (b-p).normalized()
        ang = u.angle(v); d = min(rs[i]/math.tan(ang/2), (a-p).length*.48, (b-p).length*.48)
        if rs[i] == 0 or ang > 3.1: out.append(tuple(p)); continue
        s, e = p+u*d, p+v*d
        for k in range(n+1):
            t = k/n; out.append(tuple(s*(1-t)**2+p*2*t*(1-t)+e*t*t))
    return out
def rrect(cx, cy, w, h, r, n=6): return rpoly([(cx-w/2, cy-h/2), (cx+w/2, cy-h/2), (cx+w/2, cy+h/2), (cx-w/2, cy+h/2)], r, n)
def shrink(poly, d):
    n = len(poly); A = sum(poly[i][0]*poly[(i+1) % n][1]-poly[(i+1) % n][0]*poly[i][1] for i in range(n)); s = 1 if A > 0 else -1; out = []
    for i in range(n):
        p, a, b = Vector(poly[i]), Vector(poly[i-1]), Vector(poly[(i+1) % n]); e1, e2 = (p-a).normalized(), (b-p).normalized()
        n1, n2 = Vector((-e1.y, e1.x))*s, Vector((-e2.y, e2.x))*s; k = n1+n2; k = k/max(k.length_squared/2, .3); out.append(tuple(p+k*d))
    return out
def frame(o, d):
    t = (abs(Vector(d).normalized().z) > .95) and Vector((0, 1, 0)) or Vector((0, 0, 1)); w = Vector(d).normalized(); u = t.cross(w).normalized(); return Vector(o), u, w.cross(u), w
def lathe(prof, o, d, m, g, n=32, smooth=40):
    """prof=[(半径, 軸の位置)]。閉じた断面にしたいときは最初と最後の半径を0に"""
    O, u, v, w = frame(o, d); vs = []; fs = []; rows = []
    for r, h in prof:
        if r < 1e-6: rows.append([len(vs)]*n); vs.append(O+w*h)
        else:
            rows.append(list(range(len(vs), len(vs)+n))); vs += [O+w*h+(u*math.cos(2*math.pi*k/n)+v*math.sin(2*math.pi*k/n))*r for k in range(n)]
    for a, b in zip(rows, rows[1:]):
        for k in range(n):
            q = [a[k], a[(k+1) % n], b[(k+1) % n], b[k]]; f = []
            [f.append(i) for i in q if i not in f]
            if len(f) > 2: fs.append(tuple(f))
    return obj("lathe", vs, fs, m, g, smooth=smooth)
def cyl(a, b, r, m, g, n=16, r2=None):
    a, b = Vector(a), Vector(b); L = (b-a).length; r2 = r if r2 is None else r2; e = min(.004, r*.3)
    return lathe([(0, 0), (r-e, 0), (r, e), (r2, L-e), (r2-e, L), (0, L)], a, b-a, m, g, n)
def tube(pts, r, m, g, n=12, closed=False, fillet=.05):
    P = [Vector(p) for p in pts]
    if fillet and len(P) > 2:
        Q = [P[0]]
        for i in range(1, len(P)-1):
            u, v = P[i-1]-P[i], P[i+1]-P[i]; d = min(fillet, u.length*.48, v.length*.48); s, e = P[i]+u.normalized()*d, P[i]+v.normalized()*d
            Q += [s*(1-t)**2+P[i]*2*t*(1-t)+e*t*t for t in (0, .25, .5, .75, 1)]
        P = Q+[P[-1]]
    vs = []; fs = []; u = None
    for i, p in enumerate(P):
        t = (P[min(i+1, len(P)-1)]-P[max(i-1, 0)]).normalized()
        if u is None: _, u, _, _ = frame(p, t)
        u = (u-t*u.dot(t)).normalized(); v = t.cross(u); vs += [p+(u*math.cos(2*math.pi*k/n)+v*math.sin(2*math.pi*k/n))*r for k in range(n)]
    for i in range(len(P)-1): fs += [(i*n+k, i*n+(k+1) % n, (i+1)*n+(k+1) % n, (i+1)*n+k) for k in range(n)]
    fs += [tuple(range(n)), tuple(range(len(vs)-n, len(vs)))]
    return obj("tube", vs, fs, m, g, smooth=50)
def sweep(path, sec, m, g, smooth=35, bevel=0):
    """path=[(x,y)]、sec=[(外向き, z)] の断面を平面の道に沿って伸ばす"""
    P = [Vector(p) for p in path]; n = len(sec); vs = []; fs = []
    for i, p in enumerate(P):
        e1 = (p-P[i-1]).normalized() if i else (P[1]-p).normalized(); e2 = (P[i+1]-p).normalized() if i < len(P)-1 else e1
        nn = Vector((e1.y, -e1.x))+Vector((e2.y, -e2.x)); nn = nn/(nn.length_squared/2)
        vs += [(p.x+nn.x*o, p.y+nn.y*o, z) for o, z in sec]
    for i in range(len(P)-1): fs += [(i*n+k, i*n+(k+1) % n, (i+1)*n+(k+1) % n, (i+1)*n+k) for k in range(n)]
    fs += [tuple(range(n)), tuple(range(len(vs)-n, len(vs)))]
    return obj("sweep", vs, fs, m, g, smooth=smooth, bevel=bevel)
def bulb(p, d, col, r=.028, g="Part_Lights"):
    lathe([(r*1.28, -.004), (r*1.28, r*.35), (r*1.0, r*.55)], p, d, "chrome", g, 14)
    o = lathe([(r, r*.3), (r, r*.8), (r*.86, r*1.25), (r*.5, r*1.6), (0, r*1.72)], p, d, col, g, 12)
    x, y, z = -p[0], p[2], -p[1]; bulb.n += 1       # Unity の向き。DecoLightShow.BulbData と同じ決め方
    v = math.sin(x*12.9898+y*78.233+z*37.719)*43758.5453; o["bulb"] = (5.3-z+abs(x)*.8, v-math.floor(v)+2*(bulb.n & 1))
bulb.n = 0
def bulbs(a, b, n, d, cols=("amber",), r=.028, g="Part_Lights"):
    a, b = Vector(a), Vector(b)
    for i in range(n): bulb(a.lerp(b, i/max(n-1, 1)), d, cols[i % len(cols)], r, g)
def quad(p, m, g, uv=((0, 0), (1, 0), (1, 1), (0, 1))): return obj("quad", p, [(0, 1, 2, 3)], m, g, smooth=0, uv=[uv])

# ------------------------------------------------------------------ キャブの外形
Z0, ZT = .62, 2.47
YF = PI([.55, .80, 1.05, 1.35, 1.50, 1.75, 2.10, 2.25, 2.35, 2.42, 2.47], [-3.93, -3.965, -3.985, -3.975, -3.945, -3.86, -3.71, -3.61, -3.46, -3.25, -2.95])
WW = PI([.55, .80, 1.05, 1.40, 1.75, 2.10, 2.25, 2.35, 2.42, 2.47], [1.045, 1.06, 1.068, 1.068, 1.045, 1.005, .965, .90, .78, .50])
YB = PI([.55, 2.1, 2.25, 2.35, 2.42, 2.47], [-2.24, -2.24, -2.25, -2.28, -2.36, -2.55])
RC = PI([.55, 1.4, 2.1, 2.35, 2.47], [.26, .28, .30, .30, .22])
def cab_section(z, off=0.):
    w, f, b, r = float(WW(z)), float(YF(z)), float(YB(z)), float(RC(z)); rb = .07; w -= off; f += off; b -= off; r = max(r-off, .04); rb = max(rb-off, .02); h = []
    bow = .055
    nx, nc, ns = 14, 12, 22
    for i in range(nx): h.append((w-r)*i/nx and ((w-r)*i/nx, f) or (0., f))
    for i in range(nc): t = i/nc*math.pi/2; h.append((w-r+r*math.sin(t), f+r-r*math.cos(t)))
    ys, ye = f+r, b-rb
    for i in range(ns): h.append((w, ys+(ye-ys)*i/ns))
    for i in range(5): t = i/5*math.pi/2; h.append((w-rb+rb*math.cos(t), ye+rb*math.sin(t)))
    for i in range(7): h.append(((w-rb)*(1-i/6), b))
    h = [(x, y+bow*(x/w)**2*max(0, min(1, (b-y)/(b-f)))) for x, y in h]
    return h+[(-x, y) for x, y in h[-2:0:-1]]
def cab_solid(off=0., z0=Z0):
    zs = np.unique(np.r_[np.linspace(z0, 2.10, 40), np.linspace(2.10, 2.36, 14), np.linspace(2.36, ZT, 12)]); vs = []; fs = []
    for z in zs: s = cab_section(z, off); n = len(s); vs += [(x, y, z-(off*max(0, (z-2.1)/(ZT-2.1)))) for x, y in s]
    for i in range(len(zs)-1): fs += [(i*n+k, i*n+(k+1) % n, (i+1)*n+(k+1) % n, (i+1)*n+k) for k in range(n)]
    vs.append((0, -3.0, z0)); c = len(vs)-1; fs += [(c, (k+1) % n, k) for k in range(n)]
    top = (len(zs)-1)*n; cy = (float(YF(ZT))+float(YB(ZT)))/2; vs.append((0, cy, ZT+.012-off)); c = len(vs)-1; fs += [(c, top+k, top+(k+1) % n) for k in range(n)]
    return obj("cab", vs, fs, "paint", None, smooth=40)
_shell = {}
def shell(oo, oi):
    k = (oo, oi)
    if k not in _shell:
        a, b = cab_solid(oo, .60), cab_solid(oi, .56); boolean(a, b); kill(b); _shell[k] = a; a.hide_render = True
    return dup(_shell[k])
def conform(cut, oo, oi, m, g, keep=False):
    """キャブの表面に沿った板（oo〜oi の厚み）を、cut の形で切り出す"""
    s = shell(oo, oi); boolean(s, cut, "INTERSECT"); s.data.materials.clear(); s.data.materials.append(M[m]); shade(s, 32)
    if not keep: kill(cut)
    if g: GROUPS.setdefault(g, []).append(s)
    return s
def ring(poly, d, axis, a, b):
    o = prism(poly, axis, a, b); i = prism(shrink(poly, d), axis, a-.1 if a < b else a+.1, b+.1 if a < b else b-.1); boolean(o, i); kill(i); return o

AX_F, AX_R, RW = -3.02, 1.72, .415
B, AE, CH, LI, SD = "Body", "Part_Aero", "Part_Chrome", "Part_Lights", "Part_Side"

WS = rpoly([(-.955, 1.50), (.955, 1.50), (.86, 2.205), (-.86, 2.205)], .07)
SWIN = rpoly([(-3.60, 1.46), (-3.52, 1.36), (-2.44, 1.36), (-2.44, 2.13), (-3.33, 2.13)], [.02, .08, .06, .06, .07])
arc = [(AX_F+.60*math.cos(t), .415+.60*math.sin(t)) for t in np.linspace(math.radians(33), math.radians(120), 12)]
DOOR = [(-2.375, .74)]+[p for p in arc]+[(-3.655, 1.02)]+[(-3.69, 1.42), (-3.40, 2.205), (-2.375, 2.205)]
DOOR = rpoly(DOOR, [.03]+[0]*len(arc)+[.04, .05, .07, .05])

def build_cab():
    cab = cab_solid(); inner = cab_solid(.035, .98); boolean(cab, inner); kill(inner)
    cuts = [prism(WS, "y", -4.6, -3.30), prism(rrect(0, 1.80, 1.1, .42, .05), "y", -2.5, -1.9)]
    for s in (1, -1): cuts.append(prism(SWIN, "x", s*.80, s*1.4))
    cuts.append(lathe([(0, 0), (.535, 0), (.535, 3), (0, 3)], (-1.5, AX_F, .415), (1, 0, 0), None, None, 56))
    for c in cuts: boolean(cab, c); kill(c)
    # ドアの隙間・前パネルの継ぎ目
    for s in (1, -1):
        r = ring(DOOR, .009, "x", s*.80, s*1.4); gr = conform(r, -.02, .014, "rubber", None); boolean(cab, gr); kill(gr)
    fp = ring(rpoly([(-.80, .93), (.80, .93), (.80, 1.415), (-.80, 1.415)], .05), .009, "y", -4.6, -3.45); gr = conform(fp, -.02, .014, "rubber", None); boolean(cab, gr); kill(gr)
    cab.data.materials.clear(); cab.data.materials.append(M["paint"]); shade(cab, 32); GROUPS.setdefault(B, []).append(cab)
    # ガラスとゴム
    conform(prism(shrink(WS, -.012), "y", -4.6, -3.30), -.012, .018-.0+.0, "glass", B) if False else None
    for poly, ax, a, b in [(WS, "y", -4.6, -3.30), (SWIN, "x", .80, 1.4), (SWIN, "x", -.80, -1.4)]:
        conform(prism(shrink(poly, -.004), ax, a, b), .012, .017, "glass", "CabGlass")
        conform(ring(shrink(poly, -.020), .040, ax, a, b), -.006, .022, "rubber", B)
    conform(prism(rrect(0, 1.80, 1.12, .44, .05), "y", -2.5, -1.9), .012, .017, "glass", "CabGlass")
    for s in (1, -1):
        conform(prism([(-3.235, 1.372), (-3.215, 1.372), (-3.215, 2.118), (-3.235, 2.118)], "x", s*.8, s*1.4), -.003, .022, "rubber", B)
        # ドアの取っ手・雨どい・モール・フェンダーの縁
        conform(prism(rrect(-2.60, 1.24, .20, .085, .03), "x", s*.8, s*1.4), -.003, .010, "rubber", B)
        box((s*1.086, -2.60, 1.245), (.018, .17, .028), "chrome", B, .008, seg=3)
        for y in (-2.68, -2.52): box((s*1.075, y, 1.245), (.03, .02, .022), "chrome", B, .005)
        conform(prism([(-3.70, 1.13), (-2.26, 1.13), (-2.26, 1.17), (-3.70, 1.17)], "x", s*.8, s*1.4), -.012, .004, "chrome", CH)
        ar = [(AX_F+R*math.cos(t), .415+R*math.sin(t)) for R, rng in ((.60, np.linspace(.36, math.pi-.36, 40)), (.525, np.linspace(math.pi-.42, .42, 40))) for t in rng]
        conform(prism(ar, "x", s*.8, s*1.4), -.030, .02, "chrome", CH)
    # 前の飾り板：黒いグリルとメッキの横格子
    G = rpoly([(-.60, .97), (.60, .97), (.64, 1.36), (-.64, 1.36)], .05)
    conform(prism(G, "y", -4.6, -3.45), -.004, .02, "rubber", B)
    conform(ring(shrink(G, -.022), .030, "y", -4.6, -3.45), -.022, .01, "chrome", B)
    for i in range(6):
        z = 1.005+i*.064; w_ = .592+i*.0035; sweep([(x, float(YF(z))+.055*(x/1.06)**2) for x in np.linspace(w_, -w_, 13)][::-1], [(-.012+.040*max(0, math.cos(t)), z+.0165*math.sin(t)) for t in np.linspace(-1.9, 1.9, 9)], "chrome", B, smooth=60)
    for x in (-.3, .3): conform(prism(rrect(x, 1.165, .022, .38, .005, 2), "y", -4.6, -3.45), -.020, .0, "chrome", B)
    # 菱形の紋（どのメーカーでもない印）
    for k, (r, m, o) in enumerate(((.115, "chrome", -.050), (.085, "paint", -.056), (.045, "chrome", -.064))):
        conform(prism([(0, 1.165-r), (r*1.05, 1.165), (0, 1.165+r), (-r*1.05, 1.165)], "y", -4.6, -3.45), o, .0, m, B)
    # 丸目4灯
    for s in (1, -1):
        H = rrect(s*.838, 1.165, .375, .25, .07) ; conform(prism(H, "y", -4.6, -3.40), -.022, .02, "chrome", B); conform(ring(shrink(H, -.012), .022, "y", -4.6, -3.40), -.036, .02, "chrome", B)
        for x, z in ((s*.752, 1.165), (s*.918, 1.165)):
            r = .072; y = -4.022+.055*(x/1.06)**2+(.030 if abs(x) > .9 else 0); d = Vector((s*.10 if abs(x) > .9 else 0, -1, 0))
            lathe([(r*1.22, -.10), (r*1.22, .018), (r*1.16, .030), (r*1.04, .030), (r*1.0, .018), (r*.82, -.030), (r*.45, -.062), (0, -.070)], (x, y, z), d, "chrome", B, 40)
            lathe([(r*.80, -.030), (r*.62, -.012), (r*.35, .002), (0, .006)], (x, y, z), d, "head", B, 20)
        # ウインカー（角）
        conform(prism(rrect(s*.90, 1.415, .22, .055, .015, 3), "y", -4.6, -3.40), -.016, .01, "yellow", B)
        conform(ring(rrect(s*.90, 1.415, .25, .08, .02, 3), .014, "y", -4.6, -3.40), -.022, .01, "chrome", B)
    # ワイパー
    for x0 in (-.55, .22):
        yb = float(YF(1.49))-.03; tube([(x0, yb, 1.475), (x0+.30, float(YF(1.62))-.035, 1.62)], .007, "rubber", B, 6)
        tube([(x0+.04, float(YF(1.55))-.022, 1.55), (x0+.60, float(YF(1.66))-.010, 1.66)], .009, "rubber", B, 6)
    # 飾りなしのときの前バンパーとミラー（飾りを付けると、その中に隠れる）
    P0 = [(-1.05, -3.66), (-1.05, -3.80)]+[(-1.05+.2*(1-math.cos(t)), -3.80-.2*math.sin(t)) for t in np.linspace(.15, math.pi/2, 8)]+[(x, -4.0-.03*(1-(x/.85)**2)) for x in np.linspace(-.76, .76, 13)]
    P0 = P0+[(-x, y) for x, y in P0[:10][::-1]]
    sweep(P0, rpoly([(-.12, .43), (.07, .43), (.09, .47), (.09, .78), (.06, .82), (-.12, .82)], .012, 3), "alu", B); sweep(P0, rrect(.092, .56, .006, .10, .002, 2), "rubber", B)
    for s in (1, -1):
        tube([(s*1.00, -3.52, 2.13), (s*1.31, -3.63, 2.13), (s*1.31, -3.63, 1.43), (s*1.05, -3.56, 1.43)], .011, "rubber", B, 8, fillet=.06); box((s*1.34, -3.625, 1.84), (.17, .06, .38), "rubber", B, .02, seg=3)

def borrow(name, group, sc, src, dst):
    """大型のモデルの部品を、src（大型での位置・Unity の向き）を中心に縮めて dst に置く"""
    o = BIGO[name]; me = o.data.copy(); me.transform(o.matrix_world); b = lambda p: Vector((-p[0], -p[2], p[1])); S = Matrix.Diagonal((sc[0], sc[2], sc[1], 1))
    me.transform(Matrix.Translation(b(dst)) @ S @ Matrix.Translation(-b(src))); n = bpy.data.objects.new(name, me); SC.collection.objects.link(n); n["uv"] = 1
    for l in list(me.uv_layers)[1:]: me.uv_layers.remove(l)
    GROUPS.setdefault(group, []).append(n); return n
BIGO = {}
def build_interior():
    before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=BIG); new = [o for o in bpy.data.objects if o not in before]
    BIGO.update({o.name.split(".")[0]: o for o in new})
    I = "Interior"
    # 内張り：下（ドア・前・後ろ）、窓のまわり、天井
    conform(prism([(-1.2, .99), (1.2, .99), (1.2, 1.335), (-1.2, 1.335)], "y", -4.6, -2), .037, .050, "wall", I)
    conform(prism([(-1.2, 2.225), (1.2, 2.225), (1.2, 2.6), (-1.2, 2.6)], "y", -4.6, -2), .037, .050, "ceil", I)
    mid = conform(prism([(-1.2, 1.335), (1.2, 1.335), (1.2, 2.225), (-1.2, 2.225)], "y", -4.6, -2), .037, .050, "velvet", I)
    for c in (prism(shrink(WS, .004), "y", -4.6, -3.30), prism(shrink(SWIN, .004), "x", .7, 1.4), prism(shrink(SWIN, .004), "x", -.7, -1.4), prism(rrect(0, 1.80, 1.1, .42, .05), "y", -2.6, -1.9)): boolean(mid, c); kill(c)
    shade(mid, 32); box((0, -3.05, .992), (1.98, 1.50, .012), "floor", I, .002)
    clip = lambda o: (lambda c: (boolean(o, c, "INTERSECT"), kill(c), shade(o, 32)))(cab_solid(.052, .98))
    # ダッシュ：台・上の布・計器のひさし・パネル
    D = "DashBody"
    d = prism(rpoly([(-3.56, 1.10), (-3.56, 1.505), (-3.62, 1.52), (-3.92, 1.475), (-3.92, 1.0), (-3.66, 1.0)], [.02, .02, .02, 0, 0, .05]), "x", -1.02, 1.02, "dash", D); clip(d)
    t = prism([(-3.572, 1.512), (-3.620, 1.528), (-3.92, 1.483), (-3.92, 1.470), (-3.62, 1.512), (-3.572, 1.500)], "x", -1.02, 1.02, "leopard", D); clip(t)
    for x0, x1 in ((-.18, .96),): box(((x0+x1)/2, -3.556, 1.33), (x1-x0, .016, .24), "sakura", D, .006); box(((x0+x1)/2, -3.549, 1.33), (x1-x0-.05, .012, .035), "chrome", D, .004)
    hood = rpoly([(-.80, 1.31), (-.20, 1.31), (-.20, 1.575), (-.80, 1.575)], .06); prism(hood, "y", -3.62, -3.535, "dash", D, .006)
    rim = prism(shrink(hood, -.012), "y", -3.56, -3.500, "velvet", D); inn = prism(shrink(hood, .008), "y", -3.60, -3.45); boolean(rim, inn); kill(inn); shade(rim, 32)
    for x, z, r_, m in ((-.63, 1.455, .092, "g_speed"), (-.37, 1.455, .092, "g_tach"), (-.50, 1.372, .046, "g_fuel")):
        n = 40; y = -3.531+(.004 if m == "g_fuel" else 0); P = [(math.cos(2*math.pi*k/n), math.sin(2*math.pi*k/n)) for k in range(n)]
        obj("gauge", [(x-r_*a, y, z+r_*b) for a, b in P], [tuple(range(n))], m, D, smooth=0, uv=[[(.5+.5*a, .5+.5*b) for a, b in P]])
        lathe([(r_*1.10, -.004), (r_*1.10, .008), (r_*1.02, .012), (r_*.985, .002)], (x, y, z), (0, 1, 0), "chrome", D, 40)
    for i, x in enumerate((.08, .19, .30, .41)): lathe([(0, 0), (.026, 0), (.026, .012), (.018, .022), (0, .024)], (x, -3.545, 1.42), (0, 1, 0), ("chrome", "gold")[i % 2], D, 20)
    box((.62, -3.545, 1.42), (.26, .02, .10), "chrome", D, .008); box((.62, -3.534, 1.42), (.235, .008, .075), "rubber", D, .003)
    # 真ん中の台とシフト
    box((0, -3.12, 1.09), (.36, .80, .20), "marble", I, .03, seg=3); box((0, -3.12, 1.195), (.37, .81, .018), "gold", I, .006)
    cyl((-.10, -3.22, 1.19), (-.10, -3.20, 1.36), .010, "chrome", "ShiftKnob"); borrow("ShiftKnob", "ShiftKnob", (.8, .8, .8), (.04, 1.83, 3.98), (.10, 1.42, 3.20))
    # ドアの肘掛け・取っ手・室内灯・飾り房
    for s in (1, -1):
        box((s*.965, -3.0, 1.24), (.09, .62, .055), "velvet", I, .02, seg=3); box((s*.985, -2.98, 1.30), (.02, .16, .02), "chrome", I, .006)
        P = [(s*(.960-.010*math.cos(k*math.pi)), -2.36-.0125*k, 0) for k in range(17)]
        vs = [(x-s*(.04 if z > 2 else (.0 if z > 1.6 else .02)), y if z != 1.62 else -2.40-(y+2.36)*-.35, z) for z in (2.15, 1.62, 1.38) for x, y, _ in P]
        o = obj("curtain", vs, [(a*17+k, a*17+k+1, a*17+18+k, a*17+17+k) for a in (0, 1) for k in range(16)], "velvet", "InteriorDeco", smooth=60); mod(o, "SOLIDIFY", thickness=.006); shade(o, 60)
    lathe([(0, 0), (.09, 0), (.09, .02), (.07, .03), (0, .032)], (0, -2.95, 2.405), (0, 0, -1), "dome", I, 28); lathe([(.09, 0), (.105, 0), (.105, .018), (.09, .022)], (0, -2.95, 2.405), (0, 0, -1), "gold", I, 28)
    for i in range(31):
        x = -.80+1.60*i/30; y = float(YF(2.19))+.055*(x/1.0)**2+.075+(.03 if abs(x) > .7 else 0)
        lathe([(0, 0), (.005, .004), (.005, .018), (.013, .030), (.010, .046), (0, .060)], (x, y, 2.205), (0, 0, -1), "crystal", "InteriorDeco", 8)
    tube([(x, float(YF(2.19))+.055*x*x+.075+(.03 if abs(x) > .7 else 0), 2.207) for x in np.linspace(-.82, .82, 15)], .009, "gold", "InteriorDeco", 8, fillet=0)
    # 大型から借りる部品
    borrow("InteriorSeats", "InteriorSeats", (.90, .78, .78), (0, 1.19, 3.63), (0, 1.02, 2.58))
    borrow("SteeringWheel", "SteeringWheel", (.78,)*3, (.55, 1.74, 4.12), (.50, 1.395, 3.30))
    cyl((-.50, -3.30, 1.395), (-.50, -3.62, 1.13), .022, "rubber", D)
    borrow("NeedleSpeed", "NeedleSpeed", (.85,)*3, (.74, 1.77, 4.372), (.63, 1.455, 3.522)); borrow("NeedleTach", "NeedleTach", (.85,)*3, (.36, 1.77, 4.372), (.37, 1.455, 3.522)); borrow("NeedleFuel", "NeedleFuel", (.85,)*3, (.55, 1.70, 4.372), (.50, 1.372, 3.518))
    borrow("Chandelier", "Chandelier", (.62,)*3, (-.05, 3.0, 4.25), (-.10, 2.352, 3.16))
    for o in new:
        if o.name in bpy.data.objects: bpy.data.objects.remove(o, do_unlink=True)

def build_chassis():
    for s in (1, -1):
        prism([(s*.36, .62), (s*.43, .62), (s*.43, .84), (s*.36, .84)], "y", -3.75, 3.90, "chassis", B, .008)
    for y in (-3.6, -2.0, -.9, .2, 1.1, 2.4, 3.85): box((0, y, .73), (.74, .09, .16), "chassis", B)
    # エンジン・変速機・シャフト・デフ
    box((0, -2.95, .75), (.62, .95, .42), "chassis", B, .05); lathe([(0, 0), (.20, 0), (.21, .15), (.13, .55), (.10, .7), (0, .7)], (0, -2.45, .66), (0, 1, -.05), "alu", B, 20)
    cyl((0, -1.75, .62), (0, AX_R-.3, .46), .045, "chassis", B); lathe([(0, -.33), (.06, -.30), (.17, -.12), (.20, .0), (.16, .13), (0, .19)], (0, AX_R, .43), (0, 1, 0), "chassis", B, 24)
    cyl((-.95, AX_R, .415), (.95, AX_R, .415), .075, "chassis", B); cyl((-.85, AX_F, .39), (.85, AX_F, .39), .05, "chassis", B)
    for s in (1, -1):
        for y0, L in ((AX_F, .62), (AX_R, .68)):
            for k in range(5):
                l = L*(1-k*.17); tube([(s*.50, y0+t*l, .50-k*.016+.13*(t*l/L)**2) for t in np.linspace(-1, 1, 9)], .011, "chassis", B, 6, fillet=0)
            cyl((s*.52, y0+.1, .45), (s*.48, y0+.25, .80), .032, "alu", B)
        for y in (AX_R-.7, AX_R+.7): box((s*.48, y, .68), (.09, .10, .20), "chassis", B)
        # 荷台の下の横木
    for y in np.arange(-1.95, 3.9, .42): box((0, y, .965), (2.10, .05, .09), "chassis", B, .004)
    for s in (1, -1): box((s*.395, .95, .88), (.075, 5.9, .08), "chassis", B)
    # 燃料タンク（右）・電池箱（左）・エアタンク
    prism(rrect(.80, .615, .46, .42, .10, 6), "y", -1.55, -.50, "alu", B, .01)
    for y in (-1.33, -.72): prism(shrink(rrect(.80, .615, .47, .43, .10, 6), -.004), "y", y-.025, y+.025, "chrome", B)
    cyl((1.0, -.86, .74), (1.075, -.86, .775), .045, "chrome", B, 20)
    box((-.80, -1.25, .62), (.44, .55, .40), "chassis", B, .015); box((-.80, -1.25, .80), (.46, .57, .06), "alu", B, .012)
    for y in (-.75, -.45): lathe([(0, 0), (.08, .015), (.115, .05), (.115, .55), (.08, .585), (0, .6)], (-1.02, y, .60), (1, 0, 0), "alu", B, 24)
    # 排気管
    tube([(-.5, -2.3, .55), (-.62, -1.8, .50), (-.62, -.1, .50)], .04, "alu", B, 12, fillet=.15); cyl((-.62, -.1, .50), (-.62, .55, .50), .11, "alu", B, 24)
    tube([(-.62, .5, .50), (-.62, .75, .50), (-1.10, .85, .42)], .04, "chrome", B, 14, fillet=.12)

def wheel(x, y, s, g, rear=False):
    """s=外側の向き"""
    o = (x, y, RW); d = (s, 0, 0); hw = .112; R = RW; r0 = .232
    prof = [(r0, -hw*.80), (r0+.03, -hw*.92), (R-.10, -hw), (R-.045, -hw*.97), (R-.012, -hw*.86)]
    # 縦の溝が4本
    gx = [-.62, -.21, .21, .62]
    for q in gx: prof += [(R-.002, (q-.055)*hw), (R-.013, (q-.040)*hw), (R-.013, (q+.040)*hw), (R-.002, (q+.055)*hw)]
    prof += [(R-.012, hw*.86), (R-.045, hw*.97), (R-.10, hw), (r0+.03, hw*.92), (r0, hw*.80)]
    lathe(prof, o, d, "tire", g, 72)
    # 肩の横溝のブロック
    vs = []; fs = []
    for k in range(48):
        a = 2*math.pi*k/48
        for e in (-1, 1):
            b = [Vector((o[0]+s*e*hw*(.98 if q > 1 else .70), 0, 0)) for q in range(4)]; i0 = len(vs)
            for xx, rr in ((.70, R+.001), (.93, R-.012), (1.02, R-.05), (.70, R-.05)):
                for da in (-.040, .040): vs.append((x+s*e*hw*xx, y+rr*math.cos(a+da), RW+rr*math.sin(a+da)))
            fs += [(i0, i0+1, i0+3, i0+2), (i0+2, i0+3, i0+5, i0+4), (i0, i0+2, i0+4, i0+6), (i0+1, i0+7, i0+5, i0+3), (i0+4, i0+5, i0+7, i0+6), (i0+6, i0+7, i0+1, i0)]
    obj("lug", vs, fs, "tire", g, smooth=0)
    dish = -.05 if rear else .055       # 後ろは深いリム
    lathe([(r0-.014, -hw*.8), (r0+.012, -hw*.86), (r0+.012, -hw*.78), (r0-.012, -hw*.6), (r0-.030, 0), (r0-.012, hw*.6), (r0+.012, hw*.78), (r0+.016, hw*.88), (r0+.004, hw*.93), (r0-.012, hw*.84), (r0-.028, hw*.4), (r0-.045, dish-.01)], o, d, "chrome", g, 56)
    c = lathe([(0, dish-.012), (r0-.02, dish-.012), (r0-.02, dish-.004), (r0-.05, dish+.004), (.135, dish+.018), (.115, dish+.022), (0, dish+.022)], o, d, "chrome", None, 56)
    for k in range(8):
        a = 2*math.pi*(k+.5)/8; h = lathe([(0, -.1), (.021, -.1), (.021, .2), (0, .2)], (x, y+.168*math.cos(a), RW+.168*math.sin(a)), d, None, None, 16); boolean(c, h); kill(h)
    shade(c, 35); GROUPS.setdefault(g, []).append(c)
    for k in range(6):
        a = 2*math.pi*k/6; lathe([(.017, 0), (.017, .012), (.012, .014), (.012, .034), (.007, .042), (0, .044)], (x+s*(dish+.02), y+.088*math.cos(a), RW+.088*math.sin(a)), d, "chrome", g, 6, smooth=20)
    hub = .10 if rear else .055
    lathe([(.062, 0), (.062, .01), (.054, .018), (.052, hub), (.044, hub+.014), (.016, hub+.03), (0, hub+.032)], (x+s*(dish+.02), y, RW), d, "chrome", g, 28)
def build_wheels():
    """Unity がタイヤの表示に使う原型（原点に置く。外側が Unity の +x = Blender の -x）と、Blender で見るためのタイヤ"""
    global RW
    keep = RW
    for s in (1, -1):
        wheel(s*.915, AX_F, s, "Wheels"); wheel(s*.965, AX_R, s, "Wheels", True); wheel(s*.715, AX_R, s, "Wheels", True)
    RW0 = Matrix.Translation((0, 0, -keep))
    wheel(0, 0, -1, "Proto_WheelFront"); wheel(-.125, 0, -1, "Proto_WheelRear", True); wheel(.125, 0, -1, "Proto_WheelRear", True)
    for g in ("Proto_WheelFront", "Proto_WheelRear"):
        for o in GROUPS[g]: o.data.transform(RW0)

BX, BY0, BY1, BZ0, BZ1 = 1.12, -2.08, 3.98, 1.01, 3.18
def build_cargo():
    box((0, (BY0+BY1)/2, (BZ0+BZ1)/2), (BX*2-.03, BY1-BY0-.03, BZ1-BZ0-.03), "cargo", B, .01)
    for s in (1, -1):
        L = (BY1-BY0); yc = (BY0+BY1)/2
        prism(rrect(s*(BX-.045), BZ1-.045, .10, .10, .025), "y", BY0, BY1, "alu", B); prism(rrect(s*(BX-.034), BZ0+.055, .075, .12, .012), "y", BY0, BY1, "alu", B)
        for y in (BY0+.04, BY1-.04): box((s*(BX-.04), y, (BZ0+BZ1)/2), (.097, .097, BZ1-BZ0+.022), "alu", B, .02, seg=3)
        # 絵の板：4:1
        w = 5.72; h = w/4*1.18; z0 = 1.33; x = s*(BX+.004); y0, y1 = yc-w/2, yc+w/2
        p = [(x, y0, z0), (x, y1, z0), (x, y1, z0+h), (x, y0, z0+h)] if s > 0 else [(x, y1, z0), (x, y0, z0), (x, y0, z0+h), (x, y1, z0+h)]
        quad(p, "mural", LI, ((.076, 0), (.924, 0), (.924, 1), (.076, 1)))
        for z in (z0-.02, z0+h+.02): box((x, yc, z), (.022, w+.08, .036), "chrome", LI, .007)
        for y in (y0-.02, y1+.02): box((x, y, z0+h/2), (.022, .036, h+.07), "chrome", LI, .007)
    for y, d in ((BY0, -1), (BY1, 1)):
        box((0, y-d*.045, BZ1-.045), (BX*2-.1, .095, .095), "alu", B, .02, seg=3); box((0, y-d*.045, BZ0+.055), (BX*2-.1, .095, .11), "alu", B, .012)
    # 観音扉
    y = BY1
    for s in (1, -1):
        box((s*.51, y+.004, 2.09), (.99, .03, 1.95), "cargo", B, .008)
        for x in (.20, .72):
            cyl((s*x, y+.045, 1.09), (s*x, y+.045, 3.10), .015, "chrome", B, 12)
            for z in (1.16, 1.55, 2.6, 3.02): box((s*x, y+.030, z), (.075, .035, .05), "chrome", B, .008)
            tube([(s*x, y+.05, 1.42), (s*(x-.13), y+.065, 1.40), (s*(x-.24), y+.065, 1.40)], .012, "chrome", B, 8, fillet=.03)
        for z in (1.3, 1.8, 2.35, 2.9): box((s*1.045, y+.015, z), (.13, .04, .065), "chrome", B, .010)
        for a, b, mz in ((.255, .665, 1.52),):
            pass
    hh = 1.90; z0 = 1.14
    for s in (1, -1):
        xa, xb = (0.02, .985) if s > 0 else (-.985, -.02); u0, u1 = (xa+1)/2, (xb+1)/2
        quad([(xb, y+.0205, z0), (xa, y+.0205, z0), (xa, y+.0205, z0+hh), (xb, y+.0205, z0+hh)], "mural_rear", LI, ((1-u1, .02), (1-u0, .02), (1-u0, .98), (1-u1, .98)))
    # 後ろのバンパー・灯火・ナンバー
    box((0, 3.98, .60), (2.18, .11, .13), "chrome", B, .03, seg=3)
    for s in (1, -1):
        box((s*.40, 3.90, .74), (.07, .09, .25), "chassis", B); box((s*.80, 3.985, .86), (.50, .07, .15), "chrome", B, .02, seg=3)
        for i, m in enumerate(("yellow", "tail", "tail")):
            lathe([(.066, 0), (.066, .022), (.060, .026)], (s*(.96-i*.155), 4.012, .86), (0, 1, 0), "chrome", B, 28); lathe([(.060, .008), (.058, .028), (.042, .040), (0, .046)], (s*(.96-i*.155), 4.012, .86), (0, 1, 0), m, B, 28)
    box((0, 4.013, .845), (.36, .015, .18), "cargo", B, .006); box((0, 4.00, .845), (.40, .025, .22), "chrome", B, .01); box((0, 3.94, .80), (.30, .13, .05), "chassis", B); box((0, 3.90, .75), (.74, .05, .08), "chassis", B)
    # 泥よけと後ろのフェンダー
    for s in (1, -1):
        ar = [(AX_R+R*math.cos(t), .415+R*math.sin(t)) for R, rg in ((.505, np.linspace(.28, math.pi-.28, 28)), (.490, np.linspace(math.pi-.28, .28, 28))) for t in rg]
        prism(ar, "x", s*.58, s*1.10, "chrome", B); box((s*.84, AX_R, .93), (.05, .06, .09), "chassis", B); box((s*.85, AX_R+.53, .40), (.52, .012, .42), "paint", B, .004); box((s*.85, AX_R+.538, .215), (.52, .012, .045), "chrome", B, .004)

def build_deco():
    # ---- エアロ：前バンパー（上反り）・バイザー・屋根の飾り ----
    path = [(-1.09, -3.62), (-1.09, -3.80)]+[(-1.09+.20*(1-math.cos(t)), -3.80-.20*math.sin(t)) for t in np.linspace(.15, math.pi/2, 10)]
    path += [(x, -4.0-.045*(1-(x/.89)**2)) for x in np.linspace(-.80, .80, 17)]+[(-p[0], p[1]) for p in path[::-1]]
    path = path[::-1]          # 外向き = +
    def out_(p):               # 外向きの符号を確かめる
        return p
    sec = rpoly([(-.13, .40), (.16, .37), (.225, .46), (.225, .66), (.17, .72), (.17, .80), (.12, .85), (-.13, .85)], [.01, .03, .03, .03, .02, .02, .03, .01], 4)
    sec = [(a, z) for a, z in sec]
    P2 = path[::-1]
    sweep(P2, sec, "chrome", AE)
    sweep(P2, rrect(.232, .565, .012, .10, .003, 2), "paint", AE)                # 帯
    lip = rpoly([(.02, .355), (.31, .285), (.335, .305), (.20, .375), (.02, .385)], .008, 3); sweep(P2, lip, "chrome", AE)
    # 牙
    for s in (1, -1):
        tube([(s*1.18, -4.03, .42), (s*1.27, -4.22, .47), (s*1.33, -4.36, .60)], .0, "chrome", None) if False else None
        lathe([(.040, 0), (.034, .10), (.024, .22), (.010, .33), (0, .35)], (s*1.10, -4.10, .345), (s*.42, -.62, .30), "chrome", AE, 16)
    # バンパーの電球と丸いフォグ
    n = len(P2)
    seglen = [0]
    for a, b in zip(P2, P2[1:]): seglen.append(seglen[-1]+math.dist(a, b))
    def at(s_, o):
        i = min(max(np.searchsorted(seglen, s_)-1, 0), n-2); t = (s_-seglen[i])/(seglen[i+1]-seglen[i]); a, b = Vector(P2[i]), Vector(P2[i+1]); e = (b-a).normalized(); nn = Vector((e.y, -e.x)); q = a.lerp(b, t)+nn*o; return q, nn
    L = seglen[-1]
    for k in range(25): q, nn = at(.12+(L-.24)*k/24, .172); bulb((q.x, q.y, .762), (nn.x, nn.y, 0), "amber" if k % 2 == 0 else "red", .026, AE)
    for x in (-.70, -.47, .47, .70):
        i = min(range(n), key=lambda j: abs(P2[j][0]-x)+(0 if P2[j][1] < -3.9 else 9)); y = P2[i][1]-.225
        lathe([(.076, -.05), (.076, .024), (.070, .032), (.062, .032), (.058, .02), (.03, -.01), (0, -.014)], (x, y, .565), (0, -1, 0), "chrome", AE, 32)
        lathe([(.060, .018), (.046, .028), (.02, .034), (0, .035)], (x, y, .565), (0, -1, 0), "head", AE, 28)
    box((0, P2[n//2][1]-.243, .565), (.34, .012, .17), "cargo", B, .004); box((0, P2[n//2][1]-.236, .565), (.375, .014, .205), "chrome", B, .008)
    # バイザー：フロントガラスの上から前へ張り出す
    vs = []; fs = []; nx = 24
    for i in range(nx+1):
        x = -1.03+2.06*i/nx; k = (x/1.03)**2
        prof = [(-3.62+.10*k, 2.255), (-3.80+.13*k, 2.275), (-4.02+.16*k, 2.215), (-4.10+.18*k, 2.130), (-4.085+.18*k, 2.128), (-4.005+.16*k, 2.200), (-3.79+.13*k, 2.255), (-3.62+.10*k, 2.235)]
        vs += [(x, y, z) for y, z in prof]
    m_ = 8
    for i in range(nx): fs += [(i*m_+j, i*m_+(j+1) % m_, (i+1)*m_+(j+1) % m_, (i+1)*m_+j) for j in range(m_)]
    fs += [tuple(range(m_)), tuple(range(nx*m_, nx*m_+m_))]; obj("visor", vs, fs, "chrome", AE, smooth=30)
    for i in range(13): x = -.96+1.92*i/12; bulb((x, -4.055+.17*(x/1.03)**2, 2.185), (0, -.8, .55), "amber", .026, AE)
    # 屋根の台・行灯・手すり
    prism(rpoly([(-3.42, 2.42), (-2.42, 2.42), (-2.42, 2.52), (-3.30, 2.52)], .03), "x", -.86, .86, "chrome", AE)
    box((0, -3.10, 2.735), (1.50, .26, .40), "chrome", LI, .035, seg=4)
    quad([(-.70, -3.2325, 2.575), (.70, -3.2325, 2.575), (.70, -3.2325, 2.895), (-.70, -3.2325, 2.895)], "andon", LI)
    for x in (-.5, .5): box((x, -3.06, 2.50), (.10, .12, .13), "chrome", LI, .01)
    for z in (2.565, 2.905): box((0, -3.238, z), (1.44, .02, .024), "gold", LI, .006)
    for x in (-.71, .71): box((x, -3.238, 2.735), (.024, .02, .36), "gold", LI, .006)
    bulbs((-.70, -3.12, 2.935), (.70, -3.12, 2.935), 11, (0, 0, 1), ("amber", "red"), .024)
    # 荷台の前の鳥居（反った天板）
    vs = []; fs = []
    for i in range(33):
        x = -1.36+2.72*i/32; k = abs(x/1.36); zz = 3.36+.24*k**2.6
        vs += [(x, y, z) for y, z in ((-2.44, zz), (-1.80, zz+.03), (-1.80, zz+.075), (-2.46, zz+.055))]
    for i in range(32): fs += [(i*4+j, i*4+(j+1) % 4, i*4+4+(j+1) % 4, i*4+4+j) for j in range(4)]
    fs += [(0, 1, 2, 3), (128, 129, 130, 131)]; obj("deck", vs, fs, "chrome", AE, smooth=30, bevel=.006)
    for s in (1, -1):
        box((s*.98, -2.17, 2.62), (.07, .10, 1.52), "chrome", AE, .018, seg=3)
        prism(rpoly([(s*.98, 3.36), (s*.62, 3.36), (s*.98, 2.98)], .02), "y", -2.19, -2.15, "chrome", AE, .004)
        for z in (2.62, 2.8, 2.98, 3.16): bulb((s*.98, -2.225, z), (0, -1, 0), "blue", .024, AE)
    prism(rpoly([(-.95, 3.18), (.95, 3.18), (.95, 3.36), (-.95, 3.36)], .02), "y", -2.213, -2.143, "paint", AE, .006)
    for i in range(19): x = -1.26+2.52*i/18; bulb((x, -2.462, 3.388+.24*abs(x/1.36)**2.6), (0, -1, 0), "amber" if i % 2 else "red", .021, AE)
    # ホーンとロケット灯
    for s in (1, -1):
        for j, (l, z) in enumerate(((.50, 2.60), (.38, 2.75))):
            pass
        lathe([(0, -.02), (.022, 0), (.020, .16), (.024, .30), (.038, .40), (.066, .47), (.070, .474), (.060, .46), (.030, .39), (0, .36)], (s*.875, -2.95, 2.60), (0, -1, 0), "chrome", CH, 24)
        box((s*.845, -2.98, 2.48), (.03, .05, .26), "chrome", CH); box((s*.862, -2.98, 2.60), (.06, .05, .055), "chrome", CH)
    # ---- ミラー（角の箱、メッキ） ----
    for s in (1, -1):
        tube([(s*1.00, -3.52, 2.14), (s*1.31, -3.63, 2.14), (s*1.31, -3.63, 1.42), (s*1.05, -3.56, 1.42)], .014, "chrome", CH, 10, fillet=.06)
        box((s*1.34, -3.63, 1.84), (.20, .085, .42), "chrome", CH, .035, seg=4); box((s*1.34, -3.585, 1.84), (.165, .006, .375), "alu", CH, .002)
        box((s*1.34, -3.63, 1.52), (.19, .08, .15), "chrome", CH, .035, seg=4)
        for z in (1.70, 1.84, 1.98): bulb((s*1.34, -3.672, z), (0, -1, 0), "amber", .020, CH)
        # キャブ後ろの煙突
        cyl((s*.93, -2.14, 1.05), (s*.93, -2.14, 1.1), .06, "chrome", CH) if False else None
        # キャブ下のステップ
        box((s*.985, -2.36, .66), (.17, .23, .03), "chrome", CH, .008); box((s*1.06, -2.36, .55), (.02, .23, .22), "chrome", CH, .008)
    # ---- サイドバンパー：2段のメッキ角管と、間のウロコ板 ----
    y0, y1 = -1.86, 1.12
    for s in (1, -1):
        for z in (.47, .85): prism(rrect(s*1.075, z, .075, .085, .022, 4), "y", y0, y1, "chrome", SD, .006)
        box((s*1.055, (y0+y1)/2, .66), (.022, y1-y0-.06, .31), "side", SD, .004)
        for i in range(11): y = y0+.18+i*(y1-y0-.36)/10; bulb((s*1.112, y, .85), (s, 0, 0), "amber" if i % 2 == 0 else "blue", .025, SD)
        # ウロコ：重なった半円のメッキ板
        for row in range(3):
            z = .745-row*.085; n_ = 21; w = (y1-y0-.14)/n_
            for i in range(n_+(row % 2)):
                yy = y0+.07+w*(i+(.0 if row % 2 else .5)); hwid = w*.5
                if yy-hwid < y0+.02 or yy+hwid > y1-.02: continue
                pts = [(yy-hwid*.98, z+.02), (yy+hwid*.98, z+.02)]+[(yy+hwid*.98*math.cos(t), z-.082*math.sin(t)) for t in np.linspace(0, math.pi, 9)]
                a = s*(1.060-.001*row); prism(pts, "x", a, s*(1.0705+.0035*(3-row)), "chrome", SD, smooth=20)
        # 荷台の後ろ側（後輪より後ろ）
        for z in (.52, .80): prism(rrect(s*1.075, z, .06, .07, .018, 4), "y", 2.38, 3.86, "chrome", SD, .006)
        box((s*1.055, 3.12, .66), (.02, 1.42, .24), "side", SD, .004); bulbs((s*1.105, 2.52, .80), (s*1.105, 3.72, .80), 5, (s, 0, 0), ("amber", "blue"), .024, SD)
        for y in (-1.7, -.4, .95, 2.5, 3.7): box((s*.78, y, .76), (.58, .045, .05), "chassis", SD)
        # 荷台のマーカー：上下
        bulbs((s*1.122, -1.98, 3.085), (s*1.122, 3.88, 3.085), 27, (s, 0, 0), ("amber",), .024)
        bulbs((s*1.122, -1.98, 1.185), (s*1.122, 3.88, 1.185), 27, (s, 0, 0), ("amber", "red", "amber", "blue"), .024)
        box((s*1.118, .95, 1.185), (.012, 5.9, .10), "chrome", CH, .003)
        bulbs((s*1.06, 4.0, 1.25), (s*1.06, 4.0, 2.98), 9, (0, 1, 0), ("red", "amber"), .024)
    bulbs((-.92, 4.03, 3.125), (.92, 4.03, 3.125), 11, (0, 1, 0), ("red",), .024)
    # 後ろの反りバンパー
    P3 = [(x, 4.05+.03*(1-(x/1.12)**2)) for x in np.linspace(1.12, -1.12, 17)]
    sweep(P3, rpoly([(-.02, .30), (.10, .245), (.125, .262), (.05, .33), (.05, .52), (-.02, .52)], .01, 3), "chrome", AE)
    for i in range(13): x = -1.0+i/6; bulb((x, 4.10+.03*(1-(x/1.12)**2), .43), (0, 1, 0), ("red", "amber")[i % 2], .025, AE)
    for x in (-.7, .7): box((x, 4.0, .50), (.06, .14, .10), "chassis", AE)

def finish():
    for o in _shell.values(): kill(o)
    root = bpy.data.objects.new("DekotoraTruck", None); SC.collection.objects.link(root); keep = {root}; tot = 0
    for g, os_ in GROUPS.items():
        bpy.ops.object.select_all(action="DESELECT")
        for o in os_:
            me = o.data
            if not o.get("uv"):       # 箱型の投影（1 = 1m）
                l = me.uv_layers[0] if me.uv_layers else me.uv_layers.new(name="UVMap"); l.name = "UVMap"
                for p in me.polygons:
                    n = [abs(c) for c in p.normal]; k = n.index(max(n)); ab = ((1, 2), (0, 2), (0, 1))[k]
                    for li in p.loop_indices: c = me.vertices[me.loops[li].vertex_index].co; l.data[li].uv = (c[ab[0]], c[ab[1]])
            else: me.uv_layers[0].name = "UVMap"
            if any(q.get("bulb") for q in os_):
                bl = me.uv_layers.new(name="BulbData"); v = tuple(o["bulb"]) if o.get("bulb") else (0., -1.); bl.data.foreach_set("uv", list(v)*len(me.loops)); me.uv_layers.active_index = 0
            o.select_set(True)
        bpy.context.view_layer.objects.active = os_[0]; bpy.ops.object.join(); o = bpy.context.active_object; o.name = g; o.data.name = g; o.parent = root; keep.add(o)
        # 多角形の面は、そのまま渡すと Unity が「自己交差」として捨てることがある。書き出す前に三角形へ割っておく
        m = o.modifiers.new("Tri", "TRIANGULATE"); m.quad_method = "SHORTEST_DIAGONAL"; m.ngon_method = "BEAUTY"; m.min_vertices = 4; m.keep_custom_normals = True
        bpy.ops.object.modifier_apply(modifier=m.name)
        o.data.calc_loop_triangles(); t = len(o.data.loop_triangles); tot += t; print(f"{g:12s} tris={t}")
    for o in list(bpy.data.objects):
        if o not in keep: print("余り", o.name); kill(o)
    print("合計", tot)
    # 同じ名前の材質（借りた部品の DT_Chrome.001 など）を1つにまとめる
    for m in list(bpy.data.materials):
        base = m.name.split(".")[0]
        if base != m.name and base in bpy.data.materials: m.user_remap(bpy.data.materials[base]); bpy.data.materials.remove(m)
    for o in keep:
        if o.type == "MESH":
            seen = {}; idx = []
            for sl in o.data.materials: nm = sl.name if sl else "DT_Chassis"; seen.setdefault(nm, len(seen)); idx.append(seen[nm])
            mi = np.empty(len(o.data.polygons), dtype=np.int32); o.data.polygons.foreach_get("material_index", mi); mi = np.array(idx)[mi]; ms = [bpy.data.materials[n] for n in seen]
            used = sorted(set(mi)); o.data.materials.clear(); [o.data.materials.append(ms[u]) for u in used]; o.data.polygons.foreach_set("material_index", np.searchsorted(used, mi).astype(np.int32)); o.data.update()
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "DekotoraTruck_4t.fbx"), use_selection=True, object_types={"EMPTY", "MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF", use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
    for n in ("Proto_WheelFront", "Proto_WheelRear"): bpy.data.objects[n].hide_render = True
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "truck4t.blend"))

if __name__ == "__main__":
    build_cab(); build_interior(); build_chassis(); build_wheels(); build_cargo(); build_deco(); finish()
