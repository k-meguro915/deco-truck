import json, math
R=6371000; rad=math.pi/180
def dist(a,b):
    x=(b[0]-a[0])*rad*math.cos((a[1]+b[1])/2*rad); y=(b[1]-a[1])*rad; return R*math.hypot(x,y)
HS=json.load(open('../../RoadData/N06-25_HighwaySection.geojson'))
JT=json.load(open('../../RoadData/N06-25_Joint.geojson'))
def parts(name, filt=None):
    out=[]
    for f in HS['features']:
        p=f['properties']
        if p['N06_003']!=9999 or p['N06_007']!=name: continue
        g=f['geometry']; ls=[g['coordinates']] if g['type']=='LineString' else g['coordinates']
        for l in ls:
            if not filt or filt(l): out.append(l)
    return out
def chain(ps,start):
    used=set(); best=min(range(len(ps)),key=lambda i:min(dist(ps[i][0],start),dist(ps[i][-1],start)))
    p=ps[best]; line=list(p if dist(p[0],start)<=dist(p[-1],start) else p[::-1]); used.add(best)
    while True:
        end=line[-1]; b=-1;d=1e18;r=False
        for i,p in enumerate(ps):
            if i in used: continue
            d0=dist(p[0],end); d1=dist(p[-1],end)
            if d0<d: d,b,r=d0,i,False
            if d1<d: d,b,r=d1,i,True
        if b<0 or d>3000: break
        used.add(b); q=ps[b][::-1] if r else ps[b]; line+= q[1:] if d<1 else q
    return line
def resample(line,step):
    out=[line[0]]; acc=0
    for i in range(1,len(line)):
        a=line[i-1]; b=line[i]; seg=dist(a,b)
        while acc+seg>=step and seg>0:
            t=(step-acc)/seg; p=[a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t]; out.append(p); a=p; seg=dist(a,b); acc=0
        acc+=seg
    out.append(line[-1]); return out
def routes():
    t=chain(parts('第一東海自動車道'),[139.64,35.63])
    m=chain(parts('中央自動車道西宮線',lambda l:max(c[0] for c in l)<136.915),[136.9105,35.3031])
    return {'tomei':t,'meishin':m}
def joints(pts):
    out=[]
    for f in JT['features']:
        p=f['properties']
        if p['N06_014']!=9999: continue
        c=f['geometry']['coordinates']
        bi,bd=min(((i,dist(q,c)) for i,q in enumerate(pts)),key=lambda x:x[1])
        if bd<400: out.append((bi,p['N06_018'],p['N06_019']))
    return sorted(out)
Z=13
def tile(p):
    n=2**Z; x=(p[0]+180)/360*n; lr=p[1]*rad; y=(1-math.log(math.tan(lr)+1/math.cos(lr))/math.pi)/2*n; return x,y
