"""XML-only expansion; called after base generation. No new runtime classes."""
from pathlib import Path
import xml.etree.ElementTree as E
from copy import deepcopy
root=Path(__file__).resolve().parents[1]
files={n:E.parse(root/'Defs'/f'{n}.xml') for n in ('Genes','Ranks','Orders','Factions')}
def get(group,key): return next(x for x in files[group].getroot() if x.findtext('defName')=='CF_'+key)
def settext(x,k,v):
    n=x.find(k)
    if n is None:n=E.SubElement(x,k)
    n.text=str(v)
def variant(base,key,label,trait,desc,offsets,remove=(),add=()):
    for group,suffix in [('Genes','Gene'),('Genes',''),('Ranks','_Service'),('Orders','Order')]:
        x=deepcopy(get(group,base+suffix));settext(x,'defName','CF_'+key+suffix)
        if group=='Genes':
            settext(x,'label',trait if suffix else label);settext(x,'description',desc)
            if suffix:
                s=x.find('statOffsets');s.clear()
                for k,v in offsets.items():settext(s,k,v)
            else:
                settext(x,'descriptionShort',desc);g=x.find('genes')
                for n in list(g):
                    if n.text in remove:g.remove(n)
                    elif n.text=='CF_'+base+'Gene':n.text='CF_'+key+'Gene'
                for a in add:
                    if a not in [n.text for n in g]:E.SubElement(g,'li').text=a
        else:
            settext(x,'label',label if group=='Ranks' else 'приказ: '+label)
        files[group].getroot().append(x)
variant('Marine','Primaris','ультрамарин-примарис','геносемя примарис','Астартес линии Жиллимана с дополнительными органами Примарис. Пока органы представлены характеристиками, без отдельных имплантов.',{'CarryingCapacity':85,'IncomingDamageFactor':-.36,'MeleeDamageFactor':.85,'MeleeHitChance':.24,'MeleeDodgeChance':.20,'MoveSpeed':.8})
variant('Tzeentch','Rubric','рубрика Тысячи Сынов','прах в доспехе','Душа Астартес заключена в доспехе. В этой версии используется человеческое тело и обычные потребности; управление чародеем ещё не реализовано.',{'IncomingDamageFactor':-.35,'MeleeDamageFactor':.65,'CarryingCapacity':65,'MoveSpeed':-.35},('PsychicAbility_Extreme','AptitudeStrong_Intellectual','Pain_Extra'),('PsychicAbility_Deaf','AptitudeTerrible_Intellectual','Body_Hulk','Robust'))
for key,label,trait,desc,stats,genes in [
('TauEarth','тау касты Земли','инженерная подготовка','Инженеры и производственники Империи Тау.',{'GeneralLaborSpeed':.18,'ResearchSpeed':.15},('AptitudeStrong_Crafting',)),
('TauAir','тау касты Воздуха','лётная подготовка','Пилоты авиации и космических кораблей. Управляемая техника пока не реализована.',{'MoveSpeed':.15,'MeleeHitChance':-.15},()),
('TauWater','тау касты Воды','дипломатическая подготовка','Дипломаты, торговцы и посредники Империи Тау.',{'NegotiationAbility':.25,'SocialImpact':.2},('AptitudeStrong_Social',)),
('TauEthereal','эфирный тау','авторитет эфирного','Руководитель общества Тау. Ауры командования пока не реализованы.',{'SocialImpact':.3,'NegotiationAbility':.15},('AptitudeStrong_Social',))]:
    variant('Tau',key,label,trait,desc,stats,('AptitudeStrong_Shooting','AptitudeStrong_Intellectual'),genes)
variant('Guard','GueVesa','гувеса','подготовка вспомогательных войск','Человек на службе Империи Тау, не биологическая каста тау.',{'ShootingAccuracyPawn':.06},('Immunity_Strong',))
for key,label,desc,stats in [('DaemonKhorne','демон Кхорна','Воплощение ярости Кхорна, без Гвоздей Мясника.',{'MeleeDamageFactor':.8,'MeleeHitChance':.2}),('DaemonNurgle','демон Нургла','Демон разложения и болезней.',{'IncomingDamageFactor':-.35,'ToxicResistance':1,'MoveSpeed':-.4}),('DaemonTzeentch','демон Тзинча','Варп-сущность перемен и колдовства.',{'PsychicSensitivity':.35,'ResearchSpeed':.2}),('DaemonSlaanesh','демон Слаанеш','Варп-сущность скорости и одержимости.',{'MoveSpeed':.8,'MeleeDodgeChance':.25})]:
    variant('Daemon',key,label,'варп-плоть',desc+' Пока используется человеческая анатомия; уникальные способности не реализованы.',stats)
# Add variants to existing faction pools, retaining original faction IDs.
for base,weights in [('Marine',{'Marine':.15,'Primaris':.15}),('Tau',{'Tau':.65,'TauEarth':.1,'TauAir':.05,'TauWater':.08,'TauEthereal':.02,'GueVesa':.1}),('Tzeentch',{'Tzeentch':.2,'Rubric':.8}),('Daemon',{'Daemon':.2,'DaemonKhorne':.2,'DaemonNurgle':.2,'DaemonTzeentch':.2,'DaemonSlaanesh':.2})]:
    s=get('Factions',base+'Faction').find('xenotypeSet/xenotypeChances')
    if base!='Marine':s.clear()
    else: weights={'Marine':.1,'Primaris':.1}
    for k,v in weights.items():settext(s,'CF_'+k,v)
for n,t in files.items():
    E.indent(t);t.write(root/'Defs'/f'{n}.xml',encoding='utf-8',xml_declaration=True)
