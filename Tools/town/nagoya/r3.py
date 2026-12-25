# 簡易レンダラー：中身を立体で確かめる
import pickle,numpy as np,cv2,sys,math
D=pickle.load(open('dbg.pkl','rb')); COL=dict(grass=(70,130,80),lot=(140,143,145),road=(75,72,72),ramp=(90,85,85),walk=(150,155,165),white=(240,240,240),yellow=(60,180,230),concrete=(175,178,178),soundwall=(170,165,150),water=(120,90,50),eave=(120,120,120),curb=(140,140,140))
ims=[]
for arg in sys.argv[2:]:
    ex,ey,ez,yaw,pit=map(float,arg.split(','));W,H=800,450;f=500
    cy,sy=math.cos(math.radians(yaw)),math.sin(math.radians(yaw));cp,sp=math.cos(math.radians(pit)),math.sin(math.radians(pit))
    F=np.array([sy*cp,sp,cy*cp]);R=np.array([cy,0,-sy]);U=np.cross(F,R)
    im=np.full((H,W,3),(225,205,180),np.uint8);T=[]
    for (i,j,m),(v,t) in D['A'].items():
        p=v-[ex,ey,ez];c=np.c_[p@R,p@U,p@F];tr=t.reshape(-1,3);z=c[tr,2]
        ok=(z.min(1)>.4)&(z.min(1)<700);tr=tr[ok]
        if not len(tr): continue
        a,b,d=v[tr[:,0]],v[tr[:,1]],v[tr[:,2]];n=np.cross(b-a,d-a);ln=np.linalg.norm(n,axis=1)+1e-9
        face=((a-[ex,ey,ez])*n).sum(1)<0
        s=.62+.38*np.clip(n@np.array([.4,.8,-.4])/ln,0,1);col=np.array(COL.get(m,(150,170,200) if m.startswith('house') else (185,185,180) if m.startswith('rc') else (110,100,95)),float)
        q=c[tr];px=np.stack([W/2+f*q[...,0]/q[...,2],H/2-f*q[...,1]/q[...,2]],-1)
        for k in np.where(face)[0]:
            if abs(px[k]).max()<9000: T.append((q[k,:,2].mean()-(.6 if m in('white','yellow') else 0),px[k],col*s[k]))
    T.sort(key=lambda t:-t[0])
    for _,p,c in T: cv2.fillConvexPoly(im,np.round(p*16).astype(np.int32),tuple(map(float,c)),8,4)
    ims.append(im)
if len(ims)%2: ims.append(np.zeros_like(ims[0]))
cv2.imwrite(sys.argv[1],np.vstack([np.hstack(ims[i:i+2]) for i in range(0,len(ims),2)]))
