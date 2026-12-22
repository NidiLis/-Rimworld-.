"""Prototype directional orkoid heads; vanilla bodies retained."""
from pathlib import Path
import xml.etree.ElementTree as E
from PIL import Image, ImageDraw
root=Path(__file__).resolve().parents[1]
tree=E.parse(root/'Defs/Genes.xml'); defs=E.Element('Defs')
for key,label in [('Grot','голова гретчина'),('Ork','голова орка')]:
    gene=next(x for x in tree.getroot() if x.findtext('defName')=='CF_'+key+'Gene')
    old=gene.find('forcedHeadTypes')
    if old is not None:gene.remove(old)
    E.SubElement(E.SubElement(gene,'forcedHeadTypes'),'li').text='CF_'+key+'Head'
    head=E.SubElement(defs,'HeadTypeDef')
    for tag,val in [('defName','CF_'+key+'Head'),('label',label),('graphicPath','Cinder/Heads/'+key),('gender','None')]: E.SubElement(head,tag).text=val
    for direction in ('south','north','east'):
        im=Image.new('RGBA',(128,128));d=ImageDraw.Draw(im); edge=(38,38,38,255); skin=(205,205,205,255); shade=(145,145,145,255)
        grot=key=='Grot'; w=23 if grot else 33
        if direction=='east':
            d.polygon([(43,37),(68,30),(83,43),(88,58),(101,65),(89,73),(93,88),(73,100),(48,91),(37,68)],fill=skin,outline=edge,width=3)
            d.polygon([(48,51),(17,34),(32,72),(48,70)],fill=shade,outline=edge,width=3)
            d.line((72,57,84,55),fill=edge,width=5);d.line((74,81,91,79),fill=edge,width=3)
            if not grot:d.polygon([(83,80),(89,66),(92,81)],fill='ivory',outline=edge)
        else:
            d.polygon([(64-w,47),(8 if grot else 18,34),(24,68),(64-w,72)],fill=shade,outline=edge,width=3)
            d.polygon([(64+w,47),(120 if grot else 110,34),(104,68),(64+w,72)],fill=shade,outline=edge,width=3)
            d.polygon([(64-w,43),(51,31),(77,31),(64+w,43),(64+w,78),(81,98),(47,98),(64-w,78)],fill=skin,outline=edge,width=3)
            if direction=='south':
                d.line((45,56,58,60),fill=edge,width=5);d.line((70,60,83,56),fill=edge,width=5)
                d.polygon([(64,61),(57,74),(71,74)],fill=shade,outline=edge)
                d.line((48,83,80,83),fill=edge,width=4)
                if not grot:
                    for x in (48,80):d.polygon([(x-5,85),(x,69),(x+5,85)],fill='ivory',outline=edge)
        path=root/'Textures/Cinder/Heads';path.mkdir(parents=True,exist_ok=True);im.save(path/f'{key}_{direction}.png')
E.indent(tree);tree.write(root/'Defs/Genes.xml',encoding='utf-8',xml_declaration=True)
E.indent(defs);E.ElementTree(defs).write(root/'Defs/OrkoidHeads.xml',encoding='utf-8',xml_declaration=True)
