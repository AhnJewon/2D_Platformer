"""Sniper (ranged Android): her weapon sprites from the NAI originals. It does NOT touch the rig.

  uv run --no-project --with numpy --with pillow python ArtSource/Characters/Sniper/Source/build_parts.py --force

 - rifle: the upper one of the two drawn in sniper_rifle_naiv5_preset_seed70212.png.
 - red bolt and muzzle flash: the player's Bolt / MuzzleFlash art recoloured.
It overwrites SniperRifle, BoltRed and MuzzleFlashRed in Assets/Weapons, so not after they were repainted.

Where the rig comes from (this script made the first version of it; that code is in git, commit 38f30c5):
 - sources/source_transparent.png: the whole figure, body_seed70201.png with the antennas of sniper_seed70201.png (concepts/),
   on a 832x1312 canvas.
 - sources/source_transparent.psd: the user's own split, one painted mask layer per part. Tools/masks_to_parts.py cuts the
   art along it into Rig/layers; the layer stack is the draw order.
 - Rig/Parts/<part>.psd (Tools/make_part_files.py --psd): what is painted on from then on. Art Sync brings it into Unity.
 - Rig/bone_layout.json: the draft skeleton, used once by PlayerRigBuilder.BuildDraftFor("Sniper").
"""
import json,os,sys
import numpy as np
from PIL import Image
if '--force' not in sys.argv: raise SystemExit(__doc__)
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(os.path.join(HERE,'../../../..'))
# rifle: the upper of the two drawn, scaled to the concept's length
q=np.array(Image.open(os.path.join(ROOT,'ArtSource/Weapons/Source/sniper_rifle_naiv5_preset_seed70212.png')).convert('RGBA'));yy,xx=np.mgrid[:q.shape[0],:q.shape[1]]
q[~((yy<414)|((xx<332)&(yy<429)))]=0;q[q[...,3]<=8]=0
rif=Image.fromarray(q);rif=rif.crop(rif.getbbox())
W_=os.path.join(ROOT,'Assets/Weapons');rif.save(os.path.join(W_,'SniperRifle.png'))
sj=os.path.join(ROOT,'ArtSource/Weapons/Sprites/sprites.json');J=json.load(open(sj,encoding='utf-8'))
J['SniperRifle']=dict(dst='Assets/Weapons/SniperRifle.png',ppu=675.556,pivot=[8.0,120.0],size=list(rif.size),flags=[],source='ArtSource/Weapons/Source/sniper_rifle_naiv5_preset_seed70212.png')
for n in('Bolt','MuzzleFlash'):
    c=np.array(Image.open(os.path.join(W_,n+'.png')).convert('RGBA'));r,g,bl=[c[...,k].astype(float) for k in range(3)];lo=np.minimum(r,np.minimum(g,bl))
    c[...,0]=np.maximum(np.maximum(r,g),bl);c[...,1]=np.clip(lo*.95+(g-lo)*.12,0,255);c[...,2]=np.clip(lo*.95+(bl-lo)*.16,0,255)
    Image.fromarray(c).save(os.path.join(W_,n+'Red.png'));e=dict(J[n]);e['dst']='Assets/Weapons/%sRed.png'%n;e['flags']=[];e['source']='Assets/Weapons/%s.png recoloured (ArtSource/Characters/Sniper/Source/build_parts.py)'%n;J[n+'Red']=e
json.dump(J,open(sj,'w',encoding='utf-8',newline='\n'),indent=1)
