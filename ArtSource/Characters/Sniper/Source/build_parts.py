"""Sniper (ranged Android): NAI originals -> rig parts, bone layout and weapon sprites. First build only.

  uv run --no-project --with numpy --with pillow --with scipy python ArtSource/Characters/Sniper/Source/build_parts.py --force
  uv run --no-project --with numpy --with pillow python Tools/build_psb.py <Rig/layers> Assets/Characters/Sniper/Sniper.psb \
      --order <Rig/layer_order.json> --bounds <Rig/layer_bounds.json>

Once the parts are repainted in Rig/Parts/*.xcf this must not be run again (it rewrites Rig/layers and the layout).
 - body: concepts/body_seed70201.png (NAI V5 + wiki preset, no gun). The antennas and ear units are cut from the chosen
   concept, sniper_seed70201.png (same seed). The canvas is 832x1312: 92 px were added on top for the antennas.
 - every part is art pixels cut along the drawn outlines (polygons below), with a small margin under its neighbours.
 - not in the art, added here: the near thigh behind the hand, the head under the side lock, and the whole far arm
   (the near arm's parts in the far side's shade; the art hides the far shoulder behind the torso).
 - rifle: the upper one of the two drawn in sniper_rifle_naiv5_preset_seed70212.png.
 - red bolt and muzzle flash: the player's Bolt / MuzzleFlash art recoloured.
"""
import json,math,os,sys
import numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage
if '--force' not in sys.argv: raise SystemExit(__doc__)
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(os.path.join(HERE,'../../../..'))
sys.path.insert(0,os.path.join(ROOT,'Tools'))
P=os.path.join(HERE,'concepts','')
RIG=os.path.join(HERE,'..','Rig')
H=1312;OY=92
def poly(im,pts,s=4):
    m=Image.new('L',(im.width*s,im.height*s),0);ImageDraw.Draw(m).polygon([(x*s,y*s) for x,y in pts],fill=255)
    m=m.resize(im.size,Image.BOX);o=im.copy();o.putalpha(Image.fromarray((np.asarray(im.getchannel('A')).astype(int)*np.asarray(m)//255).astype('uint8')));return o
c=Image.open(P+'sniper_seed70201.png').convert('RGBA')
near=poly(c,[(224,0),(245,0),(263,26),(308,96),(337,142),(338,176),(332,180),(336,190),(346,199),(348,205),(348,237),(338,244),(324,247),(308,243),(297,232),(292,217),(297,202),(308,191),(309,177),(301,174),(296,158),(282,133),(279,112),(260,78)])
far=poly(c,[(276,3),(297,3),(347,111),(335,125),(316,118),(300,72)])
b=Image.open(P+'body_seed70201.png').convert('RGBA')
def put(im,dx,dy):
    o=Image.new('RGBA',(832,H));o.paste(im,(dx,dy));return o
near=put(near,111,-86+OY);far=put(far,111,-86+OY)
a=np.array(put(b,0,OY));a[a[...,3]<=8]=0
body=Image.fromarray(a)
# front lock sits in front of the ear disc
b=np.array(body);A=b[...,3]>0
_s=b[...,3]>=235;_,(jy,jx)=ndimage.distance_transform_edt(~_s,return_indices=True);b[...,:3]=np.where(A[...,None],b[jy,jx,:3],0)  # edge pixels take the outline's colour (white matte)
def M(p,s=1):
    m=Image.new('L',(832,H),0);ImageDraw.Draw(m).polygon(p,fill=255);return np.asarray(m)>0
def C(x,y,r): return M([(x+r*math.cos(t/20*math.pi),y+r*math.sin(t/20*math.pi)) for t in range(40)])
Z={}
Z['front_arm_upper']=M([(385,332),(432,332),(441,352),(440,368),(429,376),(433,392),(437,402),(434,425),(421,455),(421,486),(425,490),(422,500),(402,500),(398,505),(388,503),(383,494),(372,490),(362,498),(361,482),(374,455),(372,405),(372,360)])
Z['front_arm_lower']=M([(354,526),(366,540),(384,540),(398,531),(404,541),(426,526),(428,545),(420,560),(419,600),(407,640),(406,690),(398,676),(386,686),(372,672),(360,672),(354,690),(348,670),(354,620),(344,580),(348,550)])
Z['front_elbow']=M([(359,500),(372,486),(384,490),(392,502),(422,496),(425,515),(422,542),(400,542),(395,532),(378,542),(360,535)])
Z['front_hand']=M([(353,674),(372,668),(386,686),(398,674),(409,682),(409,702),(417,745),(417,787),(400,788),(396,765),(396,745),(388,742),(387,790),(396,815),(390,825),(360,802),(343,775),(335,748),(346,700)])
Z['side_lock']=M([(476,121),(463,150),(457,200),(457,260),(460,331),(475,337),(490,340),(499,356),(503,350),(496,300),(493,260),(492,205),(496,160),(509,124)])
Z['head_base']=M([(400,128),(425,110),(460,104),(520,106),(575,130),(596,180),(596,246),(578,246),(568,241),(553,266),(546,280),(528,294),(515,304),(488,294),(488,262),(460,264),(430,268),(415,258),(395,240),(374,205),(376,185),(384,162),(392,145)])|M([(393,292),(393,262),(432,258),(428,268),(405,278),(402,292)])
Z['neck_base']=M([(426,262),(462,262),(462,284),(426,284)])
Z['far_lock']=M([(562,236),(572,240),(572,374),(558,374),(536,352),(527,350),(526,284),(545,278)])
Z['ponytail']=M([(0,80),(360,82),(388,100),(404,126),(390,158),(380,178),(355,220),(353,330),(350,480),(338,600),(330,860),(0,860)])
Z['front_leg_upper']=M([(396,630),(412,640),(425,651),(455,650),(470,617),(497,622),(500,645),(518,655),(516,700),(502,770),(474,830),(465,842),(465,872),(456,864),(453,848),(440,838),(410,879),(405,862),(395,850),(375,857),(368,845),(381,818),(384,780),(396,700)])
Z['front_foot']=M([(331,1160),(340,1185),(352,1190),(374,1174),(390,1183),(402,1188),(403,1163),(428,1195),(441,1268),(456,1283),(484,1297),(482,1312),(300,1312),(300,1200)])
Z['front_leg_lower']=M([(438,852),(450,866),(456,845),(466,870),(458,900),(430,955),(428,1000),(407,1060),(406,1125),(409,1150),(400,1134),(380,1132),(368,1150),(356,1150),(345,1134),(332,1157),(325,1148),(340,1110),(338,1050),(323,980),(325,955),(365,893),(385,905),(403,905),(407,880)])
Z['front_knee']=C(388,876,27)
Z['front_ankle']=M([(332,1158),(345,1131),(358,1150),(368,1152),(382,1130),(404,1130),(408,1160),(404,1186),(378,1182),(372,1176),(350,1190),(333,1178)])
Z['torso_top']=M([(388,300),(426,280),(462,280),(500,325),(550,340),(562,374),(602,400),(602,440),(573,447),(571,466),(561,482),(560,455),(545,443),(533,446),(528,462),(518,475),(500,486),(470,488),(455,480),(422,447),(427,420),(432,395),(428,375),(440,360),(436,338),(388,340)])
Z['pelvis']=M([(413,560),(415,540),(455,498),(482,498),(512,516),(560,518),(572,545),(575,572),(580,588),(584,621),(570,622),(566,640),(550,655),(548,664),(540,674),(520,678),(512,655),(500,640),(497,622),(470,616),(460,640),(455,650),(425,652),(410,642),(404,610),(413,580)])
Z['torso_bottom']=M([(455,484),(466,478),(500,482),(520,472),(533,448),(560,448),(558,520),(558,560),(500,560),(455,520)])
Z['rear_leg_upper']=M([(516,655),(548,662),(566,640),(572,620),(585,621),(591,650),(596,700),(577,780),(561,840),(560,870),(548,865),(548,845),(533,845),(508,887),(503,872),(495,862),(475,868),(465,860),(470,815),(488,785),(510,700)])
Z['rear_foot']=M([(452,1141),(462,1160),(478,1172),(505,1167),(522,1158),(537,1170),(557,1240),(608,1280),(605,1300),(500,1300),(475,1292),(450,1292),(422,1200),(422,1170)])
Z['rear_leg_lower']=M([(533,856),(545,868),(552,860),(562,890),(535,950),(532,1000),(519,1060),(522,1095),(535,1125),(524,1145),(518,1122),(512,1122),(500,1143),(490,1140),(478,1118),(462,1126),(458,1146),(444,1135),(454,1090),(448,1040),(437,990),(437,955),(463,903),(480,917),(500,916),(506,905),(506,888)])
Z['rear_knee']=C(486,890,27)
Z['rear_ankle']=M([(458,1135),(468,1118),(480,1118),(494,1143),(510,1128),(527,1130),(531,1150),(522,1165),(508,1168),(480,1172),(460,1157)])
order=list(Z)
taken=np.zeros((H,832),bool);own={}
# far arm of the art is not used (copied from the near arm below)
fararm=M([(562,478),(582,480),(600,520),(640,620),(690,700),(690,830),(595,830),(594,660),(580,560),(562,520)])&~Z['torso_top']&~Z['pelvis']&~Z['rear_leg_upper']
lab=np.full((H,832),-1)
for i,n in enumerate(order):
    m=Z[n]&A&~taken&~fararm;own[n]=m;taken|=m;lab[m]=i
un=A&~taken&~fararm
print('uncovered',un.sum())
_,(iy,ix)=ndimage.distance_transform_edt(lab<0,return_indices=True)
for i,n in enumerate(order): own[n]|=un&(lab[iy,ix]==i)
PAD={'torso_bottom':40,'neck_base':14,'torso_top':10}
out={}
for n in order:
    p=PAD.get(n,5);m=own[n]|(ndimage.binary_dilation(own[n],iterations=p)&Z[n]&A)
    if n=='front_leg_upper': m&=~(ndimage.binary_dilation(own['front_hand']|own['front_arm_lower'],iterations=2))
    if n in('torso_top','pelvis','torso_bottom','rear_leg_upper'): m&=~fararm
    im=b.copy();im[...,3]=np.where(m,b[...,3],0);out[n]=im
# neck reaches up under the head, torso_bottom under the pelvis: art already there
def paste(n,im): out[n]=im
near=np.array(near);near[:,458:,3]=0;far=np.array(far)
out['front_antenna']=near;out['rear_antenna']=far
# visor on its own (glint); the head keeps the same pixels under it
v=M([(491,206),(506,210),(520,212),(535,216),(555,224),(572,234),(566,247),(550,266),(540,258),(535,252),(520,258),(505,252),(491,248)])
r,g,bl=[b[...,k].astype(int) for k in range(3)]
vis=v&(r>70)&(r>g*1.6)&(r>bl*1.6);vis=ndimage.binary_closing(vis,iterations=2)&v&A
im=b.copy();im[...,3]=np.where(vis,b[...,3],0);out['eyes']=im
# head under the side lock
hd=Image.new('RGBA',(832,H));d=ImageDraw.Draw(hd)
d.polygon([(476,121),(509,124),(496,160),(497,212),(455,212),(457,160)],fill=(246,247,250,255));d.rectangle([462,210,497,250],fill=(150,22,14,255));d.polygon([(455,250),(497,250),(497,290),(462,262)],fill=(214,219,224,255))
hd.alpha_composite(Image.fromarray(out['head_base']));out['head_base']=np.array(hd)
# thigh behind the hand and forearm: filled with the thigh's own shade and outline
t=Image.fromarray(out['front_leg_upper']);S=4
f=Image.new('RGBA',(832*S,H*S));d=ImageDraw.Draw(f)
edge=[(404,622),(401,660),(399,700),(394,745),(388,785),(381,820)]
P_=lambda L:[(x*S,y*S) for x,y in L]
d.polygon(P_(edge+[(400,850),(430,840),(430,650),(420,640)]),fill=(250,250,254,255))
d.polygon(P_(edge+[(392,830),(405,790),(411,745),(414,700),(414,655),(412,640)]),fill=(214,222,226,255))
d.line(P_(edge),fill=(8,8,12,255),width=4*S,joint='curve')
f=f.resize((832,H),Image.BOX);f.alpha_composite(t);out['front_leg_upper']=np.array(f)
# far arm: the near arm's parts in the art's far-side shade
def shade(im):
    o=im.copy();c=o[...,:3].astype(float);k=c/255;tint=np.array([140,150,163.]);o[...,:3]=np.clip(k**1.15*tint,0,255);return o
DX,DY=135,4
for s in ('arm_upper','elbow','arm_lower','hand'):
    o=np.zeros_like(b);src=shade(out['front_'+s]);o[DY:,DX:]=src[:-DY,:-DX];out['rear_'+s]=o
# part names must differ from bone names: Unity renames a bone that shares one (head -> head_1)
ORDER=['front_hand','front_arm_lower','front_arm_upper','front_elbow','side_lock','front_antenna','eyes','head_base','front_leg_upper','front_foot','front_leg_lower','front_knee','front_ankle','neck_base','torso_top','far_lock','pelvis','torso_bottom','rear_hand','rear_arm_lower','rear_arm_upper','rear_elbow','rear_leg_upper','rear_foot','rear_leg_lower','rear_knee','rear_ankle','ponytail','rear_antenna']
assert set(ORDER)==set(out),set(ORDER)^set(out)
# rifle: the upper of the two drawn, scaled to the concept's length
q=np.array(Image.open(os.path.join(ROOT,'ArtSource/Weapons/Source/sniper_rifle_naiv5_preset_seed70212.png')).convert('RGBA'));yy,xx=np.mgrid[:q.shape[0],:q.shape[1]]
q[~((yy<414)|((xx<332)&(yy<429)))]=0;q[q[...,3]<=8]=0
rif=Image.fromarray(q);rif=rif.crop(rif.getbbox());

os.makedirs(os.path.join(RIG,'layers'),exist_ok=True)
layers=[];bounds={}
for i,n in enumerate(ORDER):
    im=Image.fromarray(out[n]);bb=list(im.getbbox());fn='L%02d.png'%i;im.save(os.path.join(RIG,'layers',fn))
    layers.append(dict(index=i,name=n+'.png',visible=True,group=False,file=fn,bbox=bb));bounds[n]=bb
def dump(o,*p): json.dump(o,open(os.path.join(*p),'w',encoding='utf-8',newline='\n'),indent=1)
dump(dict(canvas=[832,H],layers=layers),RIG,'layers','layers.json')
dump({'_note':'Top-to-bottom draw order (front first). Names without .png.','order':ORDER},RIG,'layer_order.json')
dump({'_note':'Locked layer rects [x0, y0, x1, y1] in canvas pixels (y down); update_parts.py grows them.','bounds':bounds},RIG,'layer_bounds.json')
dump({'_note':'Inputs for Tools/update_parts.py, relative to the project root.','source':'parts','parts':'ArtSource/Characters/Sniper/Rig/Parts','pngs':'ArtSource/Characters/Sniper/Rig/layers'},RIG,'parts_source.json')
B=[('root',None,(448,1306),(448,1226)),('hip','root',(500,600),(505,540)),('waist','hip',(505,540),(500,470)),('chest','waist',(500,470),(465,335)),
('neck','chest',(445,290),(445,264)),('head','neck',(445,264),(470,115)),
('antenna_front','head',(433,226),(352,20)),('antenna_rear','head',(446,125),(400,20)),
('ponytail_1','head',(388,150),(345,215)),('ponytail_2','ponytail_1',(345,215),(290,360)),('ponytail_3','ponytail_2',(290,360),(230,540)),('ponytail_4','ponytail_3',(230,540),(185,790)),
('side_1','head',(478,125),(475,240)),('side_2','side_1',(475,240),(486,335)),('far_1','head',(552,240),(552,300)),('far_2','far_1',(552,300),(555,368)),
('arm_front_upper','chest',(405,360),(393,515)),('arm_front_lower','arm_front_upper',(393,515),(381,688)),('elbow_front','arm_front_upper',(393,515),(391,543)),('hand_front','arm_front_lower',(381,688),(370,770)),
('arm_rear_upper','chest',(540,364),(528,519)),('arm_rear_lower','arm_rear_upper',(528,519),(516,692)),('elbow_rear','arm_rear_upper',(528,519),(526,547)),('hand_rear','arm_rear_lower',(516,692),(505,774))]
for s,h,k,a,t in (('front',(440,605),(388,876),(368,1160),(455,1290)),('rear',(560,610),(485,890),(492,1148),(575,1280))):
    B+=[('leg_%s_upper'%s,'hip',h,k),('leg_%s_lower'%s,'leg_%s_upper'%s,k,a),('knee_'+s,'leg_%s_upper'%s,k,(k[0]-3,k[1]+28)),('foot_'+s,'leg_%s_lower'%s,a,t),('ankle_'+s,'leg_%s_lower'%s,a,(a[0]+16,a[1]+25))]
parts={'front_antenna':['antenna_front'],'rear_antenna':['antenna_rear'],'eyes':['head'],'head_base':['head'],'neck_base':['neck'],'side_lock':['side_1','side_2'],'far_lock':['far_1','far_2'],
 'ponytail':['ponytail_1','ponytail_2','ponytail_3','ponytail_4'],'torso_top':['chest'],'torso_bottom':['waist'],'pelvis':['hip']}
for s in('front','rear'):
    for a,b_ in(('arm_upper','arm_%s_upper'),('arm_lower','arm_%s_lower'),('elbow','elbow_%s'),('hand','hand_%s'),('leg_upper','leg_%s_upper'),('leg_lower','leg_%s_lower'),('knee','knee_%s'),('ankle','ankle_%s'),('foot','foot_%s')):
        parts[s+'_'+a]=[b_%s]
assert set(parts)==set(ORDER)
dump({'_note':'Sniper draft skeleton (832x1312, y down; the head joint -> tail). Same bone names as the Android, plus hands, antennas, a 4-bone ponytail and 2-bone locks. Tune in the Skinning Editor.',
 'bones':[dict(name=n,parent=p,head=list(h),tail=list(t)) for n,p,h,t in B],'parts':parts},RIG,'bone_layout.json')
W_=os.path.join(ROOT,'Assets/Weapons');rif.save(os.path.join(W_,'SniperRifle.png'))
sj=os.path.join(ROOT,'ArtSource/Weapons/Sprites/sprites.json');J=json.load(open(sj,encoding='utf-8'))
J['SniperRifle']=dict(dst='Assets/Weapons/SniperRifle.png',ppu=675.556,pivot=[8.0,120.0],size=list(rif.size),flags=[],source='ArtSource/Weapons/Source/sniper_rifle_naiv5_preset_seed70212.png')
for n in('Bolt','MuzzleFlash'):
    c=np.array(Image.open(os.path.join(W_,n+'.png')).convert('RGBA'));r,g,bl=[c[...,k].astype(float) for k in range(3)];lo=np.minimum(r,np.minimum(g,bl))
    c[...,0]=np.maximum(np.maximum(r,g),bl);c[...,1]=np.clip(lo*.95+(g-lo)*.12,0,255);c[...,2]=np.clip(lo*.95+(bl-lo)*.16,0,255)
    Image.fromarray(c).save(os.path.join(W_,n+'Red.png'));e=dict(J[n]);e['dst']='Assets/Weapons/%sRed.png'%n;e['flags']=[];e['source']='Assets/Weapons/%s.png recoloured (ArtSource/Characters/Sniper/Source/build_parts.py)'%n;J[n+'Red']=e
json.dump(J,open(sj,'w',encoding='utf-8',newline='\n'),indent=1)
