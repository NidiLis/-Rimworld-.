"""Apply 0.2.3 XML changes and generate provisional Necron head sprites."""
from pathlib import Path
import xml.etree.ElementTree as E
from PIL import Image, ImageDraw
root=Path(__file__).resolve().parents[1]
def save(tree,path):
 E.indent(tree,space='  '); tree.write(path,encoding='utf-8',xml_declaration=True)
def setval(d,k,v):
 n=d.find(k)
 if n is None: n=E.SubElement(d,k)
 n.text=v
p=root/'Defs/Factions.xml'; t=E.parse(p)
marine={'CF_Marine','CF_Angels','CF_Wolves','CF_Fists','CF_Salamanders','CF_Raven','CF_Iron','CF_Scars','CF_First','CF_Grey','CF_Chaos','CF_Khorne','CF_Nurgle','CF_Tzeentch','CF_Slaanesh','CF_Rubric','CF_Word','CF_Night','CF_Warrior','CF_Alpha'}
counts=[0,0,0]
for d in t.getroot().findall('PawnKindDef'):
 ids={n.tag for n in d.findall('xenotypeSet/xenotypeChances/*')}
 if ids and all(x in marine or x.endswith('Primaris') for x in ids):
  setval(d,'fixedGender','Male'); setval(d,'minGenerationAge','18'); counts[0]+=1
 elif ids=={'CF_Sister'}:
  setval(d,'fixedGender','Female'); counts[1]+=1
 elif ids=={'CF_Necron'}:
  setval(d,'minGenerationAge','18'); counts[2]+=1
save(t,p)
p=root/'Defs/OrkoidHeads.xml'; t=E.parse(p)
for d in t.getroot():
 name=d.findtext('defName'); req=d.find('requiredGenes')
 if req is None: req=E.SubElement(d,'requiredGenes')
 req.clear(); E.SubElement(req,'li').text={'CF_GrotHead':'CF_GrotGene','CF_OrkHead':'CF_OrkGene','CF_NecronHead':'CF_NecronGene'}[name]
if not any(d.findtext('defName')=='CF_NecronHead' for d in t.getroot()):
 d=E.SubElement(t.getroot(),'HeadTypeDef')
 for k,v in [('defName','CF_NecronHead'),('label','череп некрона'),('graphicPath','Cinder/Heads/Necron'),('gender','None')]: setval(d,k,v)
 E.SubElement(E.SubElement(d,'requiredGenes'),'li').text='CF_NecronGene'
save(t,p)
p=root/'Defs/Genes.xml'; t=E.parse(p)
for d in t.getroot():
 if d.findtext('defName')=='CF_NecronGene':
  n=d.find('forcedHeadTypes')
  if n is None: n=E.SubElement(d,'forcedHeadTypes')
  n.clear(); E.SubElement(n,'li').text='CF_NecronHead'
 if d.findtext('defName') in {'CF_NecronGene','CF_Necron'}:
  for n in d.findall('description')+d.findall('descriptionShort'):
   n.text=n.text.replace('отсутствие биологических потребностей и реанимация ещё не реализованы','пища и сон отключены; металлическая анатомия и реанимация ещё не реализованы')
save(t,p)
# Draw at 128px, aligned with existing head canvas. Neutral grey metal, luminous green optics.
for direction in ('south','east','north'):
 im=Image.new('RGBA',(128,128)); d=ImageDraw.Draw(im)
 edge='#20272a'; metal='#929d9e'; light='#c4ceca'; dark='#515e60'; black='#202a2a'; green='#75f4a0'
 def poly(points,fill): d.polygon(points,fill=fill,outline=edge,width=3)
 if direction=='south':
  poly([(37,34),(90,34),(101,48),(96,72),(83,81),(80,96),(48,96),(45,81),(32,72),(27,48)],metal)
  poly([(36,42),(62,38),(91,42),(87,54),(65,50),(41,54)],light)
  poly([(35,55),(58,58),(55,68),(39,65)],black); poly([(70,58),(93,55),(89,65),(73,68)],black)
  d.line([(40,60),(54,62)],fill=green,width=4); d.line([(74,62),(88,60)],fill=green,width=4)
  poly([(64,63),(57,76),(71,76)],dark); poly([(48,80),(80,80),(76,92),(52,92)],dark)
  for x in range(53,78,6): d.line((x,82,x,91),fill=light,width=2)
 elif direction=='east':
  poly([(35,35),(76,33),(92,44),(98,57),(89,67),(93,76),(81,80),(78,96),(50,96),(45,81),(32,70),(28,49)],metal)
  poly([(37,42),(75,39),(87,49),(67,52),(39,54)],light)
  poly([(66,55),(92,54),(87,65),(70,67)],black); d.line((72,60,87,59),fill=green,width=4)
  poly([(75,73),(90,76),(80,84),(77,92),(60,92),(61,80)],dark)
  d.ellipse((35,56,52,73),fill=dark,outline=edge,width=3)
 else:
  poly([(37,34),(90,34),(101,49),(95,73),(82,84),(80,96),(48,96),(46,84),(33,73),(27,49)],metal)
  poly([(43,40),(85,40),(92,56),(82,74),(46,74),(36,56)],light)
  d.line((64,40,64,75),fill=dark,width=4); poly([(49,78),(79,78),(76,94),(52,94)],dark)
 im.save(root/f'Textures/Cinder/Heads/Necron_{direction}.png')
print('male, female, necron adult kinds:',counts)
