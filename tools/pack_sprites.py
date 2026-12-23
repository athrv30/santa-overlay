import cv2,json,numpy as np,glob
D='../sprites/'; import os; os.makedirs(D,exist_ok=True); L=[]
for n in 'shovel deer rudolph sleigh scaffold truck cheer fail nap cocoa hit gift'.split():
    m=json.load(open(f'out/{n}.json')); F=[cv2.imread(f,-1) for f in sorted(glob.glob(f'out/{n}_*.png'))]; assert len(F)==m['n'],n
    A=np.max([f[...,3] for f in F],0)>3; y=np.where(A.any(1))[0]; x=np.where(A.any(0))[0]; x0,x1,y0,y1=x[0],x[-1]+1,y[0],y[-1]+1
    strip=np.vstack([f[y0:y1,x0:x1] for f in F])
    def out(name,im):
        cv2.imwrite(D+name+'.png',im,[cv2.IMWRITE_PNG_COMPRESSION,9])
        L.append(' '.join(map(str,[name,m['n'],m['ppu'],round(m['origin'][0]-x0,2),round(m['origin'][1]-y0,2)]+[f"{k}={v[0]-x0:.2f}={v[1]-y0:.2f}" for k,v in m['marks'].items()])))
    out(n,strip)
    if n=='deer': d=strip.copy(); d[...,:3]=(d[...,:3]*.66).astype('uint8'); out('deerfar',d)
open(D+'sprites.txt','w').write('\n'.join(L)); print('\n'.join(L))
