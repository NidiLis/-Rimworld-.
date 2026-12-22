"""Run last, after legacy expansions. No texture writes or game files needed."""
from pathlib import Path
import xml.etree.ElementTree as E
folder=Path(__file__).resolve().parents[1]/'Defs'
defs=E.Element('Defs')
def xml(s):
    d=E.fromstring(s)
    defs.append(d)
    return d
def write(node,name):
    E.indent(node,space='  ')
    E.ElementTree(node).write(folder/name,encoding='utf-8',xml_declaration=True)
xml("""<FleshTypeDef><defName>CF_Necrodermis</defName><corpseCategory>CorpsesMechanoid</corpseCategory>
<damageEffecter>Damage_HitMechanoid</damageEffecter><isOrganic>false</isOrganic>
<genericWounds><li><texture>Things/Pawn/Wounds/WoundMechA</texture></li></genericWounds></FleshTypeDef>""")
xml("""<ThingDef ParentName="Human"><defName>CF_NecronShell</defName><label>некрон</label>
<description>Разум древней династии в корпусе из живого металла.</description>
<statBases><InjuryHealingFactor>4</InjuryHealingFactor><ToxicResistance>1</ToxicResistance>
<ComfyTemperatureMin>-34</ComfyTemperatureMin><ComfyTemperatureMax>76</ComfyTemperatureMax>
<MeatAmount>0</MeatAmount><LeatherAmount>0</LeatherAmount>
<VacuumResistance MayRequire="Ludeon.RimWorld.Odyssey">1</VacuumResistance></statBases>
<recipes Inherit="False"/>
<tools Inherit="False">
<li><label>левый манипулятор</label><capacities><li>Blunt</li></capacities><power>8.2</power><cooldownTime>2</cooldownTime><linkedBodyPartsGroup>LeftHand</linkedBodyPartsGroup></li>
<li><label>правый манипулятор</label><capacities><li>Blunt</li></capacities><power>8.2</power><cooldownTime>2</cooldownTime><linkedBodyPartsGroup>RightHand</linkedBodyPartsGroup></li>
</tools>
<race Inherit="False"><thinkTreeMain>Humanlike</thinkTreeMain><thinkTreeConstant>HumanlikeConstant</thinkTreeConstant>
<intelligence>Humanlike</intelligence><body>CF_MetalBody</body><fleshType>CF_Necrodermis</fleshType>
<renderTree>Humanlike</renderTree><nameCategory>HumanStandard</nameCategory><hasMeat>false</hasMeat>
<lifeExpectancy>100000000</lifeExpectancy><foodType>None</foodType>
<lifeStageAges><li><def>HumanlikeAdult</def><minAge>0</minAge></li></lifeStageAges>
<ageGenerationCurve><points><li>(24,0)</li><li>(25,1)</li><li>(26,0)</li></points></ageGenerationCurve>
</race></ThingDef>""")
body=xml('<BodyDef><defName>CF_MetalBody</defName><label>корпус из некродермиса</label></BodyDef>')
seen=set()
def part(parent,key,label,hp,tags,groups,coverage=None,inside=False,side=''):
    name='CF_'+key
    if key not in seen:
        seen.add(key)
        d=xml(f'<BodyPartDef><defName>{name}</defName><label>{label}</label><hitPoints>{hp}</hitPoints><bleedRate>0</bleedRate><canBeVacuumBurnt>false</canBeVacuumBurnt><canSuggestAmputation>false</canSuggestAmputation></BodyPartDef>')
        if key=='Hull': E.SubElement(d,'frostbiteVulnerability').text='0.1'
        for tag in tags.split(): E.SubElement(d.find('tags') if d.find('tags') is not None else E.SubElement(d,'tags'),'li').text=tag
    if coverage is None: n=E.SubElement(parent,'corePart')
    else:
        if parent.find('parts') is None:E.SubElement(parent,'parts')
        n=E.SubElement(parent.find('parts'),'li')
        E.SubElement(n,'coverage').text=str(coverage)
    E.SubElement(n,'def').text=name
    height='Top' if key in ('Pivot','Skull','Matrix','Voice','Optic','Audio') else 'Bottom' if key in ('Joint','Support') else 'Middle'
    E.SubElement(n,'height').text=height
    if side:E.SubElement(n,'customLabel').text=label+' ('+side+')'
    if inside:E.SubElement(n,'depth').text='Inside'
    g=E.SubElement(n,'groups')
    for group in groups.split():E.SubElement(g,'li').text=group
    return n
