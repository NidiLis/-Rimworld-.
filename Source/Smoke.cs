#if CINDER_TEST
using Verse;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using System;
using System.Linq;
using System.IO;
namespace CinderForge;

[StaticConstructorOnStartup]
public static class Smoke
{
    public static void Write(string text) => File.AppendAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "smoke.txt"), text + "\n");
    static Smoke()
    {
        static void Validate<T>() where T: Def
        {
            foreach(var d in DefDatabase<T>.AllDefs.Where(d=>d.defName.Contains("CF_")))
                foreach(var e in d.ConfigErrors()) Write("DEF "+d.defName+" "+e);
        }
        LongEventHandler.ExecuteWhenFinished(() => {
            foreach(var m in Log.Messages.ToList()) Write("LOG "+m.type+" "+m.text);
            Write("Scene "+Current.ProgramState+" Quick "+GenCommandLine.CommandLineArgPassed("quicktest"));
            if(Current.ProgramState==ProgramState.Entry) Write("Start "+QuickStarter.CheckQuickStart());
        });
        Write("Loaded: " + DefDatabase<XenotypeDef>.AllDefs.Count(x => x.defName.StartsWith("CF_")));
        Validate<ThingDef>(); Validate<ResearchProjectDef>(); Validate<GeneDef>();
        Validate<XenotypeDef>(); Validate<HediffDef>(); Validate<RecipeDef>();
        Validate<FactionDef>(); Validate<PawnKindDef>();
        Write("Forge recipes: " + DefDatabase<ThingDef>.AllDefs.Where(d=>d.defName.StartsWith("CF_Forge")).Sum(d=>d.AllRecipes.Count));
        Write("Surgery: " + ThingDefOf.Human.AllRecipes.Count(r=>r.Worker is Induction));
        foreach (var s in DefDatabase<ScenarioDef>.AllDefs.Where(d=>d.defName.StartsWith("CF_Start")))
            Write("Scenario "+s.defName+" "+string.Join(";",s.scenario.ConfigErrors()));
        foreach (var t in DefDatabase<XenotypeDef>.AllDefs.Where(x => x.defName.StartsWith("CF_")))
            Write(t.defName+" metabolism="+ t.genes.Sum(g=>g.biostatMet));
    }
}

