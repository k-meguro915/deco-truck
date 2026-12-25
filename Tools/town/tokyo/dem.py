import subprocess,os
from PIL import Image
from zoom import *
os.makedirs('d',exist_ok=True);C={}
def h(X,Y,kind='dem5a_png',z=15):
    lon=LON0+X/(M*K);lat=LAT0+Y/110940;n=2**z;fx=(lon+180)/360*n;fy=(1-math.asinh(math.tan(math.radians(lat)))/math.pi)/2*n
    f=f'd/{kind}_{int(fx)}_{int(fy)}.png'
    if f not in C:
        if not os.path.exists(f): subprocess.run(['curl','-s','-f','-o',f,f'https://cyberjapandata.gsi.go.jp/xyz/{kind}/{z}/{int(fx)}/{int(fy)}.png'])
        C[f]=Image.open(f).convert('RGB') if os.path.exists(f) else None
    if C[f] is None: return None
    r,g,b=C[f].getpixel((int(fx%1*256),int(fy%1*256)));v=r*65536+g*256+b
    return None if v==2**23 else round((v if v<2**23 else v-2**24)*.01,1)
