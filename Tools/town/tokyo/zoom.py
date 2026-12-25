import sys
from load import *
from PIL import Image,ImageDraw
# origin = local meters
LON0,LAT0=139.6240,35.6260
K=math.cos(math.radians(LAT0));M=math.pi*R/180
def xy(lon,lat): return (lon-LON0)*M*K,(lat-LAT0)*110940/1.0
if __name__=='__main__':
    x0,y0,x1,y1,s=map(float,sys.argv[1:6]);S=lambda p:((p[0]-x0)*s,(y1-p[1])*s)
    im=Image.new('RGB',(int((x1-x0)*s),int((y1-y0)*s)),'white')
    n=2**Z
    if len(sys.argv)>7:
        for (x,y) in tiles():
            a=S(xy(*ll(x,y)));b=S(xy(*ll(x+1,y+1)))
            if b[0]<0 or b[1]<0 or a[0]>im.width or a[1]>im.height: continue
            t=Image.open(f't/{x}_{y}.jpg').convert('RGB').resize((round(b[0])-round(a[0]),round(b[1])-round(a[1])));im.paste(t,(round(a[0]),round(a[1])))
    dr=ImageDraw.Draw(im)
    if len(sys.argv)<=7:
        for x,y,d in layers():
            for nm,co in(('waterarea','#9cf'),('building','#ffcf90')):
                for f in d.get(nm,{}).get('features',[]):
                    g=f['geometry']
                    for poly in ([g['coordinates']] if g['type']=='Polygon' else g['coordinates'] if g['type']=='MultiPolygon' else []): dr.polygon([S(xy(*ll(x+p[0]/4096,y+p[1]/4096))) for p in poly[0]],fill=co)
    for p,l in roads():
        w={'3m未満':1,'3m-5.5m未満':1,'5.5m-13m未満':2,'13m-19.5m未満':3,'19.5m以上':4}.get(p['rnkWidth'],1)
        co={'高速自動車国道等':'#0a0','国道':'#d00','都道府県道':'#e80'}.get(p['rdCtg'],'#08f' if w>1 else '#888')
        if p['state']!='通常部': co='#f0f'
        q=[S(xy(*a)) for a in l]
        dr.line(q,fill=co,width=w); 
        for a in (q[0],q[-1]): dr.ellipse([a[0]-2,a[1]-2,a[0]+2,a[1]+2],fill='black')
    for gx in range(int(x0//100*100),int(x1),100): dr.line([S((gx,y0)),S((gx,y1))],fill='#dde'); dr.text(S((gx,y1-3)),str(gx),fill='red')
    for gy in range(int(y0//100*100),int(y1),100): dr.line([S((x0,gy)),S((x1,gy))],fill='#dde'); dr.text(S((x0+3,gy)),str(gy),fill='red')
    im.save(sys.argv[6])
