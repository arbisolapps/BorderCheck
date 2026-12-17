param([string]$Tier = "high")
# Cold-launch the showcase tour at a quality tier, record 12 s, pull the video and a screenshot,
# then print mean brightness, a ground flicker score and the FPS lines from logcat.
. "$PSScriptRoot\common.ps1"
$out = $BcDeviceOut
Start-BcApp "-showcase -qualityTier $Tier"
Start-Sleep 14
& $adb shell screencap -p /sdcard/bc_shot.png
& $adb pull /sdcard/bc_shot.png "$out\shot_$Tier.png" | Out-Null
& $adb shell screenrecord --time-limit 12 /sdcard/bc_rec.mp4
& $adb pull /sdcard/bc_rec.mp4 "$out\rec_$Tier.mp4" | Out-Null
(& $adb logcat -d -s Unity | Select-String "FPS avg|Quality tier" | Select-Object -Last 4 | ForEach-Object Line) -join "`n"
& python -I -X utf8 -c "
import cv2, numpy as np
from PIL import Image
im=np.asarray(Image.open(r'$out\shot_$Tier.png').convert('L'),dtype=np.float32)
h,w=im.shape
cols=np.where(im.mean(axis=0)>3)[0]
print(f'screenshot {w}x{h} mean {im.mean():.1f}; lit columns {cols.min() if len(cols) else -1}-{cols.max() if len(cols) else -1}')
cap=cv2.VideoCapture(r'$out\rec_$Tier.mp4'); fr=[]
while True:
    ok,f=cap.read()
    if not ok: break
    fr.append(cv2.cvtColor(f,cv2.COLOR_BGR2GRAY).astype(np.float32))
if len(fr)<3: print('video frames',len(fr)); raise SystemExit
a=np.stack(fr); H=a.shape[1]
g=a[:, int(H*0.62):, :]  # lower part of the frame: road and ground
d=np.abs(np.diff(g,axis=0))
# flicker = pixels that jump >25 luma and jump back next frame (not rain streaks moving)
flip=((d[:-1]>25)&(d[1:]>25)&(np.sign(np.diff(g,axis=0)[:-1])!=np.sign(np.diff(g,axis=0)[1:])))
print(f'video frames {len(fr)}; ground flicker pixels per frame {flip.sum(axis=(1,2)).mean():.0f} of {g.shape[1]*g.shape[2]}; worst frame {flip.sum(axis=(1,2)).max()}')
"
