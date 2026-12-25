import mapbox_vector_tile as mv,glob,json,math,collections
Z=16;R=6378137.0
def tiles(): return [tuple(map(int,f.split('/')[-1][:-4].split('_'))) for f in glob.glob('t/*.pbf')]
def ll(x,y): n=2**Z; return x/n*360-180, math.degrees(math.atan(math.sinh(math.pi*(1-2*y/n))))
def layers():
    for (x,y) in tiles(): yield x,y,mv.decode(open(f't/{x}_{y}.pbf','rb').read(),default_options={'y_coord_down':True})
def roads():
    seen={}
    for f in glob.glob('t/*.json'):
        for e in json.load(open(f))['features']:
            k=e['properties']['rID'];g=e['geometry'];
            for i,l in enumerate([g['coordinates']] if g['type']=='LineString' else g['coordinates']):
                seen.setdefault((k,round(l[0][0],6),round(l[0][1],6),round(l[-1][0],6)),(e['properties'],l))
    return list(seen.values())
