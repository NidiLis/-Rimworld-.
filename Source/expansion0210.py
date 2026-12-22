"""Run after expansion028.py. Preserve all original artwork and scenario resources."""
from pathlib import Path
import xml.etree.ElementTree as E
folder=Path(__file__).resolve().parents[1]/'Defs'
defs=E.Element('Defs')
genes=E.parse(folder/'Genes.xml').getroot()
def add(xml):
    node=E.fromstring(xml)
    defs.append(node)
    return node
def part(parent,key,groups,coverage=None,height='Middle',inside=False,side=''):
    if coverage is None:
        part=E.SubElement(parent,'corePart')
    else:
        if parent.find('parts') is None:E.SubElement(parent,'parts')
        part=E.SubElement(parent.find('parts'),'li')
        E.SubElement(part,'coverage').text=str(coverage)
    E.SubElement(part,'def').text=key
    E.SubElement(part,'height').text=height
    if inside:E.SubElement(part,'depth').text='Inside'
    if side:E.SubElement(part,'customLabel').text=side
    g=E.SubElement(part,'groups')
    for group in groups.split():E.SubElement(g,'li').text=group
    return part

# Organic injury and environmental risks without human birthday and heart attack curves.
add("""<HediffGiverSetDef><defName>CF_OrkoidOrganic</defName><hediffGivers>
<li Class="HediffGiver_Bleeding"><hediff>BloodLoss</hediff></li>
<li Class="HediffGiver_Hypothermia"><hediff>Hypothermia</hediff><hediffInsectoid>HypothermicSlowdown</hediffInsectoid></li>
<li Class="HediffGiver_Heat"><hediff>Heatstroke</hediff></li>
<li Class="HediffGiver_Terrain"/>
<li Class="HediffGiver_VacuumBurn" MayRequire="Ludeon.RimWorld.Odyssey"><hediff>Hypothermia</hediff></li>
</hediffGivers></HediffGiverSetDef>""")
add("""<HediffDef><defName>CF_OrkMature</defName><label>зрелый орк</label>
<description>Развитая мускулатура взрослого бойца позволяет наносить более сильные удары, выдерживать ранения и переносить больший вес.</description>
<hediffClass>Hediff</hediffClass><isBad>false</isBad><initialSeverity>1</initialSeverity>
<stages><li><statOffsets><MeleeDamageFactor>0.25</MeleeDamageFactor><CarryingCapacity>20</CarryingCapacity><IncomingDamageFactor>-0.10</IncomingDamageFactor></statOffsets></li></stages></HediffDef>""")
for kind,label,genitive,hp in [('Ork','орк','орка',25),('Grot','гретчин','гретчина',16)]:
    id='CF_'+kind
    x=genes.find(f"./XenotypeDef[defName='{id}']")
    x.find('inheritable').text='false'
    for gene in list(x.find('genes')):
        if gene.text in ('Skin_Green','Body_Hulk','Body_Thin','Jaw_Heavy','Brow_Heavy','Ears_Pointed','Hair_BaldOnly'):x.find('genes').remove(gene)
    g=genes.find(f"./GeneDef[defName='{id}Gene']")
    if g.find('statFactors') is None:E.SubElement(g,'statFactors')
    factors=g.find('statFactors')
    if factors.find('Fertility') is None:E.SubElement(factors,'Fertility').text='0'
    if kind=='Ork':
        for k,v in dict(MeleeDamageFactor='.15',CarryingCapacity='15',IncomingDamageFactor='-.05').items():g.find('statOffsets/'+k).text=v
    add(f"""<ThingDef ParentName="Human"><defName>{id}Race</defName><label>{label}</label>
    <description>Организм {genitive} сочетает животные ткани с грибковым симбионтом пищеварительного тракта. Нуждается в пище, сне и медицинской помощи при ранениях.</description>
    <ingredient Inherit="False"><mergeCompatibilityTags><li>{id}Meat</li></mergeCompatibilityTags></ingredient>
    <recipes Inherit="False">
      <li>ExciseCarcinoma</li><li>AdministerMechSerumHealer</li><li>RemoveBodyPart</li>
      <li>Euthanize</li><li>Anesthetize</li><li>CureScaria</li>
      <li MayRequire="Ludeon.RimWorld.Royalty">CureBloodRot</li>
      <li MayRequire="Ludeon.RimWorld.Royalty">CureAbasia</li>
      <li MayRequire="Ludeon.RimWorld.Biotech">ExtractHemogenPack</li>
      <li MayRequire="Ludeon.RimWorld.Biotech">BloodTransfusion</li>
      <li MayRequire="Ludeon.RimWorld.Anomaly">SurgicalInspection</li>
      <li MayRequire="Ludeon.RimWorld.Anomaly">BlissLobotomy</li>
      <li MayRequire="Ludeon.RimWorld.Odyssey">RemovePorcupineQuill</li>
    </recipes>
    <race><body>{id}Body</body><baseBodySize>1</baseBodySize>
    <lifeStageAges Inherit="False"><li><def>HumanlikeAdult</def><minAge>0</minAge></li></lifeStageAges>
    <hediffGiverSets Inherit="False"><li>CF_OrkoidOrganic</li><li>Human</li></hediffGiverSets>
    <ageGenerationCurve Inherit="False"><points><li>(18,0)</li><li>(20,1)</li><li>(40,0)</li></points></ageGenerationCurve>
    <leatherDef>Leather_Plain</leatherDef>
    </race></ThingDef>""")
    add(f"""<BodyPartDef><defName>{id}Gut</defName><label>желудок {genitive} с грибницей</label>
    <hitPoints>{hp}</hitPoints><bleedRate>1</bleedRate><tags><li>MetabolismSource</li></tags></BodyPartDef>""")
    body=add(f'<BodyDef><defName>{id}Body</defName><label>тело {genitive}</label></BodyDef>')
    torso=part(body,'Torso','Torso')
    part(torso,'Ribcage','Torso',.05,inside=True)
    part(torso,'Spine','Torso',.03,inside=True)
    part(torso,'Pelvis','Waist Torso',.03,inside=True)
    part(torso,'Heart','Torso',.025,inside=True)
    part(torso,'Liver','Torso',.035,inside=True)
    part(torso,id+'Gut','Torso',.05,inside=True)
    neck=part(torso,'Neck','Neck',.15 if kind=='Ork' else .18,'Top')
    head=part(neck,'Head','FullHead UpperHead HeadAttackTool',.84,'Top')
    part(head,'Skull','FullHead UpperHead',.13,'Top',True)
    part(head,'Brain','FullHead UpperHead',.11,'Top',True)
    jaw=part(head,'Jaw','FullHead Mouth Teeth',.18,'Top')
    part(jaw,'Tongue','FullHead Mouth',.25,'Top',True)
    part(head,'Nose','FullHead',.05,'Top')
    for side,hand in [('Л','LeftHand'),('П','RightHand')]:
        def paired(parent,key,label,groups,coverage,height='Middle',inside=False):
            return part(parent,key,groups,coverage,height,inside,f'{label} ({side})')
        paired(head,'Ear','ухо','FullHead',.055 if kind=='Ork' else .085,'Top')
        paired(head,'Eye','глаз','FullHead UpperHead Eyes',.065,'Top')
        paired(torso,'Lung','лёгкое','Torso',.035,inside=True)
        paired(torso,'Kidney','почка','Torso',.02,inside=True)
        shoulder=paired(torso,'Shoulder','плечо','Shoulders',.115 if kind=='Ork' else .095)
        arm=paired(shoulder,'Arm','рука','Arms',.83)
        palm=paired(arm,'Hand','кисть','Hands '+hand,.32)
        leg=paired(torso,'Leg','нога','Legs',.11,'Bottom')
        foot=paired(leg,'Foot','стопа','Feet',.29,'Bottom')
        for i in range(1,6):
            paired(palm,'Finger',f'палец руки {i}','Hands '+('MiddleFingers' if i==3 else hand),.09)
            paired(foot,'Toe',f'палец ноги {i}','Feet',.08,'Bottom')
for root,name in [(defs,'OrkoidBodies.xml'),(genes,'Genes.xml')]:
    E.indent(root,space='  ')
    E.ElementTree(root).write(folder/name,encoding='utf-8',xml_declaration=True)
