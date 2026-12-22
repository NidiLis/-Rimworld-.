from pathlib import Path
from xml.etree import ElementTree as ET
from PIL import Image,ImageDraw,ImageFont
import math
root=Path(__file__).resolve().parents[1]
def rows(file):
    return [s.split('|') for s in (root/'Source'/file).read_text('utf-8-sig').splitlines() if s and not s.startswith('#')]
lines=rows('lines.txt')
chapters=rows('chapters.txt')
out={}
def add(group,kind,id,label,desc,body,parent=''):
    p=f' ParentName="{parent}"' if parent else ''
    desc=f'<description>{desc}</description>' if desc else ''
    out.setdefault(group,[]).append(f'<{kind}{p}><defName>{id}</defName><label>{label}</label>{desc}{body}</{kind}>')
def lis(s):return ''.join(f'<li>{x}</li>' for x in s.split())
def stats(**kw):return ''.join(f'<{k}>{v}</{k}>' for k,v in kw.items())
def graphic(id):return f'<graphicData><texPath>Cinder/{id}</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>'
def tech(id,name,text,x,y,pre,cost):
    add('Research','ResearchProjectDef',id,name,text,f'''<tab>CF_Archive</tab><baseCost>{cost}</baseCost><techLevel>Industrial</techLevel><prerequisites>{lis(pre)}</prerequisites><researchViewX>{x}</researchViewX><researchViewY>{y}</researchViewY><generalRules><rulesStrings><li>subject->{name}</li><li>subject_gerund->изучение архивов</li></rulesStrings></generalRules>''')
add('Research','ResearchTabDef','CF_Archive','Рубеж 40K','','<generalTitle>Архивы погибшего флота</generalTitle><generalDescription>Изучите станки на основной вкладке. Затем расшифруйте архивы, чтобы построить оружейную. Все ветви доступны любой колонии.</generalDescription>')
schools=[
    ('Core','архивы флота','оружейная Империума','Marine Guard Tech Sister Gold Grey Inquisition Knight Ogryn Ratling'),
    ('Rim','трофеи окраин','цех окраин','Ork Grot Tau Kroot Vespid Votann Hrud'),
    ('Ancient','чужие миры','ксенолаборатория','Eldar Dark Masque Exodite Ynnari Necron Hive Cult'),
    ('Warp','осколки Ока','кузня Хаоса','Chaos Khorne Nurgle Tzeentch Slaanesh Word Night Warrior Alpha Beast Daemon')]
for col,(key,title,bench,keys) in enumerate(schools):
    tech('CF_'+key,title,'По обломкам флота восстановите производственный комплекс «'+bench+'».',col*5,4,'Machining',800)
tech('CF_Seed','апотекарион','Культивируйте геносемя девяти первых оснований и Серых Рыцарей в оружейной Империума.',0,0,'CF_MarineTech MicroelectronicsBasics',3000)
tech('CF_DarkSeed','запретный апотекарион','Культивируйте геносемя девяти легионов предателей в кузне Хаоса.',15,0,'CF_ChaosTech MicroelectronicsBasics',3000)
add('Forge','ThingDef','CF_Forge','оружейная Рубежа','Станция для сборки оружия, брони и культивирования геносемени. Требует сухого помещения и питания.', '''
<thingClass>CinderForge.Arsenal</thingClass><graphicData><texPath>Cinder/Forge</texPath><graphicClass>Graphic_Single</graphicClass><drawSize>(3,1.5)</drawSize></graphicData>
<rotatable>false</rotatable><costList><Steel>180</Steel><ComponentIndustrial>6</ComponentIndustrial></costList><altitudeLayer>Building</altitudeLayer><fillPercent>0.5</fillPercent>
<statBases><WorkToBuild>4500</WorkToBuild><MaxHitPoints>240</MaxHitPoints><Flammability>0.6</Flammability></statBases><size>(3,1)</size><designationCategory>Production</designationCategory><passability>PassThroughOnly</passability><pathCost>50</pathCost><hasInteractionCell>true</hasInteractionCell><interactionCellOffset>(0,0,-1)</interactionCellOffset><surfaceType>Item</surfaceType><constructionSkillPrerequisite>5</constructionSkillPrerequisite>
<inspectorTabs><li>ITab_Bills</li></inspectorTabs><comps><li Class="CompProperties_Power"><compClass>CompPowerTrader</compClass><shortCircuitInRain>true</shortCircuitInRain><basePowerConsumption>500</basePowerConsumption></li><li Class="CompProperties_Flickable"/><li Class="CompProperties_Glower"><glowRadius>5</glowRadius><glowColor>(190,94,53,0)</glowColor></li><li Class="CompProperties_Breakdownable"/></comps>
<building><workTableRoomRole>Workshop</workTableRoomRole><workTableNotInRoomRoleFactor>0.8</workTableNotInRoomRoleFactor></building><constructEffect>ConstructMetal</constructEffect><researchPrerequisites><li>CF_Core</li></researchPrerequisites><placeWorkers><li>PlaceWorker_PreventInteractionSpotOverlap</li></placeWorkers>''','BenchBase')
template=out['Forge'].pop()
for key,title,bench,keys in schools:
    item=template.replace('CF_Forge','CF_Forge'+key).replace('оружейная Рубежа',bench).replace('CF_Core','CF_'+key).replace('Cinder/Forge','Cinder/Forge'+key)
    if key in ['Ancient','Rim']:item=item.replace(', брони и культивирования геносемени',' и брони')
    out['Forge'].append(item)
