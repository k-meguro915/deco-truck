import sys, json, math, numpy as np
sys.path.insert(0,'/tmp/road'); from routes import *
HS_ = 20.0   # 水平の縮尺
VS_ = 10.0   # 高さの縮尺
LON0, LAT0 = 137.5, 35.0
D = np.load('/tmp/road/dem.npz'); DEM = {k: D[k] for k in D.files}
def tilexy(z, lon, lat):
    n=2**z; x=(lon+180)/360*n; lr=lat*rad; y=(1-math.log(math.tan(lr)+1/math.cos(lr))/math.pi)/2*n; return x,y
def H(lon, lat):
    for z in (13,11,10):
        x,y=tilexy(z,lon,lat); k='%d_%d_%d'%(z,int(x),int(y))
        if k in DEM:
            a=DEM[k]; px=(x%1)*256-0.5; py=(y%1)*256-0.5
            x0=int(min(max(math.floor(px),0),254)); y0=int(min(max(math.floor(py),0),254))
            fx=min(max(px-x0,0),1); fy=min(max(py-y0,0),1)
            q=a[y0:y0+2,x0:x0+2]
            if np.all(np.isnan(q)): return 0.0
            q=np.where(np.isnan(q),0.0,q)
            return float(q[0,0]*(1-fx)*(1-fy)+q[0,1]*fx*(1-fy)+q[1,0]*(1-fx)*fy+q[1,1]*fx*fy)
    return None
def proj(lon,lat):   # 実世界の m（東 +x, 北 +z）
    return (R*(lon-LON0)*rad*math.cos(LAT0*rad), R*(lat-LAT0)*rad)
def unproj(x,z):
    return (LON0 + x/(R*rad*math.cos(LAT0*rad)), LAT0 + z/(R*rad))

CITIES = [  # (名前, lon, lat, 半径km, 強さ)
 ('東京',139.70,35.66,14,1.0),('川崎',139.60,35.58,8,0.9),('横浜',139.55,35.52,10,0.9),('厚木',139.36,35.44,6,0.6),
 ('沼津',138.86,35.10,6,0.6),('富士',138.66,35.16,7,0.6),('静岡',138.38,34.97,8,0.7),('焼津',138.32,34.86,4,0.4),
 ('浜松',137.73,34.72,10,0.75),('豊橋',137.39,34.77,7,0.55),('岡崎',137.17,34.95,7,0.55),('豊田',137.15,35.08,6,0.5),
 ('名古屋',136.92,35.17,16,1.0),('一宮',136.80,35.30,7,0.55),('大垣',136.61,35.36,5,0.45),('彦根',136.26,35.27,4,0.35),
 ('草津',135.96,35.02,6,0.5),('大津',135.87,35.00,5,0.55),('京都',135.76,34.98,10,0.85),('高槻',135.62,34.85,6,0.7),
 ('吹田',135.52,34.79,8,0.9),('大阪',135.50,34.70,14,1.0),('西宮',135.34,34.74,8,0.85)]
def urban(lon,lat):
    u=0
    for n,cl,ca,r,s in CITIES:
        x0,z0=proj(cl,ca); x,z=proj(lon,lat); d=math.hypot(x-x0,z-z0)/1000
        u=max(u, s*max(0,1-(d/r)**2))
    return u

