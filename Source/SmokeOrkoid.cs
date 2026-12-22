#if CINDER_TEST
using System;
using System.IO;
using System.Linq;
using Verse;
using RimWorld;
namespace CinderForge;

public partial class SmokeGame
{
    static bool OrkTest => File.Exists(Path.Combine(GenFilePaths.SaveDataFolderPath,"ork210.flag"));
    static void InspectOrganic(Pawn n)
    {
        var set=n.health.hediffSet;
        string stats=string.Join(" ",new[]{"MeleeDamageFactor","MiningSpeed","GeneralLaborSpeed","CarryingCapacity","IncomingDamageFactor","Fertility"}.Select(k=>k+"="+n.GetStatValue(DefDatabase<StatDef>.GetNamed(k))));
        Smoke.Write($"ORGANIC {n.def} {n.kindDef} body={n.RaceProps.body} stage={n.DevelopmentalStage} size={n.BodySize} factor={OrkoidSize.Factor(n)} food={n.needs.food!=null} rest={n.needs.rest!=null} mood={n.needs.mood!=null} head={set.HasHead} inherited={n.genes.Endogenes.Count} {stats}");
        Smoke.Write("Life "+string.Join(" ",DefDatabase<PawnCapacityDef>.AllDefs.Select(c=>c.defName+"="+n.health.capacities.GetLevel(c))));
        Smoke.Write($"Story {n.Name} {n.story.Childhood}/{n.story.Adulthood} traits={n.story.traits.allTraits.Count} crafting={n.skills.GetSkill(SkillDefOf.Crafting).Level} wounds={set.hediffs.Count(x=>x is Hediff_Injury)} genes="+string.Join(",",n.genes.GenesListForReading.Select(g=>g.def)));
    }
    static void RunOrganic(Pawn human)
    {
        var map=human.Map;
        var scenario=DefDatabase<ScenarioDef>.GetNamed("CF_StartScrap").scenario;
        var config=scenario.AllParts.OfType<ScenPart_ConfigPage_ConfigureStartingPawns_Xenotypes>().Single();
        var group=config.xenotypeCounts.Single();
        Pawn Make(PawnKindDef kind,XenotypeDef x) => PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,Faction.OfPlayer,forceGenerateNewPawn:true,forcedXenotype:x,canGeneratePawnRelations:false));
        var pawns=Enumerable.Range(0,group.count).Select(i=>Make(PawnKindDefOf.Colonist,group.xenotype)).ToList();
        foreach(var n in pawns) GenSpawn.Spawn(n,human.Position,map);
        Smoke.Write("CF_StartScrap required="+group.requiredAtStart+" grots="+pawns.Count(n=>n.def.defName=="CF_GrotRace")+" orks="+pawns.Count(n=>n.def.defName=="CF_OrkRace"));
        var ork=DefDatabase<XenotypeDef>.GetNamed("CF_Ork");
        foreach(var id in new[]{"CF_OrkTroop","CF_OrkElite","CF_GrotElite"}) {
            var n=Make(DefDatabase<PawnKindDef>.GetNamed(id),id.Contains("Grot")?group.xenotype:ork);
            GenSpawn.Spawn(n,human.Position,map);
            pawns.Add(n);
        }
        foreach(var n in pawns.Take(1).Concat(pawns.Skip(group.count))) {
            InspectOrganic(n);
            Render(n,n.kindDef.defName);
            if(!n.kindDef.defName.EndsWith("Elite")) Render(n,n.kindDef.defName+"Bare");
            Smoke.Write("Medical "+string.Join(",",n.def.AllRecipes.Select(r=>r.defName)));
            Smoke.Write("Gear "+n.equipment.Primary?.def+" "+string.Join(",",n.apparel.WornApparel.Select(a=>a.def.defName)));
            n.health.AddHediff(DefDatabase<HediffDef>.GetNamed("PregnantHuman"));
            n.relations.AddDirectRelation(PawnRelationDefOf.Lover,human);
            Smoke.Write($"Relations pregnant={PregnancyUtility.GetPregnancyHediff(n)!=null} chance={PregnancyUtility.PregnancyChanceForPartners(n,human)} lover={n.relations.DirectRelationExists(PawnRelationDefOf.Lover,human)} proposal={InteractionWorker_MarriageProposal.AcceptanceChance(human,n)} ceremony={MarriageCeremonyUtility.FianceReadyToStartCeremony(n,human)}");
            var wound=(Hediff_Injury)HediffMaker.MakeHediff(HediffDefOf.Cut,n,n.RaceProps.body.corePart);
            wound.Severity=6;
            n.health.AddHediff(wound);
            Smoke.Write("Cut bleed="+n.health.hediffSet.BleedRateTotal+" treatable="+wound.TendableNow());
            wound.Tended(.8f,1f,1);
            Smoke.Write("Tended="+wound.IsTended()+" bleedAfter="+n.health.hediffSet.BleedRateTotal);
        }
        foreach(var x in new[]{ork,group.xenotype}) {
            var n=Make(PawnKindDefOf.Colonist,x);
            GenSpawn.Spawn(n,human.Position,map);
            n.Kill(null);
            Smoke.Write("Corpse "+n.Corpse?.def+" rot="+(n.Corpse?.TryGetComp<CompRottable>()!=null));
            Render(n,x.defName+"Dead");
        }
        Smoke.Write("Control "+human.def+" head="+human.health.hediffSet.HasHead+" food="+(human.needs.food!=null));
        GameDataSaveLoader.SaveGame("CF_210_test");
        GameDataSaveLoader.LoadGame("CF_210_test");
    }
}
#endif