def recipe(id,skill):
    return f'<recipeMaker><researchPrerequisite>{id}</researchPrerequisite><recipeUsers Inherit="False"><li>CF_Forge{school}</li></recipeUsers><skillRequirements><Crafting>{skill}</Crafting></skillRequirements><workSkill>Crafting</workSkill><workSpeedStat>GeneralLaborSpeed</workSpeedStat></recipeMaker>'
# Additional lineage physiology; only stat names already used by the original mod.
# Offsets are deliberately modest and do not replace future active race mechanics.
physiology = {
    'Marine': {'IncomingDamageFactor': -.08, 'CarryingCapacity': 15},
    'Gold': {'IncomingDamageFactor': -.12, 'MeleeHitChance': .08, 'CarryingCapacity': 20},
    'Ork': {'CarryingCapacity': 20, 'IncomingDamageFactor': -.06, 'ShootingAccuracyPawn': -.08},
    'Grot': {'MoveSpeed': .18, 'IncomingDamageFactor': .10},
    'Necron': {'ToxicResistance': .25, 'IncomingDamageFactor': -.08, 'SocialImpact': -.12},
    'Hive': {'MeleeHitChance': .08, 'CarryingCapacity': 10, 'NegotiationAbility': -.15},
    'Tau': {'ShootingAccuracyPawn': .08, 'MeleeHitChance': -.08},
    'Eldar': {'MeleeDodgeChance': .08, 'IncomingDamageFactor': .06},
    'Dark': {'MeleeDodgeChance': .06, 'SocialImpact': -.10},
    'Khorne': {'MeleeHitChance': .08, 'ResearchSpeed': -.15},
    'Nurgle': {'IncomingDamageFactor': -.08, 'MoveSpeed': -.15},
    'Tzeentch': {'PsychicSensitivity': .12, 'MeleeHitChance': -.06},
    'Slaanesh': {'MeleeCooldownFactor': -.08, 'IncomingDamageFactor': .05},
    'Cult': {'MiningSpeed': .12, 'MeleeHitChance': .04},
    'Tech': {'ResearchSpeed': .08, 'SocialImpact': -.08},
    'Guard': {'ConstructionSpeed': .08, 'CarryingCapacity': 5},
}
for chapter in chapters:
    physiology[chapter[0]] = dict(physiology['Marine'])
for key in 'Chaos Word Night Warrior Alpha Grey'.split():
    physiology[key] = dict(physiology['Marine'])

# 0.1.2: offsets are additive; existing vanilla genes also contribute.
physiology['Marine'] = {'IncomingDamageFactor': -.30, 'CarryingCapacity': 65, 'MeleeHitChance': .20, 'MeleeDodgeChance': .15, 'MeleeDamageFactor': .65, 'MoveSpeed': .65}
for key in [c[0] for c in chapters] + 'Chaos Word Night Warrior Alpha Grey Khorne Nurgle Tzeentch Slaanesh'.split():
    physiology[key] = dict(physiology['Marine'])