def build():
    rs=routes()
    sh=resample(chain(parts('首都高速3号渋谷線'),[139.745,35.665]),100)
    t=resample(rs['tomei'],100); m=resample(rs['meishin'],100)
    line=sh+t[1:]+m[1:]
    jsh=joints(sh); jt=joints(t); jm=joints(m)
    o1=len(sh)-1; o2=o1+len(t)-1
    js=[(i,n,k) for i,n,k in jsh if k!='4']+[(i+o1,n,k) for i,n,k in jt if k!='4']+[(i+o2,n,k) for i,n,k in jm]
    global SHUTO_N, TOMEI_END
    SHUTO_N=len(sh); TOMEI_END=o2
    # 重複（小牧が2回）を除く
    seen=set(); J=[]
    for i,n,k in sorted(js):
        if n in seen: continue
        seen.add(n); J.append([i,n,k])
    # 実世界 m → ゲーム m
    P=np.array([proj(*p) for p in line])/HS_
    Hc=np.array([H(*p) or 0.0 for p in line])
    # 位置をなめらかに（最小半径を確保するまで）
    def smooth(a,sig):
        r=int(sig*3); k=np.exp(-0.5*(np.arange(-r,r+1)/sig)**2); k/=k.sum()
        pad=np.pad(a,((r,r),(0,0)),mode='edge') if a.ndim==2 else np.pad(a,(r,r),mode='edge')
        if a.ndim==2: return np.stack([np.convolve(pad[:,c],k,'valid') for c in range(a.shape[1])],1)
        return np.convolve(pad,k,'valid')
    def minradius(Q):
        d=np.diff(Q,axis=0); h=np.unwrap(np.arctan2(d[:,0],d[:,1])); ds=np.linalg.norm(d,axis=1)
        k=np.abs(np.diff(h))/((ds[1:]+ds[:-1])/2)
        kk=smooth(k,4)
        return 1/kk.max(), 1/kk
    Q=smooth(P,8)
    for it in range(200):
        r,rr=minradius(Q)
        if r>=320: break
        bad=np.zeros(len(Q)); bad[1:-1]=(rr<340).astype(float)
        w=np.clip(smooth(bad,10)*4,0,1)[:,None]
        Q=Q*(1-w)+smooth(Q,6)*w
    print('iters',it,'min radius',r)
    dev=np.linalg.norm(Q-P,axis=1); print('max deviation (game m)',dev.max(), 'mean',dev.mean())
    return line,Q,Hc,J

def minmaxfilter(a,w,fn):
    r=w//2; pad=np.pad(a,(r,r),mode='edge')
    return np.array([fn(pad[i:i+w]) for i in range(len(a))])
def gsmooth(a,sig):
    r=int(sig*3); k=np.exp(-0.5*(np.arange(-r,r+1)/sig)**2); k/=k.sum()
    return np.convolve(np.pad(a,(r,r),mode='edge'),k,'valid')


# SA・PA（名前, 1=SA 2=PA, 下りのキロポスト, 上りのキロポスト）出典：ATIS SA&PA search
REST=[('港北',2,14.2,14.9),('海老名',1,31.4,31.4),('中井',2,53.7,53.7),('鮎沢',2,71.9,72.5),('足柄',1,80.9,80.9),
 ('駒門',2,89.9,90.0),('愛鷹',2,105.9,105.9),('富士川',1,127.5,127.5),('由比',2,138.7,139.8),('日本平',2,155.9,155.9),
 ('日本坂',2,171.6,171.5),('牧之原',1,194.4,194.4),('小笠',2,209.8,209.8),('遠州豊田',2,225.3,225.3),('三方原',2,234.9,234.9),
 ('浜名湖',1,247.9,247.9),('新城',2,261.0,261.0),('豊橋',2,265.7,None),('赤塚',2,274.0,274.0),('美合',2,288.9,290.2),
 ('豊田上郷',1,305.8,305.8),('東郷',2,318.0,318.0),('守山',2,333.6,333.6),
 ('尾張一宮',2,355.0,353.2),('羽島',2,366.1,None),('養老',1,381.7,381.7),('伊吹',2,398.6,398.6),('多賀',1,416.7,416.7),
 ('湖東三山',2,424.2,424.2),('黒丸',2,438.0,438.0),('菩提寺',2,451.8,451.7),('草津',2,465.3,465.3),('大津',1,474.7,474.7),
 ('桂川',2,490.0,490.0),('吹田',1,517.8,517.8)]