public partial class SmokeGame : GameComponent
{
    public SmokeGame(Game game) { Smoke.Write("Game created"); }
    public override void StartedNewGame() => LongEventHandler.ExecuteWhenFinished(Run);
    public override void LoadedGame() => LongEventHandler.ExecuteWhenFinished(() => {
        if(OrkTest) {
            foreach(var n in Find.CurrentMap.mapPawns.AllPawnsSpawned.Where(Orkoid.Is)) InspectOrganic(n);
            foreach(var entry in Log.Messages.ToList().Where(e=>e.type!=LogMessageType.Message)) Smoke.Write("ENDLOG "+entry.text);
            Smoke.Write("ORGANIC RELOAD END");
            return;
        }
        var m=Current.Game.GetComponent<LastStand>();
        Smoke.Write("Reload beacon: "+m.Active+" "+m.Status);
        foreach(var p in Find.CurrentMap.mapPawns.FreeColonistsSpawned)
            foreach(var r in p.health.hediffSet.hediffs.OfType<ServiceRank>())
                Smoke.Write("Reload "+p.genes.Xenotype+" "+r.Label+" cooldown "+r.GetGizmos().FirstOrDefault()?.Disabled);
        foreach(var shell in Find.CurrentMap.mapPawns.FreeColonistsSpawned.Where(NecronShell.Metal)) Check(shell);
        foreach(var msg in Log.Messages.ToList().Where(m=>m.type.ToString()!="Message")) Smoke.Write("ENDLOG "+msg.text);
        Smoke.Write("RELOAD END");
    });
    static void Check(Pawn p)
    {
        var set=p.health.hediffSet;
        Smoke.Write("GENES "+string.Join(",",p.genes.GenesListForReading.Select(g=>g.def.defName))+" inherited="+p.genes.Endogenes.Count+" hair="+p.story.hairDef+" head="+p.story.headType+" hasHead="+set.HasHead+" body="+p.story.bodyType+" beard="+p.style?.beardDef);
        Smoke.Write("CARD "+p.MainDesc(false)+" / "+p.ageTracker.AgeTooltipString+" / "+PawnCapacityDefOf.Manipulation.GetLabelFor(p));
        Smoke.Write("STATS healing="+p.GetStatValue(StatDefOf.InjuryHealingFactor)+" temp="+p.GetStatValue(StatDefOf.ComfyTemperatureMin)+".."+p.GetStatValue(StatDefOf.ComfyTemperatureMax)+" damage="+p.GetStatValue(StatDefOf.IncomingDamageFactor)+" psychic="+p.GetStatValue(StatDefOf.PsychicSensitivity)+" fertility="+p.GetStatValue(StatDefOf.Fertility));
        Smoke.Write("PARTS "+string.Join(",",set.hediffs.Where(h=>h.Part!=null).Select(h=>h.Part.def+"/"+h.LabelBase)));
        
        Smoke.Write($"SHELL {p.def} {p.Name} {p.story.Adulthood} {p.ageTracker.AgeBiologicalYears}/{p.ageTracker.AgeChronologicalYears} food={p.needs.food!=null} rest={p.needs.rest!=null} blood={set.BleedRateTotal} pain={set.PainTotal} dead={p.Dead} violent={!p.WorkTagIsDisabled(WorkTags.Violent)} missing={set.hediffs.Count(h=>h is Hediff_MissingPart)}");
        Smoke.Write(string.Join(" ",DefDatabase<PawnCapacityDef>.AllDefs.Select(c=>c.defName+"="+p.health.capacities.GetLevel(c))));
    }
    static void Render(Pawn p,string tag)
    {
        var r=p.Drawer.renderer;
        r.EnsureGraphicsInitialized();
        void Inspect(PawnRenderNode node)
        {
            if(node.PrimaryGraphic!=null) Smoke.Write(tag+" node="+node.GetType().Name+" path="+node.PrimaryGraphic.path);
            if(node.children!=null) foreach(var child in node.children) Inspect(child);
        }
        Inspect(r.renderTree.rootNode);
        Smoke.Write("Graphic "+tag+" "+r.HeadGraphic?.path+" / "+r.BodyGraphic?.path);
        foreach(var rot in new[]{Rot4.North,Rot4.East,Rot4.South,Rot4.West}) {
            bool bare=tag.EndsWith("Bare");
            var portrait=PortraitsCache.Get(p,new Vector2(192,192),rot,renderHeadgear:!bare,renderClothes:!bare);
            var saved=RenderTexture.active;
            var tex=new Texture2D(portrait.width,portrait.height,TextureFormat.RGBA32,false);
            try {
                RenderTexture.active=portrait;
                tex.ReadPixels(new Rect(0,0,portrait.width,portrait.height),0,0);
                File.WriteAllBytes(Path.Combine(GenFilePaths.SaveDataFolderPath,tag+rot.AsInt+".png"),tex.EncodeToPNG());
            } finally { RenderTexture.active=saved; UnityEngine.Object.Destroy(tex); }
            Smoke.Write("Portrait "+tag+" "+rot+" "+portrait.IsCreated());
        }
    }
    // Controlled temperatures on a disposable pawn only. Test code is excluded from Release.
    static Pawn chamber;
    static float degrees;
    static void Ambient(Thing __instance,ref float __result)
    {
        if(__instance==chamber) __result=degrees;
    }
    static void Chamber(Pawn subject)
    {
        var test=new HarmonyLib.Harmony("rim.cinderforge.test.ambient");
        var target=HarmonyLib.AccessTools.PropertyGetter(typeof(Thing),"AmbientTemperature");
        chamber=subject;
        try {
            test.Patch(target,postfix:new HarmonyLib.HarmonyMethod(typeof(SmokeGame),nameof(Ambient)));
            foreach(float temp in new[]{-80f,120f}) {
                degrees=temp;
                for(int i=0;i<10;i++) subject.health.HealthTickInterval(200);
                Smoke.Write("Exposure C="+subject.AmbientTemperature+" safe="+subject.SafeTemperatureRange().Includes(subject.AmbientTemperature)+" dead="+subject.Dead+" effects="+string.Join(",",subject.health.hediffSet.hediffs.Select(h=>h.def)));
            }
        } finally { test.Unpatch(target,HarmonyLib.HarmonyPatchType.Postfix,test.Id); chamber=null; }
        foreach(string damage in new[]{"Burn","Frostbite"}) {
            var d=DefDatabase<DamageDef>.GetNamed(damage);
            var outcome=subject.TakeDamage(new DamageInfo(d,8,1f,-1,null,subject.RaceProps.body.corePart));
            Smoke.Write("Direct "+damage+" damage="+outcome.totalDamageDealt);
        }
        foreach(var eye in subject.health.hediffSet.GetNotMissingParts().Where(a=>a.def.defName=="CF_Optic").ToArray())
            subject.health.AddHediff(HediffDefOf.MissingBodyPart,eye);
        Smoke.Write("Blind sight="+subject.health.capacities.GetLevel(PawnCapacityDefOf.Sight)+" psychic="+subject.GetStatValue(StatDefOf.PsychicSensitivity));
    }
    void Run()
    {
        try {
            if(File.Exists(Path.Combine(GenFilePaths.SaveDataFolderPath,"legacy.flag"))) {
                Smoke.Write("Read test save from 0.2.8");
                GameDataSaveLoader.LoadGame("CF_028");
                return;
            }
            Smoke.Write("Map count: "+Find.Maps.Count);
            var p=Find.CurrentMap.mapPawns.FreeColonistsSpawned.First();
            if(OrkTest){ RunOrganic(p); return; }
            var n=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,forcedXenotype:DefDatabase<XenotypeDef>.GetNamed("CF_Necron")));
            GenSpawn.Spawn(n,p.Position,p.Map);
            Check(n);
            Smoke.Write("Tooltip "+n.ageTracker.AgeTooltipString+" vacuumHarm="+n.HarmedByVacuum+" DLC="+ModsConfig.OdysseyActive+" fertility="+n.GetStatValue(StatDefOf.Fertility)+" mood="+(n.needs.mood!=null)+" size="+n.BodySize+" toxic="+n.GetStatValue(StatDefOf.ToxicResistance)+" psychic="+n.GetStatValue(StatDefOf.PsychicSensitivity));
            Smoke.Write("Visible "+string.Join(",",DefDatabase<PawnCapacityDef>.AllDefs.Where(c=>PawnCapacityUtility.BodyCanEverDoCapacity(n.RaceProps.body,c))));
            Smoke.Write("Human "+p.def+" food="+(p.needs.food!=null)+" rest="+(p.needs.rest!=null)+" romance="+p.relations.SecondaryRomanceChanceFactor(n));
            Render(n,"base");
            var example=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,forcedXenotype:n.genes.Xenotype,fixedGender:Gender.Female));
            Render(example,"female");
            foreach(string id in new[]{"Expectations","NewColonyOptimism"}) {
                var d=DefDatabase<ThoughtDef>.GetNamed(id);
                var t=ThoughtMaker.MakeThought(d);
                t.pawn=n;
                if(t is Thought_Situational situational) situational.RecalculateState();
                if(t.CurStageIndex>=0) Smoke.Write("Mood "+id+" "+t.LabelCap+" value="+t.MoodOffset()+" base="+t.CurStage.baseMoodEffect);
            }
            Smoke.Write("Proposal="+InteractionWorker_MarriageProposal.AcceptanceChance(p,n)+" wedding="+MarriageCeremonyUtility.FianceReadyToStartCeremony(n,p));
            foreach(string id in new[]{"GroinOrChestUncovered_Disapproved_Female","GroinOrChestUncovered_Disapproved_Male","Naked","NeedFood","SleptInBedroom","WantToSleepWithSpouseOrLover","AteWithoutTable"}) {
                var d=DefDatabase<ThoughtDef>.GetNamedSilentFail(id);
                if(d!=null) Smoke.Write("Thought "+id+" allowed="+ThoughtUtility.CanGetThought(n,d));
            }
            foreach(string id in new[]{"Crush","Cut","Bruise","Crack","Gunshot","Burn"}) {
                var d=DefDatabase<HediffDef>.GetNamed(id);
                Smoke.Write("Injury "+id+" "+HediffMaker.MakeHediff(d,n,n.RaceProps.body.corePart).LabelBase+" human="+HediffMaker.MakeHediff(d,p,p.RaceProps.body.corePart).LabelBase);
            }
            var home=p.Map;
            n.DeSpawn();
            var caravan=CaravanMaker.MakeCaravan(new[]{n},Faction.OfPlayer,home.Tile,true);
            Smoke.Write("Caravan "+caravan.ContainsPawn(n));
            CaravanEnterMapUtility.Enter(caravan,home,_=>p.Position);
            Smoke.Write("Returned "+(n.Spawned && n.Map==home));
            n.ageTracker.AgeTickMothballed(36000000);
            foreach(string id in new[]{"Flu","PregnantHuman","VacuumExposure","BloodLoss","Frail"}) {
                var d=DefDatabase<HediffDef>.GetNamedSilentFail(id);
                if(d!=null) { n.health.AddHediff(d); Smoke.Write(id+" present="+n.health.hediffSet.HasHediff(d)); }
            }
            var wound=(Hediff_Injury)HediffMaker.MakeHediff(HediffDefOf.Cut,n,n.RaceProps.body.corePart);
            wound.Severity=5f;
            n.health.AddHediff(wound);
            NecronPhysiology.Maintain(n);
            Smoke.Write("Alert="+n.health.HasHediffsNeedingTendByPlayer(true));
            Smoke.Write("Repair 5 -> "+wound.Severity+" tend="+HealthAIUtility.ShouldBeTendedNowByPlayer(n));
            foreach(string key in new[]{"CF_Optic","CF_Audio","CF_Grip","CF_Conduit"})
            {
                var target=n.health.hediffSet.GetNotMissingParts().FirstOrDefault(a=>a.def.defName==key);
                if(target!=null) n.health.AddHediff(HediffDefOf.MissingBodyPart,target);
            }
            Check(n);
            foreach(string key in new[]{"CF_Core","CF_Matrix"}) {
                var q=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,forcedXenotype:n.genes.Xenotype));
                GenSpawn.Spawn(q,p.Position,p.Map);
                if(key=="CF_Matrix") Chamber(q);
                q.health.AddHediff(HediffDefOf.MissingBodyPart,q.RaceProps.body.AllParts.First(a=>a.def.defName==key));
                if(q.Corpse!=null && key=="CF_Core") Render(q,"corpse");
                Smoke.Write(key+" dead="+q.Dead+" corpse="+q.Corpse?.def+" rot="+(q.Corpse?.TryGetComp<CompRottable>()!=null)+" meat="+q.RaceProps.meatDef+" leather="+q.RaceProps.leatherDef);
            }
            var sw=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<1000;i++) {n.health.capacities.Notify_CapacityLevelsDirty(); n.health.capacities.GetLevel(PawnCapacityDefOf.Moving);}
            Smoke.Write("1000 dirty+move ms="+sw.ElapsedMilliseconds);
            var part=n.RaceProps.body.AllParts.First(a=>a.def.defName=="CF_Support");
            n.health.AddHediff(HediffDefOf.MissingBodyPart,part);
            n.Name=new NameTriple("Тест","Тест","Династия");
            NecronIdentity.Normalize(n);
            Check(n);
            Service.UpdateRank(n);
            var service=n.health.hediffSet.hediffs.OfType<ServiceRank>().Single();
            var shooting=n.skills.GetSkill(SkillDefOf.Shooting);
            int level=shooting.Level;
            n.story.traits.GainTrait(new Trait(TraitDefOf.Kind));
            foreach(int merit in new[]{1,21,61,62,151,301}) {
                n.skills.GetSkill(SkillDefOf.Intellectual).Level=merit==62?15:3;
                service.Severity=merit;
                NecronIdentity.Normalize(n);
                NecronIdentity.Normalize(n);
                Smoke.Write("Bio "+n.story.Adulthood+" social="+n.skills.GetSkill(SkillDefOf.Social).Aptitude+" sameSkill="+(level==shooting.Level)+" kind="+n.story.traits.HasTrait(TraitDefOf.Kind));
            }
            n.relations.AddDirectRelation(PawnRelationDefOf.Lover,p);
            Smoke.Write("Lover="+n.relations.DirectRelationExists(PawnRelationDefOf.Lover,p)+" moodFood="+ThoughtUtility.CanGetThought(n,DefDatabase<ThoughtDef>.GetNamed("AteWithoutTable"))+" ageRate="+n.ageTracker.BiologicalTicksPerTick);
            var operation=DefDatabase<RecipeDef>.GetNamed("Induct_CF_Marine");
            var doctor=p;
            p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,forcedXenotype:XenotypeDefOf.Baseliner,fixedBiologicalAge:27));
            GenSpawn.Spawn(p,doctor.Position,doctor.Map);
            Smoke.Write("Eligible baseline: "+operation.Worker.AvailableOnNow(p));
            doctor.skills.GetSkill(SkillDefOf.Medicine).Level=20;
            var meds=ThingMaker.MakeThing(ThingDefOf.MedicineIndustrial);
            meds.stackCount=3;
            operation.Worker.ApplyOnPawn(p,null,doctor,new(){meds,ThingMaker.MakeThing(ThingDef.Named("CF_MarineSeed"))},new Bill_Medical(operation,null));
            Smoke.Write("Operation: "+p.genes.Xenotype);
            if (p.genes.Xenotype==XenotypeDefOf.Baseliner) p.genes.SetXenotype(DefDatabase<XenotypeDef>.GetNamed("CF_Marine"));
            p.records.AddTo(RecordDefOf.KillsHumanlikes,65);
            Service.UpdateRank(p);
            var active=p.health.hediffSet.hediffs.OfType<ServiceRank>().Single();
            var cmd=active.GetGizmos().OfType<Command_Action>().First();
            cmd.action();
            Smoke.Write("Order applied: "+p.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("CF_MarineOrder"))+" cooldown "+active.GetGizmos().First().Disabled);
            if (File.Exists(Path.Combine(GenFilePaths.SaveDataFolderPath,"roundtrip.flag")))
            {
                Current.Game.GetComponent<LastStand>().Setup(doctor);
                GameDataSaveLoader.SaveGame("CF_Roundtrip");
                Smoke.Write("Save written");
                GameDataSaveLoader.LoadGame("CF_Roundtrip");
                return;
            }
            int generated=0;
            foreach (var x in DefDatabase<XenotypeDef>.AllDefs.Where(x=>x.defName.StartsWith("CF_"))) {
                p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,forcedXenotype:x));
                Service.UpdateRank(p);
                generated++;
                if (!p.genes.HasActiveGene(DefDatabase<GeneDef>.GetNamed(x.defName+"Gene"))) Smoke.Write("Missing "+x);
            }
            p.records.AddTo(RecordDefOf.KillsHumanlikes,65);
            Service.UpdateRank(p);
            Smoke.Write("Generated="+generated);
            Smoke.Write("Rank: "+p.health.hediffSet.hediffs.OfType<ServiceRank>().Single().Label);
            foreach(var def in DefDatabase<FactionDef>.AllDefs.Where(d=>d.defName.StartsWith("CF_"))) {
                var f=Find.FactionManager.FirstFactionOfDef(def) ?? FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(def));
                if(Find.FactionManager.FirstFactionOfDef(def)==null) {
                    foreach(var existing in Find.FactionManager.AllFactionsListForReading)
                        f.TryMakeInitialRelationsWith(existing);
                    Find.FactionManager.Add(f);
                }
                var id=f.def.defName.Replace("Faction","");
                var q=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(id+"Elite"),f);
                if(id=="CF_Necron") Render(q,"elite");
                Smoke.Write(id+" "+q.def+" "+q.genes.Xenotype+" "+q.equipment.Primary?.def+" "+string.Join(",", q.apparel.WornApparel.Select(a=>a.def.defName)));
            }
            Current.Game.GetComponent<LastStand>().Exercise(doctor);
            foreach(var m in Log.Messages.ToList().Where(m=>m.type==LogMessageType.Error)) Smoke.Write("ERR "+m.text);
            Smoke.Write("END");
        } catch(Exception e) {Smoke.Write(e.ToString());}
    }
}
public partial class LastStand
{
    public void Setup(Pawn p)
    {
        var map=p.Map;
        beacon=(Arsenal)ThingMaker.MakeThing(ThingDef.Named("CF_ForgeCore"));
        beacon.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(beacon,p.Position+new IntVec3(6,0,6),map);
        next=Find.TickManager.TicksGame+30000;
    }
    public void Exercise(Pawn p)
    {
        Setup(p);
        var map=p.Map;
        Smoke.Write("Foes: "+string.Join(",",Enemies.Select(f=>f.Name)));
        for(int i=0;i<3;i++)
        {
            next=0;
            Advance();
            var targets=map.mapPawns.AllPawnsSpawned.Where(t=>t.HostileTo(Faction.OfPlayer)).ToList();
            Smoke.Write("Wave "+wave+" attackers "+targets.Count);
            if(!Active || !fighting || targets.Count==0) break;
            foreach(var t in targets) t.DeSpawn();
            next=0;
            Advance();
        }
        Smoke.Write("Defense complete: "+complete);
    }
}
#endif








