import cv2,numpy as np
from load import *
xs=tiles();X0=min(x for x,_ in xs);Y0=min(y for _,y in xs);X1=max(x for x,_ in xs);Y1=max(y for _,y in xs)
P=np.zeros(((Y1-Y0+1)*256,(X1-X0+1)*256,3),np.uint8)
for x,y in xs: P[(y-Y0)*256:(y-Y0+1)*256,(x-X0)*256:(x-X0+1)*256]=cv2.imread(f't/{x}_{y}.jpg')
_B=cv2.GaussianBlur(P,(0,0),3).astype(np.float32);_b,_g,_r=_B[...,0],_B[...,1],_B[...,2];_S=_r+_g+_b+1
cls=cv2.medianBlur((((2*_g-_r-_b)/_S>.035)|((_S/3<72)&((2*_g-_r-_b)/_S>.012))).astype(np.uint8),9)
