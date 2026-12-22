from pathlib import Path
import xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]
p=root/'Defs/Factions.xml'; t=ET.parse(p)
for d in t.getroot().findall('FactionDef'):
    key=d.findtext('defName')
    if not key.startswith('CF_'): continue
    elite=key.removesuffix('Faction')+'Elite'
    assert any(x.findtext('defName')==elite for x in t.getroot().findall('PawnKindDef'))
    node=d.find('fixedLeaderKinds')
    if node is None: node=ET.SubElement(d,'fixedLeaderKinds',{'Inherit':'False'})
    node.clear(); node.set('Inherit','False'); ET.SubElement(node,'li').text=elite
ET.indent(t); t.write(p,encoding='utf-8',xml_declaration=True)