physiology.update({
    'Gold': {'IncomingDamageFactor': -.48, 'CarryingCapacity': 120, 'MeleeHitChance': .40, 'MeleeDodgeChance': .40, 'MeleeDamageFactor': 1.15, 'MoveSpeed': 1.0},
    'Ork': {'CarryingCapacity': 75, 'IncomingDamageFactor': -.28, 'ShootingAccuracyPawn': -.20, 'MeleeDamageFactor': .85},
    'Necron': {'ToxicResistance': 1.0, 'IncomingDamageFactor': -.35, 'SocialImpact': -.12, 'CarryingCapacity': 55, 'ArmorRating_Sharp': .45},
    'Hive': {'MeleeHitChance': .20, 'CarryingCapacity': 35, 'NegotiationAbility': -.35, 'MeleeDamageFactor': .45, 'IncomingDamageFactor': -.18},
    'Tau': {'ShootingAccuracyPawn': .15, 'MeleeHitChance': -.15},
    'Eldar': {'MeleeDodgeChance': .35, 'IncomingDamageFactor': .12, 'MoveSpeed': 1.05, 'MeleeCooldownFactor': -.20},
    'Dark': {'MeleeDodgeChance': .30, 'MoveSpeed': .85, 'MeleeCooldownFactor': -.25},
    'Masque': {'MeleeDodgeChance': .42, 'MoveSpeed': 1.1},
    'Daemon': {'MeleeDamageFactor': .55, 'IncomingDamageFactor': -.20},
})
physiology['Khorne'].update(MeleeDamageFactor=1.0, ResearchSpeed=-.25)
physiology['Nurgle'].update(IncomingDamageFactor=-.48, MoveSpeed=-.35, ToxicResistance=1.0)
physiology['Tzeentch'].update(ResearchSpeed=.45, PsychicSensitivity=.35)
physiology['Slaanesh'].update(MeleeCooldownFactor=-.25, MoveSpeed=.9)
# 0.1.3: young orks start weaker; growth system is not yet implemented.
physiology['Ork'].update(CarryingCapacity=35, IncomingDamageFactor=-.15, MeleeDamageFactor=.40, MoveSpeed=-.25)
physiology['Grot'].update(GeneralLaborSpeed=.15)
physiology['Necron'].update(MoveSpeed=-.45)
physiology['Ogryn']={'MeleeDamageFactor':.45,'ResearchSpeed':-.35}
import json
lore = json.loads((root/'Source'/'xenotype_lore.json').read_text('utf-8'))

def lineage(k,race,faction,trait,bonus,desc,genes,ranks):
    id='CF_'+k
    stat,n=bonus.split()
    extra = {key: value for key, value in physiology.get(k, {}).items() if key != stat}
    offsets = {stat: n, **physiology.get(k, {})}
    if k == "Daemon": offsets.pop("PsychicSensitivity", None)
    if k == "Night": offsets["HuntingStealth"] = .32
    detail = lore[k]
    add('Genes','GeneDef',id+'Gene',trait,desc+' '+detail,f'<iconPath>Cinder/{k}</iconPath><displayCategory>ResistanceAndWeakness</displayCategory><biostatCpx>2</biostatCpx><biostatMet>-1</biostatMet><statOffsets>{stats(**offsets)}</statOffsets><exclusionTags><li>CF_Lineage</li></exclusionTags>')
    inherit=str(k not in seeds and k not in ['Chaos','Necron','Daemon','Gold','Tech','Hive','Cult']).lower()
    add('Genes','XenotypeDef',id,race,detail+' '+desc+' Звания: '+ranks.replace(',',', ')+'.',f'<descriptionShort>{detail}</descriptionShort><iconPath>Cinder/{k}</iconPath><inheritable>{inherit}</inheritable><genes>{lis(genes+" "+id+"Gene")}</genes>')
    stages=''
    for i,(threshold,title) in enumerate(zip([1,21,61,151,301],ranks.split(','))):
        mods=stats(WorkSpeedGlobal=round(.02*i,3),**{stat:round(float(n)*i/6,3)})
        stages+=f'<li><minSeverity>{threshold}</minSeverity><label>{title}</label><statOffsets>{mods}</statOffsets></li>'
    add('Ranks','HediffDef',id+'_Service',faction,'Служебное звание. За каждую ступень даётся 2% к скорости работы и усиливается особенность линии.',f'<hediffClass>CinderForge.ServiceRank</hediffClass><isBad>false</isBad><initialSeverity>1</initialSeverity><maxSeverity>301</maxSeverity><stages>{stages}</stages>')
