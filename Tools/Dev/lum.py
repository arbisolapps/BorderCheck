"""Brightness and colour stats for review shots.

Usage: python Tools/Dev/lum.py <shot dir> <shot name without .png> [...]
Prints median luma, p10, p90, share below 30/255, mean saturation and R/B.
"""
import sys, numpy as np
from PIL import Image
def stats(path, crop=None):
    im=Image.open(path).convert('RGB')
    if crop:
        w,h=im.size; im=im.crop((int(crop[0]*w),int(crop[1]*h),int(crop[2]*w),int(crop[3]*h)))
    a=np.asarray(im).astype(float)/255
    lum=0.2126*a[...,0]+0.7152*a[...,1]+0.0722*a[...,2]
    mx=a.max(-1); mn=a.min(-1); sat=np.where(mx>0,(mx-mn)/np.maximum(mx,1e-6),0)
    return f"med {np.median(lum)*255:5.1f} p10 {np.percentile(lum,10)*255:5.1f} p90 {np.percentile(lum,90)*255:5.1f} dark {np.mean(lum<30/255)*100:4.1f}% sat {sat.mean():.2f} R/B {a[...,0].mean()/a[...,2].mean():.2f}"
d=sys.argv[1]
for n in sys.argv[2:]:
    print(f"{n[:26]:26s}", stats(f"{d}/{n}.png"))
