"""Deterministic XML and prototype icon expansion, after expansion013."""
from pathlib import Path
from copy import deepcopy
import xml.etree.ElementTree as E
from PIL import Image, ImageDraw
import math
root=Path(__file__).resolve().parents[1]
files={n:E.parse(root/'Defs'/f'{n}.xml') for n in ('Genes','Ranks','Orders','Factions')}
def get(group,key): return next(x for x in files[group].getroot() if x.findtext('defName')=='CF_'+key)
def put(x,k,v):
    n=x.find(k)
    if n is None:n=E.SubElement(x,k)
    n.text=str(v)
def stats(x,values):
    n=x.find('statOffsets'); n.clear()
    for k,v in values.items():put(n,k,v)
def genes(x,remove=(),add=()):
    n=x.find('genes')
    for a in list(n):
        if a.text in remove:n.remove(a)
    for a in add:
        if a not in [b.text for b in n]:E.SubElement(n,'li').text=a
def icon(key,color,shape):
    for suffix in ('','Gene'):
        im=Image.new('RGBA',(128,128));d=ImageDraw.Draw(im)
        d.ellipse((8,8,120,120),fill='#171a20',outline=color,width=5)
        if shape=='rage':
            d.polygon([(25,25),(52,42),(64,24),(76,42),(103,25),(94,76),(64,105),(34,76)],fill=color);d.line((43,54,85,54),fill='#171a20',width=9);d.line((64,55,64,88),fill='#171a20',width=8)
        elif shape=='rot':
            for x,y in [(64,39),(42,79),(86,79)]:d.ellipse((x-17,y-17,x+17,y+17),outline=color,width=9)
        elif shape=='change':
            d.arc((25,22,103,105),25,310,fill=color,width=12);d.polygon([(82,20),(106,24),(98,49)],fill=color);d.ellipse((52,52,76,76),fill=color)
        elif shape=='speed':
            d.ellipse((40,24,88,72),outline=color,width=9);d.line((64,70,64,103),fill=color,width=9);d.line((43,91,85,91),fill=color,width=9)
        elif shape=='air':d.polygon([(64,23),(105,89),(64,70),(23,89)],fill=color)
        elif shape=='earth':
            d.rectangle((33,43,95,85),outline=color,width=10);d.line((64,25,64,103),fill=color,width=8)
        elif shape=='water':
            d.arc((23,38,78,94),0,330,fill=color,width=9);d.arc((50,38,105,94),180,510,fill=color,width=9)
        elif shape=='ethereal':
            d.polygon([(64,20),(103,64),(64,108),(25,64)],outline=color,width=9);d.ellipse((54,54,74,74),fill=color)
        elif shape=='rubric':
            d.polygon([(30,36),(64,20),(98,36),(92,91),(64,105),(36,91)],outline=color,width=9);d.rectangle((42,53,86,66),fill=color)
        else:
            d.polygon([(64,20),(102,45),(92,92),(64,108),(36,92),(26,45)],outline=color,width=8);d.line((48,70,64,45,80,70),fill=color,width=8);d.line((48,86,64,61,80,86),fill=color,width=8)
        if suffix:d.rectangle((91,91,112,112),fill=color,outline='#171a20',width=3)
        name=key+'014'+suffix;im.save(root/'Textures'/'Cinder'/f'{name}.png');put(get('Genes',key+suffix),'iconPath','Cinder/'+name)
for key,label,color,shape,remove,add in [
('DaemonKhorne','кровавая сущность','#e34735','rage',('FireSpew',),('PsychicAbility_Deaf','Pain_Reduced')),
('DaemonNurgle','плоть разложения','#8da34d','rot',('Skin_DeepRed','FireResistant','FireSpew','Aggression_Aggressive'),('Skin_Green','Body_Fat','Immunity_SuperStrong','Pain_Reduced')),
('DaemonTzeentch','сущность перемен','#54bde7','change',('Skin_DeepRed','Aggression_Aggressive','AptitudeTerrible_Social'),('Skin_Blue','PsychicAbility_Extreme','AptitudeStrong_Intellectual')),
('DaemonSlaanesh','сущность совершенства','#dc78c7','speed',('Skin_DeepRed','FireResistant','FireSpew','Aggression_Aggressive','AptitudeTerrible_Social'),('Skin_Purple','Body_Thin','Beauty_Pretty','MoveSpeed_Quick'))]:
    put(get('Genes',key+'Gene'),'label',label);genes(get('Genes',key),remove,add);icon(key,color,shape)
