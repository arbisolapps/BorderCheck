import cv2, numpy as np, sys
cap=cv2.VideoCapture(sys.argv[1]); fps=cap.get(cv2.CAP_PROP_FPS) or 30; fr=[]
while True:
    ok,f=cap.read()
    if not ok: break
    fr.append(cv2.resize(cv2.cvtColor(f,cv2.COLOR_BGR2GRAY),(600,270),interpolation=cv2.INTER_AREA).astype(np.float32))
a=np.stack(fr); motion=np.abs(np.diff(a,axis=0)).mean(axis=(1,2))
# a frame pair is "static camera" when the whole-frame change is small (rain and the driving car still move)
static=motion<2.0
runs=[];s=None
for i,v in enumerate(list(static)+[False]):
    if v and s is None: s=i
    if not v and s is not None:
        if i-s>=int(fps*0.8): runs.append((s,i))
        s=None
g=a[:,167:,:]; dd=np.diff(g,axis=0)
flip=(np.abs(dd[:-1])>20)&(np.abs(dd[1:])>20)&(np.sign(dd[:-1])!=np.sign(dd[1:]))
per=flip.sum(axis=(1,2))
print(f'{sys.argv[1]}: {len(fr)} frames at {fps:.0f} fps, {len(runs)} static stretches')
for s,e in runs:
    seg=per[s:max(s+1,e-1)]
    hot=(flip[s:max(s+1,e-1)].mean(axis=0)>0.1).sum()
    print(f'  frames {s}-{e}: flicker px/frame mean {seg.mean():.0f} max {seg.max()}  persistent hot px {hot}')