profiles={
'laser':(10,.2,94,31,3,9,.9,1.6,.7,'Shot_ChargeRifle'),
'bolt':(19,.34,65,26,2,13,1.3,1.95,.66,'Shot_SniperRifle'),
'sniper':(31,.42,98,41,1,1,2.4,2.1,.84,'ChargeLance_Fire'),
'dakka':(10,.16,60,23,7,6,1.2,2.4,.42,'Shot_Minigun'),
'pulse':(16,.32,87,34,2,9,1.45,1.8,.78,'Shot_ChargeRifle'),
'swarm':(8,.19,80,24,5,5,.65,1.6,.6,'Shot_MachinePistol'),
'shard':(12,.26,72,25,4,8,1,1.85,.61,'Shot_NeedleGun'),
'heat':(34,.7,50,16,1,1,1.2,1.95,.78,'InfernoCannon_Fire'),
'gauss':(23,.6,80,29,1,1,1,1.65,.8,'ChargeLance_Fire')}
loyal=['Marine']+[x[0] for x in chapters]
traitors='Chaos Khorne Nurgle Tzeentch Slaanesh Word Night Warrior Alpha'.split()
seeds=loyal+['Grey']+traitors
colors={}
for i,row in enumerate(lines):
    k,race,faction,trait,bonus,desc,genes,ranks,study,gun,blade,suit,color,profile=row
    colors[k]=color
    id='CF_'+k
    lineage(*row[:8])
    col,school,bench,y=next((j,key,bench,keys.split().index(k)) for j,(key,title,bench,keys) in enumerate(schools) if k in keys.split())
    x=1.6+col*5
    tech(id+'Tech',study,f'{faction}. Производство: {bench}. Оружие: {gun}, {blade}.',x,y,'CF_'+school,950+i%5*150)
    tech(id+'ArmorTech',suit,f'Защита для бойцов фракции «{faction}». Встроенная система усиливает признак «{trait}».',x+1.6,y,id+'Tech MicroelectronicsBasics',1700+i%4*200)
    dmg,ap,speed,dist,count,delay,warm,cool,acc,sound=profiles[profile]
    dmg+=i%3-1
    dist+=i%4-1
    hit='Burn' if profile=='heat' else 'Bullet'
    add('Arms','ThingDef',id+'Shot','заряд: '+gun,'',graphic('Trace'+k)+f'<projectile><damageDef>{hit}</damageDef><damageAmountBase>{dmg}</damageAmountBase><armorPenetrationBase>{ap}</armorPenetrationBase><speed>{speed}</speed></projectile>','BaseBullet')
    costs=stats(Steel=45+5*count,ComponentIndustrial=5+i%3,Plasteel=10+i%5*3)
    add('Arms','ThingDef',id+'Gun',gun,f'{faction}. Технология: {study}. Дальность — {dist}, выстрелов за цикл — {count}.',graphic('Gun'+k)+recipe(id+'Tech',6)+f'''
    <soundInteract>Interact_Rifle</soundInteract><weaponTags Inherit="False"><li>{id}Arms</li></weaponTags>
    <statBases><WorkToMake>{26000+dmg*350}</WorkToMake><Mass>{3+i%5*.5}</Mass><AccuracyTouch>{.4 if profile=='sniper' else .73}</AccuracyTouch><AccuracyShort>{min(.86,acc+.12):.2f}</AccuracyShort><AccuracyMedium>{acc}</AccuracyMedium><AccuracyLong>{acc if profile=='sniper' else acc-.1:.2f}</AccuracyLong><RangedWeapon_Cooldown>{cool}</RangedWeapon_Cooldown></statBases>
    <costList>{costs}</costList><verbs><li><verbClass>Verb_Shoot</verbClass><hasStandardCommand>true</hasStandardCommand><defaultProjectile>{id}Shot</defaultProjectile><warmupTime>{warm}</warmupTime><range>{dist}.9</range><burstShotCount>{count}</burstShotCount><ticksBetweenBurstShots>{delay}</ticksBetweenBurstShots><soundCast>{sound}</soundCast><soundCastTail>GunTail_Medium</soundCastTail><muzzleFlashScale>9</muzzleFlashScale></li></verbs>
    <tools><li><label>приклад</label><capacities><li>Blunt</li></capacities><power>9</power><cooldownTime>2</cooldownTime></li></tools>''','BaseHumanMakeableGun')
    power=18+i%7*2
    mode='Blunt' if k in ['Votann','Tzeentch','Cult'] else 'Stab' if k in ['Masque','Gold','Guard'] else 'Cut'
    add('Arms','ThingDef',id+'Blade',blade,f'{faction}. Оружие ближнего боя. Требуется исследование «{study}».',graphic('Blade'+k)+recipe(id+'Tech',5)+f'''
    <statBases><WorkToMake>{power*900}</WorkToMake><Mass>{power/10}</Mass></statBases><costList><Steel>40</Steel><Plasteel>{power}</Plasteel><ComponentIndustrial>3</ComponentIndustrial></costList><equippedAngleOffset>-65</equippedAngleOffset>
    <tools><li><label>ударная часть</label><capacities><li>{mode}</li></capacities><power>{power}</power><armorPenetration>{.22+i%5*.05:.2f}</armorPenetration><cooldownTime>{power/10-.15:.2f}</cooldownTime></li></tools>''','BaseMeleeWeapon_Sharp_Quality')
    stat,n=bonus.split()
    rgb=tuple(int(color[j:j+2],16) for j in (0,2,4))
    weight=1+(i%4)
    add('Armor','ThingDef',id+'Suit',suit,f'{faction}. Полный комплект защиты туловища и конечностей. Усиление: {trait}.',recipe(id+'ArmorTech',8)+f'''
    <statBases><ArmorRating_Sharp>{.82+.1*weight:.2f}</ArmorRating_Sharp><ArmorRating_Blunt>{.32+.045*weight:.2f}</ArmorRating_Blunt><Mass>{6+weight*2}</Mass></statBases><costList Inherit="False"><Plasteel>{55+weight*12}</Plasteel><ComponentSpacer>{weight+1}</ComponentSpacer><Steel>50</Steel></costList>
    <equippedStatOffsets Inherit="False">{stats(**{stat:round(float(n)*.6,3)})}{'' if stat=='MoveSpeed' else stats(MoveSpeed=-weight*.1)}</equippedStatOffsets>
    <colorGenerator Class="ColorGenerator_Single" Inherit="False"><color>{rgb}</color></colorGenerator><thingSetMakerTags Inherit="False"/><tradeTags Inherit="False"/><apparel><tags><li>{id}Uniform</li></tags></apparel>''','ApparelArmorPowerBase')
    add('Armor','ThingDef',id+'Helm','шлем: '+faction,'Герметичная защита головы. Подходит к комплекту «'+suit+'».',recipe(id+'ArmorTech',7)+f'''
    <statBases><ArmorRating_Sharp>{.82+.1*weight:.2f}</ArmorRating_Sharp><ArmorRating_Blunt>{.32+.045*weight:.2f}</ArmorRating_Blunt></statBases>
    <colorGenerator Class="ColorGenerator_Single" Inherit="False"><color>{rgb}</color></colorGenerator><thingSetMakerTags Inherit="False"/><tradeTags Inherit="False"/><apparel><tags><li>{id}Uniform</li></tags></apparel>''','ApparelArmorHelmetPowerBase')
    enemy='<permanentEnemy>true</permanentEnemy>' if school=='Warp' or k in ['Ork','Hive','Dark'] else '<naturalEnemy>true</naturalEnemy>' if k in ['Cult','Necron','Grot'] else ''
    xml=''
    for role,level,cost in [('Troop',1,95),('Elite',3,210)]:
        armor=f'<apparelRequired><li>{id}Suit</li><li>{id}Helm</li></apparelRequired><apparelAllowHeadgearChance>1</apparelAllowHeadgearChance>' if level==3 else ''
        add('Factions','PawnKindDef',id+role,ranks.split(',')[level],'',f'<initialResistanceRange>{"6~10" if level==1 else "12~21"}</initialResistanceRange><defaultFactionDef>{id}Faction</defaultFactionDef><combatPower>{cost}</combatPower><apparelMoney>{400 if level==1 else 3500}~{700 if level==1 else 5000}</apparelMoney><weaponMoney>2000~3000</weaponMoney><weaponTags Inherit="False"><li>{id}Arms</li></weaponTags>{armor}','MercenaryGunnerBase')
    opts=f'<Villager>2</Villager><{id}Troop>8</{id}Troop><{id}Elite>2</{id}Elite>'
    for kind in ['Combat','Peaceful','Settlement']:
        xml+=f'<li><kindDef>{kind}</kindDef><options>{opts}</options></li>'
    xml+=f'<li><kindDef>Trader</kindDef><traders><Town_Trader>1</Town_Trader></traders><carriers><Muffalo>1</Muffalo></carriers><guards>{opts}</guards></li>'
    chance=f'<{id}>1</{id}>' if k!='Marine' else '<CF_Marine>0.2</CF_Marine>'+''.join(f'<CF_{c}>0.1</CF_{c}>' for c in loyal[1:])
    out.setdefault("Names",[]).append(f"<RulePackDef><defName>{id}Name</defName><rulePack><rulesStrings><li>r_name->{faction}</li></rulesStrings></rulePack></RulePackDef>")
    add('Factions','FactionDef',id+'Faction',faction,desc+f' Вооружение: {gun}.',f'''
    <factionNameMaker>{id}Name</factionNameMaker><factionIconPath>Cinder/{k}</factionIconPath><colorSpectrum><li>{rgb}</li></colorSpectrum><pawnSingular>{race}</pawnSingular><pawnsPlural>{faction}</pawnsPlural><leaderTitle>{ranks.split(",")[-1]}</leaderTitle>
    <requiredCountAtGameStart>0</requiredCountAtGameStart><startingCountAtWorldCreation>{int(k in ['Marine','Ork','Tau','Eldar','Chaos'])}</startingCountAtWorldCreation><maxConfigurableAtWorldCreation>1</maxConfigurableAtWorldCreation><configurationListOrderPriority>{70+i}</configurationListOrderPriority>{enemy}
    <xenotypeSet Inherit="False"><xenotypeChances>{chance}</xenotypeChances></xenotypeSet><pawnGroupMakers Inherit="False">{xml}</pawnGroupMakers>''','OutlanderFactionBase')

