import pickle,numpy as np
D=pickle.load(open('dbg.pkl','rb'));A=D['A'];R=D['RT']
def at(x,z,mats):
    o=[]
    for (i,j,m),(v,t) in A.items():
        if m not in mats: continue
        tr=t.reshape(-1,3);a,b,c=v[tr[:,0]],v[tr[:,1]],v[tr[:,2]]
        d=(b[:,2]-c[:,2])*(a[:,0]-c[:,0])+(c[:,0]-b[:,0])*(a[:,2]-c[:,2])
        with np.errstate(all='ignore'):
            u=((b[:,2]-c[:,2])*(x-c[:,0])+(c[:,0]-b[:,0])*(z-c[:,2]))/d;w=((c[:,2]-a[:,2])*(x-c[:,0])+(a[:,0]-c[:,0])*(z-c[:,2]))/d
        for k in np.where((u>=-1e-6)&(w>=-1e-6)&(u+w<=1+1e-6))[0]: o.append((m,round(float(u[k]*a[k,1]+w[k]*b[k,1]+(1-u[k]-w[k])*c[k,1]),2)))
    return o
bad=0
for k in range(0,len(R),3):
  t=np.array([R[min(k+1,len(R)-1)][0]-R[k-1][0],R[min(k+1,len(R)-1)][2]-R[k-1][2]]);t/=np.linalg.norm(t);n=np.array([t[1],-t[0]])
  for e in(-1.6,0,1.6):
    q=at(R[k][0]+n[0]*e,R[k][2]+n[1]*e,('ramp','grass','lot','road','concrete','walk')); y=R[k][1]
    dr=[v for m,v in q if m in('ramp','road') and abs(v-y)<.12]; ab=[(m,v) for m,v in q if y+.08<v<y+4.6 ]
    if not dr or ab: bad+=1; print(k,e,round(R[k][0]+78),round(R[k][2]-209.5),round(y,2),q)
print('bad',bad)
