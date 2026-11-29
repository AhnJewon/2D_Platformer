import json, sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
R='ArtSource/Characters/Android/Rig/layers/'; S=sys.argv[1]+'/inp/'
L=json.load(open(R+'layers.json'))['layers']; W,H=832,1216
lay={l['name'][:-4]:Image.open(R+l['file']).convert('RGBA') for l in L}
arm={'rear_arm_upper','rear_elbow'}
c=Image.new('RGBA',(W,H),(255,255,255,255))
for l in reversed(L):
    n=l['name'][:-4]
    if n not in arm: c.alpha_composite(lay[n])
# elbow placeholder ball (grey like the front elbow) under the arm, then the arm on top
d=ImageDraw.Draw(c); cx,cy,r=543,411,26
d.ellipse((cx-r,cy-r,cx+r,cy+r),fill=(150,152,165,255),outline=(30,30,40,255),width=3)
a0=np.array(lay["rear_arm_upper"])[...,3]>8
m0=Image.fromarray((a0*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5))
ImageDraw.floodfill(m0,(0,0),128)
solid=np.array(m0)!=128
fill=Image.new("RGBA",(W,H),(222,223,230,0)); fill.putalpha(Image.fromarray((solid*255).astype(np.uint8)))
c.alpha_composite(fill)
for n in ["rear_elbow","rear_arm_upper"]: c.alpha_composite(lay[n])
a=solid.copy()
a|=np.array(lay['rear_elbow'])[...,3]>8
m=Image.fromarray((a*255).astype(np.uint8))
dm=Image.new('L',(W,H),0); ImageDraw.Draw(dm).ellipse((cx-r-6,cy-r-6,cx+r+6,cy+r+6),fill=255)
m=Image.fromarray(np.maximum(np.array(m),np.array(dm))).filter(ImageFilter.MaxFilter(13))
c.convert('RGB').save(S+'src.png'); m.convert('RGB').save(S+'mask.png')
v=c.copy(); ov=Image.new('RGBA',(W,H),(255,0,0,0)); ov.putalpha(m.point(lambda x:x*90//255)); v.alpha_composite(ov)
v.crop((380,200,680,500)).resize((600,600)).save(S+'preview.png')
