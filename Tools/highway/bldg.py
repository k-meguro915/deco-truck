import json, math, numpy as np, sys
sys.path.insert(0,'/tmp/road'); import process as P0
T=np.load('/tmp/road/out/T.npy'); PT=np.load('/tmp/road/out/PT.npy')
NS=int(json.load(open('/tmp/road/out/tomei_meishin.json'))['shutoPoints'])
S=PT[:NS,:2]
d=np.diff(S,axis=0); tan=np.vstack([d,d[-1:]]); tan/=np.linalg.norm(tan,axis=1)[:,None]; rgt=np.stack([tan[:,1],-tan[:,0]],1)
B=json.load(open('/tmp/plateau/bldg_raw.json'))
tt=np.array(P0.proj(139.7454,35.6586))+T
from scipy.spatial import cKDTree
kd=cKDTree(S)
out=[]
for b in B:
    r=np.array([P0.proj(lo,la) for lo,la in b['r']])+T
    if len(r)<3: continue
    c=r.mean(0)
    if np.linalg.norm(c-tt)<70: continue
    dd,i=kd.query(c)
    lat=float(np.dot(c-S[i],rgt[i]))
    along=float(np.dot(c-S[i],tan[i]))   # 道に沿った前後のずれ（始点より手前の建物は負）
    h=b['h']
    tall=h>=40
    if not tall and (abs(lat)>330 or (i==NS-1 and dd>40) or (i==0 and along<-800)): continue
    if tall and dd>2700: continue
    if tall and dd>330 and i>NS-150: continue   # 用賀の先（東名は1/20の世界）にかからないように
    if h<2.5: continue
    if abs(lat)>140 and h<12: continue      # 遠くの低い家は省く
    rad=float(np.max(np.linalg.norm(r-c,axis=1)))
    # 時計回り/反時計回りをそろえる（面積の符号）
    a=0.5*np.sum(r[:,0]*np.roll(r[:,1],-1)-np.roll(r[:,0],-1)*r[:,1])
    if a<0: r=r[::-1]
    # 点を減らす（1m 未満の辺を除く）
    keep=[r[0]]
    for p in r[1:]:
        if np.linalg.norm(p-keep[-1])>1.0: keep.append(p)
    if len(keep)<3: continue
    out.append((int(i),lat,rad,min(h,260.0),keep,along))
print(len(out), sum(len(o[4]) for o in out))
out.sort(key=lambda o:o[0])
data=dict(count=len(out),idx=[o[0] for o in out],lat=[round(o[1],1) for o in out],rad=[round(o[2],1) for o in out],
          h=[round(o[3],1) for o in out],along=[round(o[5],1) for o in out],start=[],x=[],z=[])
k=0
for o in out:
    data['start'].append(k)
    for p in o[4]: data['x'].append(round(float(p[0]),1)); data['z'].append(round(float(p[1]),1)); k+=1
data['start'].append(k)
s=json.dumps(data,separators=(',',':'))
open('/tmp/road/out/shuto3_buildings.json','w').write(s); print(len(s)/1e6,'MB')