for k,name,prim,bonus,extra,color in chapters:
    colors[k]=color
    lineage(k,'Астартес: '+name,name,'геносемя '+prim,bonus,'Орден «'+name+'». Линия примарха '+prim+' меняет боевые и трудовые качества носителя.',lines[1][6].replace('AptitudeStrong_Shooting','AptitudePoor_Plants')+' '+extra,lines[1][7])
for k in seeds:
    id='CF_'+k
    school='Warp' if k in traitors else 'Core'
    study='CF_DarkSeed' if k in traitors else 'CF_Seed'
    name='Ультрамарины' if k=='Marine' else next(c[1] for c in chapters if c[0]==k) if k in loyal else next(c[2] for c in lines if c[0]==k)
    seed=id+'Seed'
    add('Seeds','ThingDef',seed,'геносемя: '+name,'Стабилизированный образец. Назначьте посвящение взрослому базовому человеку через вкладку операций.',graphic('Seed'+k)+recipe(study,10)+'''
    <stackLimit>5</stackLimit><thingCategories><li>Manufactured</li></thingCategories><statBases><WorkToMake>58000</WorkToMake><Mass>0.4</Mass><MaxHitPoints>80</MaxHitPoints><MarketValue>1600</MarketValue></statBases>
    <costList><MedicineIndustrial>8</MedicineIndustrial><ComponentSpacer>3</ComponentSpacer><Gold>25</Gold><Plasteel>40</Plasteel></costList>''','ResourceBase')
    add('Seeds','RecipeDef','Induct_'+id,'посвящение: '+name,'Необратимое изменение ксенотипа взрослого базового человека без ксеногенов. Операция может закончиться неудачей.',f'''
    <workerClass>CinderForge.Induction</workerClass><jobString>Имплантация геносемени.</jobString><researchPrerequisite>{study}</researchPrerequisite><workAmount>6000</workAmount><targetsBodyPart>false</targetsBodyPart>
    <recipeUsers><li>Human</li></recipeUsers><skillRequirements><Medicine>10</Medicine></skillRequirements>
    <ingredients><li><filter><thingDefs><li>{seed}</li></thingDefs></filter><count>1</count></li><li><filter><categories><li>Medicine</li></categories></filter><count>3</count></li></ingredients>
    <fixedIngredientFilter><thingDefs><li>{seed}</li></thingDefs><categories><li>Medicine</li></categories></fixedIngredientFilter>''','SurgeryFlesh')
