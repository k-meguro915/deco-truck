import math,subprocess,os,sys,concurrent.futures as C
Z=16
def ty(lat): return (1-math.asinh(math.tan(math.radians(lat)))/math.pi)/2*2**Z
def tx(lon): return (lon+180)/360*2**Z
lon0,lon1,lat0,lat1=map(float,sys.argv[1:5])
jobs=[]
for x in range(int(tx(lon0)),int(tx(lon1))+1):
    for y in range(int(ty(lat1)),int(ty(lat0))+1): jobs.append((x,y))
print(len(jobs))
def g(j):
    x,y=j
    for k,u,f in(('v',f'experimental_bvmap/16/{x}/{y}.pbf',f't/{x}_{y}.pbf'),('r',f'experimental_rdcl/16/{x}/{y}.geojson',f't/{x}_{y}.json'),('p',f'seamlessphoto/16/{x}/{y}.jpg',f't/{x}_{y}.jpg')):
        if not os.path.exists(f): subprocess.run(['curl','-s','-f','-m','30','-o',f,'https://cyberjapandata.gsi.go.jp/xyz/'+u])
with C.ThreadPoolExecutor(4) as e: list(e.map(g,jobs))