for key,color,shape in [('TauEarth','#d6a64f','earth'),('TauAir','#80d7ee','air'),('TauWater','#4b8fd8','water'),('TauEthereal','#eee4b7','ethereal'),('Rubric','#e0b54d','rubric')]:icon(key,color,shape)
stats(get('Genes','TauEarthGene'),{'GeneralLaborSpeed':.18,'ResearchSpeed':.15,'ConstructionSpeed':.2})
stats(get('Genes','TauAirGene'),{'MoveSpeed':.15,'MeleeHitChance':-.15,'CarryingCapacity':-10,'MeleeDodgeChance':.08})
genes(get('Genes','TauAir'),add=('Body_Thin',))
# Keep old Primaris gene ID for saves; use it as lineage marker, add a separate shared upgrade.
base=get('Genes','MarineGene'); old=get('Genes','PrimarisGene'); upgrade=deepcopy(old)
put(upgrade,'defName','CF_PrimarisOrgans');put(upgrade,'label','органы Примарис');put(upgrade,'description','Дополнительная физиология Примарис: сухожильные спирали, Магнификат и Белизариева печь. Пока представлены только характеристиками.')
upgrade.remove(upgrade.find('exclusionTags'));stats(upgrade,{'CarryingCapacity':20,'IncomingDamageFactor':-.06,'MeleeDamageFactor':.2,'MeleeHitChance':.04,'MeleeDodgeChance':.05,'MoveSpeed':.15});files['Genes'].getroot().append(upgrade)
put(old,'label','геносемя Жиллимана (Примарис)');stats(old,{n.tag:n.text for n in base.find('statOffsets')});genes(get('Genes','Primaris'),add=('CF_PrimarisOrgans',));icon('Primaris','#598ed9','primaris');put(upgrade,'iconPath','Cinder/Primaris014Gene')
for key,color in [('Angels','#db3432'),('Wolves','#799bb2'),('Fists','#dfb335'),('Salamanders','#429553'),('Raven','#888996'),('Iron','#768d97'),('Scars','#e2daca'),('First','#357659')]:
    new=key+'Primaris'
    for group,suffix in [('Genes','Gene'),('Genes',''),('Ranks','_Service'),('Orders','Order')]:
        x=deepcopy(get(group,key+suffix));put(x,'defName','CF_'+new+suffix)
        put(x,'label',x.findtext('label')+' — Примарис')
        if group=='Genes' and not suffix:
            genes(x,('CF_'+key+'Gene',),('CF_'+new+'Gene','CF_PrimarisOrgans'))
            for tag in ('description','descriptionShort'):put(x,tag,x.findtext(tag)+' Дополнительные органы Примарис пока представлены характеристиками.')
        files[group].getroot().append(x)
    icon(new,color,'primaris')
ch=get('Factions','MarineFaction').find('xenotypeSet/xenotypeChances');ch.clear()
for key in ('Marine','Primaris','Angels','Wolves','Fists','Salamanders','Raven','Iron','Scars','First'):
    put(ch,'CF_'+key,1/18)
    if key not in ('Marine','Primaris'):put(ch,'CF_'+key+'Primaris',1/18)
# Existing thin body is retained; no unsupported body scaling field.
stats(get('Genes','GrotGene'),{'MiningSpeed':.28,'MoveSpeed':.18,'IncomingDamageFactor':.1,'GeneralLaborSpeed':.15,'CarryingCapacity':-15,'MeleeDamageFactor':-.25})
for n,t in files.items():E.indent(t);t.write(root/'Defs'/f'{n}.xml',encoding='utf-8',xml_declaration=True)