for k,name,bonus,desc in rows('orders.txt'):
    stat,n=bonus.split()
    add('Orders','HediffDef','CF_'+k+'Order',name,desc+'.',f'''
    <hediffClass>HediffWithComps</hediffClass><isBad>false</isBad>
    <comps><li Class="HediffCompProperties_Disappears"><disappearsAfterTicks>2500</disappearsAfterTicks><showRemainingTime>true</showRemainingTime></li></comps>
    <stages><li><statOffsets>{stats(**{stat:n})}</statOffsets></li></stages>''')
from collections import Counter
for key,title,team,weapons,extra,story in rows('starts.txt'):
    roster=Counter(team.split())
    counts=''.join(f'<li><xenotype>CF_{k}</xenotype><count>{n}</count><description>{next((r[1] for r in lines if r[0]==k),"Космический Волк")}</description><requiredAtStart>true</requiredAtStart><allowedDevelopmentalStages>Adult</allowedDevelopmentalStages></li>' for k,n in roster.items())
    summary='Отряд: '+', '.join(next((r[1] for r in lines if r[0]==k),'Космический Волк')+' × '+str(n) for k,n in roster.items())+'.'
    parts=f'''<li Class="ScenPart_ConfigPage_ConfigureStartingPawns_Xenotypes"><def>ConfigurePawnsXenotypes</def><pawnChoiceCount>8</pawnChoiceCount><customSummary>{summary}</customSummary><xenotypeCounts>{counts}</xenotypeCounts></li>
    <li Class="ScenPart_PlayerPawnsArriveMethod"><def>PlayerPawnsArriveMethod</def><method>DropPods</method><visible>false</visible></li>
    <li Class="ScenPart_GameStartDialog"><def>GameStartDialog</def><text>{story}</text><closeSound>GameStartSting</closeSound></li>'''
    loot=Counter(Silver=230,MealSurvivalPack=len(team.split())*18,Steel=320,WoodLog=180,ComponentIndustrial=20,MedicineIndustrial=15)
    for w in weapons.split():loot['CF_'+w]+=1
    for entry in extra.split():
        name,_,n=entry.partition(':')
        loot[name if n else 'CF_'+name]+=int(n or 1)
    for item,n in loot.items():
        parts+=f'<li Class="ScenPart_StartingThing_Defined"><def>StartingThing_Defined</def><thingDef>{item}</thingDef><count>{n}</count></li>'
    add('Scenarios','ScenarioDef','CF_Start'+key,'40K • '+title,story,f'<scenario><summary>{summary}</summary><parts>{parts}</parts></scenario>','ScenarioBase')
