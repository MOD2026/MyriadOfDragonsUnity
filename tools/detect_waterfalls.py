# CR-195c/d: finds white-water FALLS in BareLandBase3D, drops fog and river rapids, keeps only falls visible at the default camera.
# Fall test: vertical streaks (bright, low saturation), >= 20% very bright pixels and horizontal gradient >= vertical (streaky, not foam or mist).
import json, numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
src='Assets/Resources/UI/Empire/BareLandBase3D.png'; out='artifacts/waterfall_detect/'
# default camera: the SceneArt rect measured from the Empire capture (rects.txt): art (0,0)-(1920,1080) -> screen (-336,30)-(2256,1488)
SX0,SY0,K=-336.0,30.0,1.35
HUD=[('Events tile',1737,115,1890,340),('Quests tile',0,250,185,418),('Shop tile',0,720,185,885),('Menu',50,940,175,990),('top strip',0,0,1920,100),('bottom bar',0,1000,1920,1080)]
im=Image.open(src).convert('RGB'); a=np.asarray(im).astype(float)/255; H,W=a.shape[:2]
mx=a.max(2); mn=a.min(2); sat=(mx-mn)/np.maximum(mx,1e-6)
gy=np.abs(np.diff(mx,axis=0)); gx=np.abs(np.diff(mx,axis=1))
def iou(p,q):
    ix=max(0,min(p[2],q[2])-max(p[0],q[0])); iy=max(0,min(p[3],q[3])-max(p[1],q[1])); i=ix*iy
    return i/max(1,(p[2]-p[0])*(p[3]-p[1])+(q[2]-q[0])*(q[3]-q[1])-i)
cands=[]
for thr,st in ((0.72,0.25),(0.62,0.32)):   # strict pass first (separates a fall from the mist around it), then a looser one for fainter falls
    m=(mx>thr)&(sat<st)
    m=ndi.binary_opening(m,structure=np.ones((10,1)))
    m=ndi.binary_closing(m,structure=np.ones((25,13)))
    m=ndi.binary_opening(m,structure=np.ones((6,3)))
    lab,n=ndi.label(m)
    for i,s in enumerate(ndi.find_objects(lab),1):
        y0,y1,x0,x1=s[0].start,s[0].stop,s[1].start,s[1].stop; w=x1-x0; h=y1-y0
        area=int((lab[s]==i).sum())
        if area<900 or h<0.9*w: continue
        if any(iou([x0,y0,x1,y1],c['art'])>0.25 for c in cands): continue
        bright=float((mx[y0:y1,x0:x1]>0.85).mean()); streak=float(gx[y0:y1-1,x0:x1-1].mean()/max(gy[y0:y1-1,x0:x1-1].mean(),1e-6))
        sx0,sy0=SX0+K*x0,SY0+K*y0; sx1,sy1=SX0+K*x1,SY0+K*y1; cx,cy=(sx0+sx1)/2,(sy0+sy1)/2
        why=None
        if bright<0.20 or streak<0.95: why='not a fall (fog or river rapids: bright %.2f, streak %.2f)'%(bright,streak)
        elif not (0<=cx<=1920 and 130<=cy<=1000): why='centre off screen at the default camera (%d,%d)'%(cx,cy)
        else:
            for nme,hx0,hy0,hx1,hy1 in HUD:
                if hx0<=cx<=hx1 and hy0<=cy<=hy1: why='centre under '+nme
        cands.append(dict(art=[x0,y0,x1,y1],area=area,bright=round(bright,2),streak=round(streak,2),screen=[int(sx0),int(sy0),int(sx1),int(sy1)],kept=why is None,why=why))
cands.sort(key=lambda r:-r['area'])
kept=[c for c in cands if c['kept']][:3]
# a fall is often cut in two by the mist: join a bright fragment directly above/below a kept fall (same column), then trim the clip to the part that is visible and clear of the HUD
for k in kept:
    for d in cands:
        if d is k or d['kept'] or d['bright']<0.30: continue
        ox=min(k['art'][2],d['art'][2])-max(k['art'][0],d['art'][0])
        gap=max(d['art'][1]-k['art'][3],k['art'][1]-d['art'][3])
        if ox>=0.3*min(k['art'][2]-k['art'][0],d['art'][2]-d['art'][0]) and gap<=15:
            k['art']=[min(k['art'][0],d['art'][0]),min(k['art'][1],d['art'][1]),max(k['art'][2],d['art'][2]),max(k['art'][3],d['art'][3])]; d['why']='joined into the fall above'
    x0,y0,x1,y1=k['art']
    for nme,hx0,hy0,hx1,hy1 in HUD:       # trim art edges that sit under a HUD block (HUD in screen px -> art px)
        ax0,ay0,ax1,ay1=(hx0-SX0)/K,(hy0-SY0)/K,(hx1-SX0)/K,(hy1-SY0)/K
        if ax0<x1<=ax1+300 and ax0>x0 and ay0<y1 and ay1>y0: x1=min(x1,int(ax0))
        if ay1>y0 and ay1<y1 and ax0<x1 and ax1>x0 and hy0<=0: y0=max(y0,int(ay1)+1)
    k['art']=[x0,y0,x1,y1]; k['screen']=[int(SX0+K*x0),int(SY0+K*y0),int(SX0+K*x1),int(SY0+K*y1)]
    print('kept (joined and trimmed to the visible part):',k['art'],k['screen'])
for c in cands: print(('KEEP ' if c['kept'] else 'drop '),c['art'],c['screen'],c['why'] or '')
ov=im.copy(); d=ImageDraw.Draw(ov)
for c in cands: d.rectangle(c['art'],outline=(0,255,0) if c['kept'] else ((255,160,0) if 'off screen' in (c['why'] or '') else (255,0,0)),width=3)
ov.save(out+'overlay.png')
json.dump([dict(rect=[round(c['art'][0]/W,4),round(c['art'][1]/H,4),round(c['art'][2]/W,4),round(c['art'][3]/H,4)],source='detected: tools/detect_waterfalls.py (area %d px)'%c['area']) for c in kept],open(out+'rects.json','w'),indent=1)
json.dump(cands,open(out+'candidates.json','w'),indent=1)
