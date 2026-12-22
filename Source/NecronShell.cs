using System;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;
using Verse.AI;

namespace CinderForge;

public static class NecronShell
{
    public static bool Metal(Pawn p) => p?.def?.defName == "CF_NecronShell";
    public static void Install(object harmony, Type hm, MethodInfo patch)
    {
        void Hook(Type type,string name,string callback,bool prefix=true)
        {
            try {
                var target=type.GetMethods(BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).Single(m=>m.Name==name);
                var args=new object[patch.GetParameters().Length];
                args[0]=target;
                args[prefix?1:2]=Activator.CreateInstance(hm,typeof(NecronShell).GetMethod(callback));
                patch.Invoke(harmony,args);
            } catch(Exception e) { Log.Error("[CinderForge] "+name+" "+e.GetBaseException()); }
        }
        ShellPresentation.Install((HarmonyLib.Harmony)harmony);
        Hook(typeof(PawnCapacityUtility),"CalculateCapacityLevel",nameof(Neutral));
        Hook(typeof(PawnCapacityUtility),"CalculateCapacityLevel",nameof(Power),false);
        Hook(typeof(PawnGenerator),"GenerateGenes",nameof(Assemble),false);
        Hook(typeof(PawnGenerator),"GeneratePawnRelations",nameof(AllowOrganic));
        Hook(typeof(Pawn_RelationsTracker),"AddDirectRelation",nameof(Relation));
        Hook(typeof(Pawn_RelationsTracker),"SecondaryRomanceChanceFactor",nameof(Romance));
        Hook(typeof(Pawn_RelationsTracker),"SecondaryLovinChanceFactor",nameof(Romance));
        Hook(typeof(InteractionWorker_RomanceAttempt),"RandomSelectionWeight",nameof(Pair));
        Hook(typeof(InteractionWorker_RomanceAttempt),"SuccessChance",nameof(Pair));
        Hook(typeof(HealthAIUtility),"ShouldSeekMedicalRest",nameof(AllowOrganic));
        Hook(typeof(HealthAIUtility),"ShouldSeekMedicalRestUrgent",nameof(AllowOrganic));
        Hook(typeof(Pawn_HealthTracker),"HasHediffsNeedingTendByPlayer",nameof(OrganicPatient));
        Hook(typeof(PawnApparelGenerator),"GenerateStartingApparelFor",nameof(Armor),false);
        Hook(typeof(ThoughtUtility),"CanGetThought",nameof(Thought));
        Hook(typeof(Pawn_IdeoTracker),"get_CertaintyChangeFactor",nameof(AdultCertainty));
        Hook(typeof(MentalStateHandler),nameof(MentalStateHandler.TryStartMentalState),nameof(BlockPyromania));
        Hook(typeof(TraitSet),nameof(TraitSet.GainTrait),nameof(BlockPyromaniacTrait));
        Hook(typeof(GatheringsUtility),nameof(GatheringsUtility.ShouldPawnKeepGathering),nameof(AllowGathering));
        Hook(typeof(HealthAIUtility),"ShouldBeTendedNowByPlayer",nameof(AllowOrganic));
        Hook(typeof(HealthAIUtility),"ShouldBeTendedNowByPlayerUrgent",nameof(AllowOrganic));
        Hook(typeof(Pawn_AgeTracker),"get_BiologicalTicksPerTick",nameof(Age));
    }
    // Vanilla skips starting apparel for non-organic races.
    public static void Armor(Pawn __0)
    {
        if (!Metal(__0) || __0.kindDef?.defName!="CF_NecronElite") return;
        foreach (var def in __0.kindDef.apparelRequired)
        {
            if (__0.apparel.WornApparel.Any(a=>a.def==def) || !ApparelUtility.HasPartsToWear(__0,def)) continue;
            var armor=(Apparel)ThingMaker.MakeThing(def,GenStuff.DefaultStuffFor(def));
            __0.apparel.Wear(armor,false);
        }
    }
    public static bool AllowGathering(Pawn __0,GatheringDef __1,ref bool __result)
    {
        if(!Metal(__0) || __1?.defName!="Party") return true;
        __result=false;
        return false;
    }

    // The chassis has a single adult life stage. Apply the adult ideology
    // multiplier without querying a nonexistent human child stage.
    public static bool AdultCertainty(Pawn ___pawn,ref float __result)
    {
        if(!Metal(___pawn)) return true;
        __result=1f;
        return false;
    }

    public static bool BlockPyromaniacTrait(Pawn ___pawn,Trait __0) =>
        __0?.def?.defName!="Pyromaniac" || (!Metal(___pawn) && !NecronMind.IsNecron(___pawn));

