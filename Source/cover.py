from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import random,math
root=Path(__file__).resolve().parents[1]
rng=random.Random(408)
im=Image.new('RGB',(960,540),'#12151e')
d=ImageDraw.Draw(im)
for i in range(1100):
    x,y=rng.randrange(960),rng.randrange(540)
    d.point((x,y),rng.choice(['#865d46','#404350','#75737c']))
for r in range(337,268,-1):
    d.ellipse((775-r,275-r,775+r,275+r),fill=(int(27+(337-r)*2.8),int(24+(337-r)*.96),32))
for r in range(268,0,-1):
    d.ellipse((775-r,275-r,775+r,275+r),fill=(int(45+(r/268)**18*195),int(27+(r/268)**20*125),int(32+(r/268)**12*40)))
for j in range(90):
    y=rng.randint(10,520)
    x=775-math.sqrt(268**2-(y-275)**2)
    d.line((x+10,y,rng.randrange(int(x+10),961),y),'#432729',rng.randint(1,3))
for layer,c in enumerate(['#431f23','#261c24','#11141b']):
    for x in range(0,965,18):
        y=int(380+layer*55+rng.randint(-38,32)-max(0,x-500)/5)
        d.rectangle((x,y,x+19,540),c)
        if rng.random()<.3:
            d.polygon([(x,y),(x+8,y-rng.randrange(40,108)),(x+16,y)],c)
        for t in range(4):
            d.rectangle((x+6,y+9+t*14,x+8,y+13+t*14),'#a04f32')
def label(x,y,t,size,color,font='impact'):
    d.text((x,y),t,font=ImageFont.truetype('C:/Windows/Fonts/'+font+'.ttf',size),fill=color,anchor='lt')
d.rectangle((0,0,14,540),'#de8848')
label(53,61,'WARHAMMER  40,000',29,'#e79559','consolab')
label(50,119,'ПЕПЕЛЬНЫЙ',86,'#fcf0d7')
label(48,215,'РУБЕЖ',114,'#fcf0d7')
d.line((55,365,415,365),'#ce7c49',3)
label(55,397,'RIMWORLD    /    BIOTECH',24,'#edcc9d','consolab')
for i,name in enumerate(['Marine','Ork','Tau','Eldar','Necron','Chaos']):
    tile=Image.open(root/'Textures/Cinder'/(name+'.png')).resize((58,58))
    im.paste(tile,(54+65*i,448),tile)
tile=Image.open(root/'Textures/Cinder/Marine.png').resize((256,256),Image.Resampling.NEAREST)
im.paste(tile,(642,95),tile)
im.save(root/'About/Preview.png')
im.resize((480,270)).save(root.parent/'.build/cover.png')
