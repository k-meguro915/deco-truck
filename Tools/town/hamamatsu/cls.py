import cv2,numpy as np
from load import *
xs=tiles();X0=min(x for x,_ in xs);Y0=min(y for _,y in xs);X1=max(x for x,_ in xs);Y1=max(y for _,y in xs)
P=np.zeros(((Y1-Y0+1)*256,(X1-X0+1)*256,3),np.uint8)
for x,y in xs: P[(y-Y0)*256:(y-Y0+1)*256,(x-X0)*256:(x-X0+1)*256]=cv2.imread(f't/{x}_{y}.jpg')
B=cv2.GaussianBlur(P,(0,0),2.5).astype(np.float32)
b,g,r=B[...,0],B[...,1],B[...,2];S=r+g+b+1
yel=(r+g-2*b)/S; rg=(r-g)/S
veg=yel>0.128; soil=veg&(rg>0.02)
cls=np.where(soil,2,np.where(veg,1,0)).astype(np.uint8)
cls=cv2.medianBlur(cls,7)
np.save('cls.npy',cls)
if __name__=='__main__':
    print([float((cls==i).mean()) for i in range(3)],np.percentile(yel,[10,30,50,70,90]))
    V=np.zeros_like(P);V[cls==0]=(150,150,150);V[cls==1]=(60,150,60);V[cls==2]=(60,110,170)
    cv2.imwrite('cls.png',np.hstack([P[1000:1750,1000:1600],V[1000:1750,1000:1600]]))