    public static bool BlockPyromania(Pawn ___pawn,MentalStateDef __0,ref bool __result)
    {
        if(!Metal(___pawn) || __0?.defName!="FireStartingSpree") return true;
        __result=false;
        return false;
    }

    public static bool OrganicPatient(Pawn ___pawn) => !Metal(___pawn);
    public static bool Age(Pawn ___pawn) => !Metal(___pawn);
    public static bool AllowOrganic(Pawn __0) => !Metal(__0);
    public static bool Pair(Pawn __0,Pawn __1) => !Metal(__0) && !Metal(__1);
    public static bool Romance(Pawn ___pawn,Pawn __0) => !Metal(___pawn) && !Metal(__0);
    public static bool Relation(Pawn ___pawn,PawnRelationDef __0,Pawn __1)
        => Romance(___pawn,__1) || __0.defName is not ("Spouse" or "Fiance" or "Lover" or "ExLover" or "ExSpouse" or "Parent" or "Child" or "Sibling");
    public static bool Thought(Pawn __0,ThoughtDef __1)
    {
        if (!Metal(__0) || __1==null) return true;
        if (NecronProtocols.Suppressed(__0) && !__1.IsSocial) return false;
        string id=__1.defName;
        return !(ShellPresentation.OrganicThought(id) || id.StartsWith("Ate") || id.StartsWith("Slept") || id.Contains("Sleep") ||
            id.Contains("Bedroom") || id.Contains("Lover") || id.Contains("Spouse") ||
            id.Contains("Comfort") || id.Contains("Lovin") || id.Contains("Recreation") ||
            id.StartsWith("ObservedLaying") || id.StartsWith("WitnessedDeath") || id is "EnvironmentDark" or "Greedy" or "Recluse" or "AttendedParty" or "NeedFood" or "NeedJoy" or "NeedRest" or "SharedBed" or "JoyActivityInImpressiveRecRoom" or "WantToSleepWithSpouseOrLover" or "Hungry" or "Tired" or "Joy" or "Pain" or "Naked" or "SoakingWet");
    }
    public static bool Neutral(HediffSet __0,PawnCapacityDef __1,ref float __result)
    {
        if (!Metal(__0.pawn) || __1.defName is not ("BloodPumping" or "BloodFiltration" or "Breathing" or "Eating" or "Metabolism")) return true;
        __result=1f;
        return false;
    }
    public static void Power(HediffSet __0,PawnCapacityDef __1,ref float __result)
    {
        if (!Metal(__0.pawn) || __1!=PawnCapacityDefOf.Consciousness) return;
        float energy=0.5f;
        foreach(var part in __0.pawn.RaceProps.body.AllParts)
        {
            string key=part.def.defName;
            if(key is not ("CF_Core" or "CF_Matrix" or "CF_Conduit")) continue;
            float fraction=__0.PartIsMissing(part)?0:__0.GetPartHealth(part)/part.def.GetMaxHealth(__0.pawn);
            if(key=="CF_Conduit") energy+=0.25f*fraction;
            else if(fraction<=0.1f) { __result=0; return; }
            else if(key=="CF_Core") __result*=fraction;
        }
        __result*=energy;
    }
    static readonly FieldInfo Stage=typeof(Pawn_AgeTracker).GetField("cachedLifeStageIndex",BindingFlags.NonPublic|BindingFlags.Instance);
    static readonly string[] Roots={"Сех","Нем","Хат","Тах","Ори","Кхеп","Ану","Неф"};
    static readonly string[] Ends={"отеп","рак","мен","тек","арис","мех","атон","ес"};
    // Only during generation, before relations and starting injuries. Never swap a loaded body.
    public static void Assemble(Pawn __0,PawnGenerationRequest __2)
    {
        var p=__0;
        if(p.genes?.Xenotype?.defName!="CF_Necron" || p.def!=ThingDefOf.Human) return;
        if(p.health.hediffSet.hediffs.Any(h=>h.Part!=null)) return;
        p.def=ThingDef.Named("CF_NecronShell");
        NecronMind.Chassis(p);
        p.health.hediffSet.DirtyCache();
        // The adult shell has one stage. Avoid a second human adulthood event.
        Stage.SetValue(p.ageTracker,0);
        p.ageTracker.AgeBiologicalTicks=25L*3600000;
        p.ageTracker.AgeChronologicalTicks=(60000000L+p.thingIDNumber%10000)*3600000;
        if(__2.FixedBirthName==null)
        {
            int id=Math.Abs(p.thingIDNumber);
            p.Name=new NameTriple(Roots[id%8]+Ends[id/8%8],null,"Сарех-"+id);
        }
        ShellPresentation.Initialize(p);
        p.needs.AddOrRemoveNeedsAsAppropriate();
        NecronIdentity.Normalize(p);
    }
}
