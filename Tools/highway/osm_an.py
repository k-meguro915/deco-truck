import json,math
d=json.load(open('/tmp/plateau/osm.json'));E=d['elements']
R=6371000;rad=math.pi/180
def P(g): return [(q['lon'],q['lat']) for q in g]
def xy(p,o=(139.70,35.65)): return ((p[0]-o[0])*rad*math.cos(o[1]*rad)*R,(p[1]-o[1])*rad*R)
W=[e for e in E if e['tags'].get('ref')=='3' and e['tags'].get('highway')=='motorway']
def build(startlon,cond):
    # 始点：startlon に最も近い始点を持つ way
    cur=min(W,key=lambda e:abs(P(e['geometry'])[0][0]-startlon) if cond(e) else 1e9)
    seq=[cur]; used={cur['id']}
    while True:
        end=P(seq[-1]['geometry'])[-1]
        nx=[e for e in W if e['id'] not in used and P(e['geometry'])[0]==end]
        if not nx: break
        # 分岐があれば、名前が3号で lanes が多い方/西/東に進む方
        nx.sort(key=lambda e:-int(e['tags'].get('lanes','1')))
        seq.append(nx[0]); used.add(nx[0]['id'])
    return seq
down=build(139.7348,lambda e:True)
up=build(139.6265,lambda e:True)
for nm,s in (('down',down),('up',up)):
    pts=[]
    for e in s: 
        g=P(e['geometry']); pts+= g if not pts else g[1:]
    L=sum(math.dist(xy(a),xy(b)) for a,b in zip(pts,pts[1:]))
    print(nm,[e['id'] for e in s],round(L),pts[0],pts[-1])
    json.dump({'pts':pts,'ways':[[e['id'],len(e['geometry']),e['tags']] for e in s]},open('/tmp/plateau/%s.json'%nm,'w'),ensure_ascii=False)
down=build(139.7367,lambda e:e['id']==316123949)
pts=[]
for e in down:
    g=P(e['geometry']); pts+= g if not pts else g[1:]
L=sum(math.dist(xy(a),xy(b)) for a,b in zip(pts,pts[1:]))
print('down2',[e['id'] for e in down],round(L),pts[-1])
json.dump({'pts':pts,'ways':[[e['id'],len(e['geometry']),e['tags']] for e in down]},open('/tmp/plateau/down.json','w'),ensure_ascii=False)
