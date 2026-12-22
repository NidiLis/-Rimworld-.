"""Validate and pack the ready-to-play directory without SDK artifacts."""
from pathlib import Path
import sys
from collections import Counter
import xml.etree.ElementTree as ET
from zipfile import ZipFile, ZIP_DEFLATED

root=Path(__file__).resolve().parents[1]
defs=[d for f in (root/'Defs').glob('*.xml') for d in ET.parse(f).getroot()]
ids={d.findtext('defName'):d for d in defs}
typed={(d.tag,d.findtext('defName')):d for d in defs}
assert len(typed)==len(defs) and None not in ids
for d in defs:
    for node in d.iter():
        if node.text and node.text.startswith('Cinder/'):
            assert (root/'Textures'/(node.text+'.png')).exists() or all((root/'Textures'/(node.text+'_'+v+'.png')).exists() for v in ('north','south','east')),node.text
        if node.tag=='xenotype' or node.tag=='defaultProjectile':
            assert ('XenotypeDef' if node.tag=='xenotype' else 'ThingDef',node.text) in typed,node.text
    if d.tag=='XenotypeDef':
        key=d.findtext('defName')
        assert all(key+part in ids for part in ('_Service','Gene','Order'))
        assert len(ids[key+'_Service'].find('stages'))==5
    if d.tag=='RecipeDef' and d.findtext('defName').startswith('Induct_'):
        assert d.findtext('defName').removeprefix('Induct_') in ids
        assert d.findtext('ingredients/li/filter/thingDefs/li') in ids
for part in ids['CF_MetalBody'].iter('def'):
    assert ('BodyPartDef',part.text) in typed,part.text
assert ids['CF_NecronShell'].findtext('race/body')=='CF_MetalBody'
assert ids['CF_NecronShell'].findtext('race/fleshType')=='CF_Necrodermis'
for node in ids['CF_MetalBody'].iter():
    sub=node.find('parts')
    if sub is not None:assert sum(float(n.findtext('coverage')) for n in sub)<=1
for name in ("CF_Ork","CF_Grot"):
    race=ids[name+'Race'].find('race')
    assert race.findtext('body')==name+'Body'
    assert float(race.findtext("baseBodySize"))==1
    assert [s.text for s in race.findall("lifeStageAges/li/def")]==["HumanlikeAdult"]
    body=ids[name+'Body']
    parts=[d.text for d in body.iter('def')]
    assert parts.count("Head")==parts.count("Brain")==parts.count(name+'Gut')==1
    assert all(sum(float(part.findtext('coverage')) for part in group)<=1 for group in body.iter('parts'))
    assert ids[name].findtext('inheritable')=='false'
    assert ids[name+'Gene'].findtext('statFactors/Fertility')=='0'
    assert name+'Gene' in [item.text for item in ids[name].find('genes')]
assert [(x.findtext('xenotype'),x.findtext('count')) for x in ids['CF_StartScrap'].findall('.//xenotypeCounts/li')]==[('CF_Grot','5')]
print(Counter(d.tag for d in defs))
dll=(root/'Assemblies/CinderForge.dll').read_bytes()
assert b'SmokeGame' not in dll and b'RunOrganic' not in dll and b'ServiceRank' in dll and b'LastStand' in dll
target=(Path(sys.argv[1]) if len(sys.argv)>1 else root.parent)/'CinderForge-0.2.22-alpha-RW1.7.zip'
with ZipFile(target,'w',ZIP_DEFLATED) as z:
    for f in sorted(root.rglob('*')):
        if not f.is_file() or f.name in {'Build.log','GamePath.txt','CinderForge.dll.previous'} or any(p in f.parts for p in ['obj','bin','__pycache__']):continue
        z.write(f,f.relative_to(root.parent).as_posix())
with ZipFile(target) as z:
    assert z.testzip() is None
    assert [n for n in z.namelist() if n.endswith('.dll')]==['CinderForge/Assemblies/CinderForge.dll']
    print(len(z.namelist()),'files',target.stat().st_size,'bytes')