hull=part(body,'Hull','центральный корпус',48,'Pelvis','Torso Waist')
part(hull,'Core','энергоядро',18,'','Torso',.06,True)
part(hull,'Bus','управляющая магистраль',20,'Spine','Torso',.05,True)
neck=part(hull,'Pivot','шейное сочленение',20,'TalkingPathway','Neck',.16)
head=part(neck,'Skull','череп',30,'','FullHead UpperHead HeadAttackTool',.85)
part(head,'Matrix','матрица сознания',14,'ConsciousnessSource','FullHead UpperHead',.22,True)
part(head,'Voice','речевой модуль',10,'TalkingSource','FullHead Mouth',.09)
for side,hand in [('Л','LeftHand'),('П','RightHand')]:
    part(head,'Optic','оптика',10,'SightSource Mirrored','FullHead Eyes UpperHead',.09,False,side)
    part(head,'Audio','слуховой сенсор',10,'HearingSource Mirrored','FullHead',.06,False,side)
    part(hull,'Conduit','энергоканал',15,'Mirrored','Torso',.04,True,side)
    arm=part(hull,'Arm','плечевое сочленение',28,'ManipulationLimbCore Mirrored','Shoulders Arms',.11,False,side)
    part(arm,'Grip','манипулятор',20,'ManipulationLimbSegment Mirrored','Arms Hands '+hand,.55,False,side)
    leg=part(hull,'Joint','бедренное сочленение',30,'MovingLimbCore Mirrored','Legs',.13,False,side)
    part(leg,'Support','опора',24,'MovingLimbSegment Mirrored','Legs Feet',.6,False,side)
for key,title,desc in [
 ('Warrior','Воин','Личность сведена к базовым протоколам. Удерживает строй и исполняет волю династии.'),
 ('Immortal','Бессмертный','Сохранил память о бесчисленных кампаниях и умеет выбирать цели в бою.'),
 ('Guard','Личгвардеец','Древняя клятва связывает стража с правящим домом.'),
 ('Cryptek','Криптек','Изучает законы материи и хранит собственные тайны живого металла.'),
 ('Lord','Лорд','Распоряжается легионами и помнит долги соперников по двору.'),
 ('Phaeron','Фаэрон','Воля владыки пережила миллионы лет стазиса. Мечтает вернуть династии утраченные миры.')]:
    xml(f'<BackstoryDef><defName>CF_Dynasty{key}</defName><title>{title}</title><titleShort>{title}</titleShort><baseDesc>{desc}</baseDesc><slot>Adulthood</slot><spawnCategories><li>CF_NecronOnly</li></spawnCategories></BackstoryDef>')
write(defs,'NecronShell.xml')
genes=E.parse(folder/'Genes.xml').getroot()
x=genes.find("./XenotypeDef[defName='CF_Necron']")
x.find('descriptionShort').text='Древнее сознание в металлическом корпусе. Не нуждается в пище, сне и воздухе.'
x.find('description').text=x.findtext('descriptionShort')+' Некродермис затягивает повреждения, но не восстанавливает утраченные модули. Разрушение энергоядра или матрицы фатально.'
genes.find("./GeneDef[defName='CF_NecronGene']/description").text=x.findtext('description')
# 0.2.9. Only the technical lineage remains. Never duplicate race stats on the gene.
x.find('genes').clear()
E.SubElement(x.find('genes'),'li').text='CF_NecronGene'
g=genes.find("./GeneDef[defName='CF_NecronGene']")
g.find('biostatMet').text='0'
offsets=g.find('statOffsets')
for key in ('ToxicResistance','ComfyTemperatureMin','ComfyTemperatureMax','SocialImpact'):
    if offsets.find(key) is not None: offsets.remove(offsets.find(key))
factors=g.find('statFactors')
if factors.find('PsychicSensitivity') is not None:factors.remove(factors.find('PsychicSensitivity'))
write(genes,'Genes.xml')