for group,items in out.items():
    doc=ET.fromstring('<Defs>'+''.join(items)+'</Defs>')
    ET.indent(doc)
    ET.ElementTree(doc).write(root/'Defs'/(group+'.xml'),encoding='utf-8',xml_declaration=True)

# Original sprites in 64-unit grid.
def canvas(width=64,height=64):
    global im,d
    im=Image.new('RGBA',(width,height))
    d=ImageDraw.Draw(im)
black='#10121b'; steel='#687584'; gold='#e6ac58'; light='#c8d6dd'
def box(rect,c,edge=black,w=2):d.rectangle(rect,c,edge,w)
def poly(p,c,w=2):d.polygon(p,c,black,w)
def save(key):
    im.resize((im.width*2,im.height*2),Image.Resampling.NEAREST).save(root/'Textures/Cinder'/(key+'.png'))
for i,(k,h) in enumerate(colors.items()):
    c='#'+h
    canvas()
    pts=lambda n,r,start=0:[(round(32+r*math.cos(j*2*math.pi/n+start)),round(32+r*math.sin(j*2*math.pi/n+start))) for j in range(n)]
    poly(pts(4+i%5,31,-math.pi/2),c)
    poly(pts(4+i%5,24,-math.pi/2),black)
    d.line(pts(3+i%4,19,i*.5)+pts(3+i%4,19,i*.5)[:1],c,3)
    poly([(32,8),(39+i%6,31),(32,55),(25-i%6,31)],gold if i%2 else light)
    d.ellipse((27,26,37,36),c,black,2)
    save(k)
    if k in seeds:
        canvas()
        box((16,8,47,56),steel)
        box((20,12,43,52),'#25313d')
        d.ellipse((24,17,39,45),c,black,2)
        d.line((27,18,36,26,27,34,36,43),light,2)
        for y in [5,48]:
            box((14,y,49,y+10),c)
            d.line((18,y+3,45,y+3),gold,2)
        save('Seed'+k)
    if i>=len(lines):continue
    canvas()
    d.ellipse((2,29,61,35),c)
    d.line((29,32,60,32),'white',2)
    save('Trace'+k)
    canvas()
    end=46-i%5*2
    poly([(1,23),(17,25),(22,32),(4,40)],steel)
    poly([(16,32),(26,32),(21,48),(12,48)],'#48434a')
    poly([(26,31),(34,31),(39,45),(29,47)],steel)
    box((end-5,23,61,30),steel)
    box((55,21,62,32),c)
    if i%3==0:box((15,14,34,21),steel)
    elif i%3==1:poly([(10,23),(16,14),(30,14),(37,23)],c)
    else:box((37,28,54,34),steel)
    box((10,20,end,35),c)
    d.line((13,22,end-2,22),light)
    box((15,25,24,31),gold,black,1)
    for x in range(28,end-2,4):d.line((x,25,x-2,31),black,2)
    save('Gun'+k)
    canvas()
    d.line((5,58,50,13),black,8)
    d.line((6,57,51,12),gold,4)
    if k in ['Votann','Tzeentch','Cult','Khorne','Ork','Tech']:
        poly([(22,15),(35,3),(60,28),(45,42),(40,28)],c)
        d.line((27,15,35,7,56,28),light,2)
    else:
        poly([(13,42),(43,10),(61,2),(54,22),(22,51)],c)
        d.line((21,47,51,20,57,8),light,2)
        for j in range(i%4+2):d.line((24+j*4,36-j*4,28+j*4,39-j*4),black,2)
    d.line((8,33,30,55),black,7)
    d.line((8,33,30,55),steel,3)
    save('Blade'+k)
