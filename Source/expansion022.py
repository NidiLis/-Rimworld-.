"""Explicit pawn-kind xenotype pools; repeatable after generation."""
from pathlib import Path
from copy import deepcopy
import xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
p=root/'Defs/Factions.xml'; tree=ET.parse(p); defs=tree.getroot()
factions={d.findtext('defName'):d for d in defs.findall('FactionDef')}
kinds={d.findtext('defName'):d for d in defs.findall('PawnKindDef')}
xs={d.findtext('defName'):d for d in ET.parse(root/'Defs/Genes.xml').getroot().findall('XenotypeDef')}
def pool(d, choices):
    old=d.find('xenotypeSet')
    if old is not None: d.remove(old)
    s=ET.SubElement(d,'xenotypeSet',{'Inherit':'False'}); c=ET.SubElement(s,'xenotypeChances')
    for key,weight in choices:
        assert key in xs,key
        ET.SubElement(c,key).text=str(weight)
for name,d in kinds.items():
    faction=factions[d.findtext('defaultFactionDef')]
    choices=[(x.tag,x.text) for x in faction.findall('xenotypeSet/xenotypeChances/*')]
    if name.startswith('CF_Tau'): choices=[('CF_Tau',1)]
    if name=='CF_TzeentchElite': choices=[('CF_Tzeentch',1)]
    if name=='CF_TzeentchTroop': choices=[('CF_Rubric',1)]
    if name.startswith('CF_Marine'):
        choices=[(k,1/9) for k,w in choices if k.endswith('Primaris') == name.endswith('Elite')]
    if name.endswith('PrimarisPawn'): choices=[(name.removesuffix('Pawn'),1)]
    assert choices,name
    pool(d,choices)
for key,x in xs.items():
    if not key.endswith('Primaris'): continue
    name=key+'Pawn'
    if name in kinds: continue
    d=deepcopy(kinds['CF_MarineElite']); d.find('defName').text=name; d.find('label').text=x.findtext('label'); pool(d,[(key,1)]); defs.append(d)
# Remove generic human combatants/traders from custom factions; retain existing pack animals.
for faction in factions.values():
    fid=faction.findtext('defName').removesuffix('Faction')
    for group in faction.findall('pawnGroupMakers/li'):
        for tag in ('options','guards','traders'):
            node=group.find(tag)
            if node is None: continue
            for child in list(node):
                if child.tag=='Villager': node.remove(child)
                elif child.tag=='Town_Trader': child.tag=fid+'Troop'
ET.indent(tree,space='  '); tree.write(p,encoding='utf-8',xml_declaration=True)
