# 首都高3号（谷町〜東京IC）沿いの一般道（OpenStreetMap）を、ゲーム座標の道の線にして書き出す。
#   入力：data/osm_shuto3_roads.json（Overpass API で、3号の道筋の ±420m の highway=trunk〜residential・pedestrian を取ったもの）
#   出力：Resources/Highways/shuto3_roads.json
# 出典：© OpenStreetMap contributors（ODbL）
# 座標：c2_composite.py と同じ（経緯度 → 実寸 m、大橋JCT の目印でゲーム座標にそろえる）。首都高3号は実寸 1:1。
import json, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
RES = os.path.join(HERE, '..', '..', 'Assets', 'DekotoraLegend', 'Resources', 'Highways')
if len(sys.argv) > 2: RES = sys.argv[2]
SRC = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, 'data', 'osm_shuto3_roads.json')
R = 6371000.0; rad = math.pi / 180; LON0, LAT0 = 137.5, 35.0
def proj(lon, lat): return (R * (lon - LON0) * rad * math.cos(LAT0 * rad), R * (lat - LAT0) * rad)
base = json.load(open(os.path.join(RES, 'tomei_meishin.json'), encoding='utf-8-sig'))
o = proj(139.68773, 35.65132)
T = (base['landmarkX'][1] - o[0], base['landmarkZ'][1] - o[1])
def G(lon, lat): p = proj(lon, lat); return (p[0] + T[0], p[1] + T[1])

osm = json.load(open(SRC, encoding='utf-8'))
CLS = {'trunk': 0, 'trunk_link': 1, 'primary': 1, 'primary_link': 2, 'secondary': 2, 'secondary_link': 3, 'tertiary': 3,
       'tertiary_link': 4, 'unclassified': 4, 'residential': 5, 'living_street': 6, 'pedestrian': 7}
WALK = {0: 3.5, 1: 3.0, 2: 2.5, 3: 2.0}
def num(v):
    try: return float(str(v).split(';')[0].replace('m', '').strip())
    except Exception: return None

ways = []
for e in osm['elements']:
    if e.get('type') != 'way' or 'geometry' not in e: continue
    t = e['tags']; hw = t.get('highway')
    if hw not in CLS: continue
    if t.get('tunnel') in ('yes', 'building_passage') or num(t.get('layer')) is not None and num(t.get('layer')) < 0: continue
    if t.get('area') == 'yes': continue
    c = CLS[hw]
    oneway = t.get('oneway') in ('yes', '1', '-1') or t.get('junction') == 'roundabout' or hw.endswith('_link') and t.get('oneway') != 'no'
    lanes = num(t.get('lanes'))
    if hw in ('trunk', 'primary'):
        ln = lanes or (2 if oneway else 4 if hw == 'trunk' else 2); w = ln * 3.25 + (0.5 if oneway else 1.0)
    elif hw == 'secondary': ln = lanes or (1 if oneway else 2); w = ln * 3.0 + 1.0
    elif hw == 'tertiary': ln = lanes or (1 if oneway else 2); w = ln * 2.9 + 0.6
    elif hw.endswith('_link'): ln = lanes or 1; w = ln * 3.25 + 1.0
    elif hw == 'unclassified': ln = lanes or 1; w = 5.0 if ln < 2 else ln * 2.9
    elif hw == 'residential': ln = 1; w = 4.2
    elif hw == 'living_street': ln = 1; w = 3.8
    else: ln = 1; w = 4.0
    wt = num(t.get('width'))
    if wt and 2.5 <= wt <= 30: w = wt
    walk = WALK.get(c, 0.0)
    if t.get('sidewalk') in ('no', 'none'): walk = 0.0
    if hw.endswith('_link') or t.get('bridge') in ('yes', 'viaduct'): walk = min(walk, 1.5)
    line = 1 if (not oneway and ln >= 2 and c <= 4) else 0
    g = [(q['lon'], q['lat']) for q in e['geometry']]
    ways.append(dict(c=c, w=round(w, 1), walk=walk, line=line, g=g))

# 交差点（2 本以上の道が通る点、または同じ道が 2 回通る点）
cnt = {}
for wy in ways:
    for k, p in enumerate(wy['g']):
        key = (round(p[0], 7), round(p[1], 7))
        cnt[key] = cnt.get(key, 0) + 1
junc = {}
for wy in ways:
    for p in wy['g']:
        key = (round(p[0], 7), round(p[1], 7))
        if cnt[key] >= 2: junc[key] = max(junc.get(key, 0.0), wy['w'] * 0.5 + wy['walk'])
J = [(G(*k), r) for k, r in junc.items()]
cell = 20.0; grid = {}
for (x, z), r in J: grid.setdefault((int(x // cell), int(z // cell)), []).append((x, z, r))
def nearJ(x, z):
    gx, gz = int(x // cell), int(z // cell)
    for i in (gx - 1, gx, gx + 1):
        for j in (gz - 1, gz, gz + 1):
            for (a, b, r) in grid.get((i, j), ()):
                if (a - x) ** 2 + (b - z) ** 2 < (r + 1.5) ** 2: return 1
    return 0

STEP = 4.0
out = dict(source='© OpenStreetMap contributors (ODbL)', count=0, cls=[], w=[], walk=[], line=[], start=[], x=[], z=[], j=[])
total = 0.0
for wy in ways:
    P = [G(*p) for p in wy['g']]
    pts = [P[0]]
    for a, b in zip(P, P[1:]):
        d = math.dist(a, b)
        n = max(1, int(math.ceil(d / STEP)))
        for k in range(1, n + 1): pts.append((a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n))
        total += d
    if len(pts) < 2: continue
    out['cls'].append(wy['c']); out['w'].append(wy['w']); out['walk'].append(wy['walk']); out['line'].append(wy['line'])
    out['start'].append(len(out['x']))
    for (x, z) in pts:
        out['x'].append(round(x, 1)); out['z'].append(round(z, 1)); out['j'].append(nearJ(x, z))
out['start'].append(len(out['x']))
out['count'] = len(out['cls'])
s = json.dumps(out, ensure_ascii=False, separators=(',', ':'))
open(os.path.join(RES, 'shuto3_roads.json'), 'w', encoding='utf-8').write(s)
print('ways', out['count'], 'points', len(out['x']), 'km', round(total / 1000, 1), 'junctions', len(J), 'bytes', len(s))