canvas(144,72)
box((3,19,140,60),'#332e36')
box((5,22,138,52),steel)
for x in [9,104]:
    box((x,7,x+30,64),'#963934')
    box((x+4,11,x+26,32),'#222634')
    for y in [15,20,25]:d.line((x+7,y,x+22,y),gold,2)
    for j in range(3):box((x+5+7*j,39,x+9+7*j,56),steel,black,1)
box((43,10,100,44),black)
for y in range(15,41,5):d.line((47,y,96,y),'#e45728',2)
box((42,45,101,63),'#433c42')
for j in range(7):d.line((46+8*j,60,51+8*j,47),gold,4)
poly([(48,6),(95,6),(88,21),(79,21),(76,31),(67,31),(64,21),(55,21)],steel)
d.ellipse((65,9,78,22),gold,black,2)
for key,c in zip(['Core','Rim','Ancient','Warp'],['#dcad58','#91b268','#51cace','#be4e6b']):
    for x in (9,104):
        box((x,7,x+30,10),c,black,1)
        box((x,33,x+30,38),c,black,1)
    d.ellipse((65,9,78,22),c,black,2)
    save('Forge'+key)




orders={k:(title,effect) for k,title,_,effect in rows('orders.txt')}
assert set(colors)==set(orders)
guide=['# Справочник Рубежа','', 'В таблицах указаны приказы второго ранга. С четвёртого ранга их эффекты распространяются на союзников рядом с командиром. Правила игры и пороги званий приведены в [руководстве](README.md).','']
for key,title,bench,keys in schools:
    guide+=['## '+bench.capitalize(),'','Исследование «'+title+'».','','| Фракция | Ксенотип и ранги | Технология и снаряжение | Приказ |','|---|---|---|---|']
    for k in keys.split():
        _,race,faction,trait,bonus,desc,genes,ranks,study,gun,blade,suit,color,profile=next(r for r in lines if r[0]==k)
        action,effect=orders[k]
        guide.append(f'| **{faction}** | {race} · {ranks.replace(",", " → ")} | {study} · {gun}, {blade}, {suit} | **{action}** · {effect} |')
    guide.append('')
guide+=['## Геносемя первого основания','','Звания от неофита до капитана общие для девяти орденов. У каждого ордена свой приказ. Для Серых Рыцарей и предательских легионов см. таблицы выше.','','| Орден | Геносемя | Приказ |','|---|---|---|']
for k,name,prim,*rest in [['Marine','Ультрамарины','Жиллимана']]+chapters:
    action,effect=orders[k]
    guide.append(f'| {name} | {prim} | {action} · {effect} |')
guide+=['','## Стартовые сценарии','']
for k,title,team,weapons,extra,story in rows('starts.txt'):
    guide.append(f'- **{title}** · {story}')
(root/'Codex.md').write_text('\n'.join(guide)+'\n','utf-8')

import expansion013

import expansion014

import expansion020

import expansion0201

import expansion022