OFFS=[-600,-450,-330,-240,-170,-120,-85,-60,-42,-30,30,42,60,85,120,170,240,330,450,600]
def export():
    line,Q,Hc,J=build()
    g=Hc/VS_
    ds=np.linalg.norm(np.diff(Q,axis=0),axis=1); s=np.concatenate([[0],np.cumsum(ds)])
    road=minmaxfilter(g,13,np.min); road=minmaxfilter(road,13,np.max); road=gsmooth(road,6)
    # 勾配を 4.5% までに
    G=0.045
    for _ in range(3):
        for i in range(1,len(road)): road[i]=min(max(road[i],road[i-1]-G*ds[i-1]),road[i-1]+G*ds[i-1])
        for i in range(len(road)-2,-1,-1): road[i]=min(max(road[i],road[i+1]-G*ds[i]),road[i+1]+G*ds[i])
    road=gsmooth(road,3)
    # 首都高は高架（実寸 14m）。東名に入ってから 6km かけて地面の高さへ下ろす
    elev=np.zeros(len(road))
    for i in range(len(road)):
        if i<SHUTO_N: elev[i]=14.0
        elif i<SHUTO_N+60: elev[i]=14.0*(1-(i-SHUTO_N)/60.0)
    elev=gsmooth(elev,4)
    road=road+elev
    cover=g-road
    tunnel=(gsmooth(cover,2)>7).astype(int)
    # 短すぎるトンネルは切り通しに
    i=0; n=len(tunnel)
    while i<n:
        if tunnel[i]:
            j=i
            while j<n and tunnel[j]: j+=1
            if s[min(j,n-1)]-s[i]<40: tunnel[i:j]=0
            i=j
        else: i+=1
    bridge=(((road-gsmooth(g,2))>5)|(elev>3)).astype(int)
    U=np.array([urban(*p) for p in line])
    # 出力（10m ごと＝2点ごと）
    idx=list(range(0,len(Q),2))
    if idx[-1]!=len(Q)-1: idx.append(len(Q)-1)
    remap={}
    pts=[]
    for k,i in enumerate(idx):
        remap[i]=k
        pts.append([round(float(Q[i,0]),2),round(float(Q[i,1]),2),round(float(road[i]),2),round(float(g[i]),2),int(tunnel[i]),int(bridge[i]),round(float(U[i]),2)])
    def nearest_out(i): return min(range(len(idx)),key=lambda k:abs(idx[k]-i))
    joints=[[nearest_out(i),n,int(kd)] for i,n,kd in J]
    # SA・PA（キロポストから位置を出す。東名は東京IC=0、名神は小牧IC=346.7 を基準に）
    jidx={n:i for i,n,kd in J}
    # IC のキロポストを目印にして、間を比例で割り振る（東名は東京IC=0。名神は小牧IC=346.7 から続く）
    ANCH=[('東京',0),('東名川崎',7.6),('横浜青葉',13.3),('横浜町田',19.7),('綾瀬SIC',28.9),('厚木',35.0),('大井松田',57.9),
          ('足柄SIC',80.5),('御殿場',83.2),('裾野',95.0),('沼津',104.5),('愛鷹SIC',107.1),('富士',122.7),('富士川SIC',128.7),
          ('清水',149.0),('静岡',163.0),('焼津',174.8),('吉田',186.8),('相良牧之原',197.8),('菊川',203.0),('掛川',209.0),
          ('袋井',220.6),('浜松',231.2),('浜松西',241.7),('三ケ日',252.3),('豊川',275.2),('音羽蒲郡',286.4),('岡崎',299.6),
          ('小牧',346.7),('養老SASIC',381.7),('多賀SIC',416.7),('湖東三山SIC',424.2),('西宮IC/JCT',536.0)]
    ANCH=[(jidx[n],k) for n,k in ANCH if n in jidx]
    def kp_index(kp):
        for (i0,k0),(i1,k1) in zip(ANCH,ANCH[1:]):
            if k0<=kp<=k1: return i0+(i1-i0)*(kp-k0)/(k1-k0)
        return ANCH[-1][0]
    rest=[]
    for name,kind,kpd,kpu in REST:
        for dirc,kp in ((1,kpd),(2,kpu)):
            if kp is None: continue
            i=int(round(kp_index(kp)))
            if 0<=i<len(Q): rest.append([nearest_out(i),name,kind,dirc])
    # 横方向の地形（50m ごと）
    lat=[]
    for k in range(0,len(idx),5):
        i=idx[k]; a=Q[max(i-1,0)]; b=Q[min(i+1,len(Q)-1)]; t=(b-a)/np.linalg.norm(b-a); rgt=np.array([t[1],-t[0]])
        row=[]
        for o in OFFS:
            p=Q[i]+rgt*o; lon,la=unproj(p[0]*HS_,p[1]*HS_); h=H(lon,la)
            row.append(round((h or 0.0)/VS_,1))
        lat.append(row)
    # 遠景の地形グリッド
    cell=100.0; mn=Q.min(0)-2600; mx=Q.max(0)+2600
    nx=int((mx[0]-mn[0])/cell)+1; nz=int((mx[1]-mn[1])/cell)+1
    far=[]
    for zi in range(nz):
        for xi in range(nx):
            x=mn[0]+xi*cell; z=mn[1]+zi*cell; lon,la=unproj(x*HS_,z*HS_); h=H(lon,la)
            far.append(float('nan') if h is None else h/VS_)
    F=np.array(far).reshape(nz,nx)
    for _ in range(200):
        m=np.isnan(F)
        if not m.any(): break
        P2=np.pad(F,1,mode='edge'); acc=np.zeros_like(F); cnt=np.zeros_like(F)
        for dz in (-1,0,1):
            for dx in (-1,0,1):
                v=P2[1+dz:1+dz+nz,1+dx:1+dx+nx]; ok=~np.isnan(v); acc+=np.where(ok,v,0); cnt+=ok
        F=np.where(m&(cnt>0),acc/np.maximum(cnt,1),F)
    far=[round(float(v),1) for v in np.nan_to_num(F).ravel()]
    farU=[]
    for zi in range(nz):
        for xi in range(nx):
            x=mn[0]+xi*cell; z=mn[1]+zi*cell; lon,la=unproj(x*HS_,z*HS_); farU.append(round(urban(lon,la),2))
    data=dict(name='首都高・東名・名神',scaleH=HS_,scaleV=VS_,points=sum(pts,[]),stride=7,joints=[j[0] for j in joints],
              jointNames=[j[1] for j in joints],jointKinds=[j[2] for j in joints],
              restIndex=[r[0] for r in rest],restNames=[r[1] for r in rest],restKinds=[r[2] for r in rest],restDirs=[r[3] for r in rest],
              landmarkNames=['東京タワー'],landmarkX=[proj(139.7454,35.6586)[0]/HS_],landmarkZ=[proj(139.7454,35.6586)[1]/HS_],
              lateralEvery=5,offsets=OFFS,lateral=sum(lat,[]),farX0=float(mn[0]),farZ0=float(mn[1]),farCell=cell,farNX=nx,farNZ=nz,far=far,farU=farU)
    print('points',len(pts),'length km(game)',s[-1]/1000,'tunnels',int(tunnel.sum()),'bridges',int(bridge.sum()),'far',nx,nz)
    print('road range',road.min(),road.max())
    return data
if __name__=='__main__':
    import os
    d=export()
    os.makedirs('/tmp/road/out',exist_ok=True)
    json.dump(d,open('/tmp/road/out/tomei_meishin.json','w'),ensure_ascii=False,separators=(',',':'))
    print(os.path.getsize('/tmp/road/out/tomei_meishin.json'))
