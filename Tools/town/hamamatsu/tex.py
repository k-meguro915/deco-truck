import cv2,numpy as np
rng=np.random.default_rng(3); W,H=1024,512
def grain(im,a): 
    n=cv2.GaussianBlur(rng.normal(0,1,(H,W)).astype(np.float32),(0,0),1.2)*a; big=cv2.resize(rng.normal(0,1,(4,8)).astype(np.float32),(W,H),interpolation=cv2.INTER_CUBIC)*a*.8
    return np.clip(im+(n+big)[...,None],0,255)
def streak(im,k):
    s=cv2.GaussianBlur(rng.normal(0,1,(1,W)).astype(np.float32),(0,0),3); s=np.clip(s*4,0,1); y=np.linspace(1,.2,H)[:,None]
    return im*(1-k*(s*y)[...,None])
def house(i,base,kind):
    im=np.full((H,W,3),base,np.float32); em=np.zeros((H,W,3),np.float32)
    if kind=='siding':
        for y in range(0,H,16): im[y:y+2]*=.80; im[y+2:y+4]*=1.05
    elif kind=='tile':
        for y in range(0,H,10): im[y:y+1]*=.82
        for y in range(0,H,10):
            for x in range((y//10%2)*14,W,28): im[y:y+10,x:x+1]*=.85
    im=grain(im,4)
    fy=H//2
    im[fy-5:fy+5]*=.82
    for f in(0,1):
        for b in range(4):
            r=rng.random(); x0=b*256; yb=(f+1)*fy
            if f==1 and b==1:            # 玄関
                x,w,t,bm=x0+80,96,yb-205,yb-6; cv2.rectangle(im,(x-6,t-6),(x+w+6,bm),(205,205,205),-1); cv2.rectangle(im,(x,t),(x+w,bm),(52,66,92),-1)
                for k in range(3): cv2.rectangle(im,(x+12+k*28,t+16),(x+28+k*28,bm-30),(40,50,72),-1)
                cv2.rectangle(em,(x+100,t-2),(x+106,t+14),(130,190,255),-1); continue
            if r<.12: continue
            big=f==1 and r>.5; w=170 if big else 112; h=190 if big else 105; t=yb-(196 if big else 178); x=x0+128-w//2
            cv2.rectangle(im,(x-7,t-7),(x+w+7,t+h+7),(212,214,214),-1)
            g=np.linspace(95,45,h)[:,None,None]*np.array([1.15,1.0,.86]); im[t:t+h,x:x+w]=g
            lit=rng.random()<.45
            if lit: em[t:t+h,x:x+w]=np.array([120,185,240])*(.55+.45*rng.random()); 
            cur=(150,160,165); im[t:t+h,x:x+w//5]=im[t:t+h,x:x+w//5]*.4+np.array(cur)*.6
            cv2.rectangle(im,(x+w//2-3,t),(x+w//2+3,t+h),(190,192,192),-1); cv2.rectangle(em,(x+w//2-3,t),(x+w//2+3,t+h),(0,0,0),-1)
            if big: 
                for k in range(0,w,10): cv2.line(im,(x+k,t+h+7),(x+k,t+h+7),(150,150,150),1)
        # エアコンの室外機
    cv2.rectangle(im,(10,H-52),(66,H-8),(214,216,216),-1); cv2.circle(im,(32,H-30),15,(120,122,122),2)
    im=streak(im,.07); im[-14:]*=.7
    save(f'house{i}',im,em)
def ware(i,base,shut,rib):
    im=np.full((H,W,3),base,np.float32); em=np.zeros((H,W,3),np.float32)
    x=np.arange(W); p=np.where((x%rib)<rib*.28,.80,np.where((x%rib)<rib*.4,1.08,1.0)); im*=p[None,:,None]
    im=grain(im,4)
    for y in(170,): im[y:y+4]*=.75
    for b in range(4):
        x0=b*256
        if b in(0,2):
            x,w,t=x0+28,200,232; cv2.rectangle(im,(x-8,t-22),(x+w+8,H),(150,152,152),-1)
            for y in range(t,H-8): im[y,x:x+w]=np.array(shut)*(1.0 if y%9<6 else .74)
            im[H-8:H,x:x+w]=60
            cv2.rectangle(im,(x-18,t-34),(x+w+18,t-24),(96,98,98),-1)
            cv2.rectangle(em,(x+w//2-26,t-22),(x+w//2+26,t-15),(220,235,255),-1)
        elif b==1:
            x,w,t=x0+100,56,330; cv2.rectangle(im,(x-4,t-4),(x+w+4,H),(120,122,122),-1); cv2.rectangle(im,(x,t),(x+w,H-3),(168,172,170),-1)
            cv2.rectangle(im,(x+10,t+18),(x+w-10,t+60),(70,60,50),-1); cv2.rectangle(em,(x+20,t-16),(x+36,t-8),(150,205,255),-1)
        x,w,t,h=x0+48,160,82,50
        if b!=0:
            cv2.rectangle(im,(x-5,t-5),(x+w+5,t+h+5),(200,202,202),-1); im[t:t+h,x:x+w]=np.linspace(100,60,h)[:,None,None]*np.array([1.15,1,.88])
            for k in range(1,4): cv2.rectangle(im,(x+k*w//4-2,t),(x+k*w//4+2,t+h),(196,198,198),-1)
            if b!=2: em[t:t+h,x:x+w]=np.array([205,225,235])*.55
    im=streak(im,.12); im[-20:]*=.72
    save(f'ware{i}',im,em)
def save(n,im,em):
    cv2.imwrite(f'res/{n}.png',np.clip(im,0,255).astype(np.uint8)); cv2.imwrite(f'res/{n}_e.png',cv2.resize(np.clip(em,0,255).astype(np.uint8),(512,256),interpolation=cv2.INTER_AREA))
house(0,(196,212,222),'siding');house(1,(178,184,188),'tile');house(2,(150,172,196),'siding')
ware(0,(206,208,206),(188,190,188),20);ware(1,(176,164,150),(150,140,126),16);ware(2,(180,200,208),(196,198,198),24);ware(3,(150,154,156),(120,124,128),20)
cv2.imwrite('sheet.png',np.vstack([np.hstack([cv2.imread(f'res/{n}.png')[::2,::2] for n in a]) for a in(('house0','house1','house2'),('ware0','ware1','ware2'))]))
