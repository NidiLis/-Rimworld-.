from pathlib import Path
import xml.etree.ElementTree as E
from PIL import Image, ImageDraw
root=Path(__file__).resolve().parents[1]
p=root/'Defs/Genes.xml'; t=E.parse(p)
for d in t.getroot():
 if d.findtext('defName')=='CF_Necron':
  g=d.find('genes')
  for n in list(g):
   if n.text=='Eyes_Red': g.remove(n)
E.indent(t,space='  '); t.write(p,encoding='utf-8',xml_declaration=True)
# Provisional hand-drawn pixel sprites; neutral colors for mechanical body.
for race in ['Necron','Ork','Grot']:
 for direction in ['south','east','north']:
  im=Image.new('RGBA',(128,128)); d=ImageDraw.Draw(im)
  edge='#222829'; metal='#87928e'; light='#c4cec7'; dark='#48534f'; green='#83ef9a'
  def poly(points,fill): d.polygon(points,fill=fill,outline=edge,width=2)
  if race=='Necron':
   if direction=='east':
    poly([(51,32),(74,34),(83,47),(75,69),(72,88),(52,88),(47,70),(44,46)],metal)
    for y in [45,54,63]: poly([(49,y),(77,y-3),(75,y+3),(51,y+5)],light)
   else:
    poly([(45,32),(83,32),(91,43),(83,65),(73,73),(75,87),(53,87),(55,73),(45,65),(37,43)],metal)
    for y in [44,53,62]:
     poly([(44,y),(61,y+4),(61,y+8),(46,y+5)],light); poly([(84,y),(67,y+4),(67,y+8),(82,y+5)],light)
    d.rectangle((61,39,67,76),fill=dark)
    if direction=='south': d.ellipse((59,45,69,55),fill=green,outline=edge,width=2)
   poly([(52,82),(76,82),(80,94),(72,101),(56,101),(48,94)],dark)
  else:
   w=34 if race=='Ork' else 17; skin='#708b42' if race=='Ork' else '#8b9b52'; shade='#4c6430'; hi='#a0b66a'
   if direction=='east': w=int(w*.72)
   poly([(64-w,40),(64-w+8,31),(64+w-8,31),(64+w,40),(64+w-5,61),(77,77),(78,96),(50,96),(51,77),(64-w+5,61)],skin)
   if direction!='east':
    poly([(64-w+5,43),(61,39),(61,58),(64-w+10,58)],hi); poly([(64+w-5,43),(67,39),(67,58),(64+w-10,58)],hi)
   d.line((64,59,64,78),fill=shade,width=3)
   poly([(51,79),(77,79),(78,96),(50,96)],shade)
  path=root/f'Textures/Cinder/Bodies/{race}_{direction}.png'; path.parent.mkdir(parents=True,exist_ok=True); im.save(path)
# Narrow existing head art, retain original canvas and alignment.
for p in (root/'Textures/Cinder/Heads').glob('Necron_*.png'):
 im=Image.open(p).convert('RGBA'); b=im.getbbox(); crop=im.crop(b); crop=crop.resize((round(crop.width*.78),crop.height),Image.Resampling.NEAREST); out=Image.new('RGBA',im.size); out.paste(crop,((b[0]+b[2]-crop.width)//2,b[1])); out.save(p)
