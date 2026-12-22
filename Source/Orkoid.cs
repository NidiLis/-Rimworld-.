using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace CinderForge;

internal enum OrkStage { Young, Adult, Nob, Warboss }

internal static class Orkoid
{
    // Gretchin are not an ork developmental stage. No timed transitions in this release.
    internal static OrkStage Stage(Pawn p) => p.kindDef?.defName=="CF_OrkElite" ? OrkStage.Adult : OrkStage.Young;
    internal static float OrkSize(Pawn p) => Stage(p)==OrkStage.Young ? 1.10f : 1.40f;
    internal static bool Is(Pawn p) => p?.def?.defName is "CF_GrotRace" or "CF_OrkRace";
    static readonly System.Reflection.FieldInfo stageIndex=AccessTools.Field(typeof(Pawn_AgeTracker),"cachedLifeStageIndex");

    internal static void Install(Harmony h)
    {
        void Hook(Type owner,string name,string callback,bool post=false,Type[] args=null)
        {
            var method=AccessTools.Method(owner,name,args) ?? throw new MissingMethodException(owner.FullName,name);
            var patch=new HarmonyMethod(typeof(Orkoid),callback);
            h.Patch(method,post?null:patch,post?patch:null);
        }
        Hook(typeof(PawnGenerator),"GenerateGenes",nameof(Generate),true);
        Hook(typeof(PawnGenerator),"GeneratePawnRelations",nameof(Other));
        Hook(typeof(Pawn_RelationsTracker),"AddDirectRelation",nameof(Relation));
        foreach(var name in new[]{"SecondaryRomanceChanceFactor","SecondaryLovinChanceFactor"})
            Hook(typeof(Pawn_RelationsTracker),name,nameof(Attraction));
        Hook(typeof(Pawn_InteractionsTracker),"TryInteractWith",nameof(Interaction));
        foreach(var worker in new[]{typeof(InteractionWorker_RomanceAttempt),typeof(InteractionWorker_MarriageProposal)})
            Hook(worker,"RandomSelectionWeight",nameof(Pair));
        Hook(typeof(InteractionWorker_RomanceAttempt),"SuccessChance",nameof(Pair));
        Hook(typeof(InteractionWorker_MarriageProposal),"AcceptanceChance",nameof(Pair));
        foreach(var name in new[]{"FianceReadyToStartCeremony","FianceCanContinueCeremony","Married"})
            Hook(typeof(MarriageCeremonyUtility),name,nameof(Pair));
        foreach(var name in new[]{"PregnancyChanceForPartners","PregnancyChanceForPartnersWithoutPregnancyApproach"})
            Hook(typeof(PregnancyUtility),name,nameof(Pair));
        foreach(var name in new[]{"PregnancyChanceForPawn","PregnancyChanceForWoman","PregnancyChanceImplantEmbryo"})
            Hook(typeof(PregnancyUtility),name,nameof(Other));
        Hook(typeof(Pawn_HealthTracker),"AddHediff",nameof(Condition),false,
            new[]{typeof(Hediff),typeof(BodyPartRecord),typeof(DamageInfo?),typeof(DamageWorker.DamageResult)});
        Hook(typeof(ThoughtUtility),"CanGetThought",nameof(Thought));
        Hook(typeof(PawnStyleItemChooser),"RandomHairFor",nameof(Hair),true);
        Hook(typeof(PawnStyleItemChooser),"RandomBeardFor",nameof(Beard),true);
        Hook(typeof(PawnRenderNodeWorker_Head),"OffsetFor",nameof(HeadOffset),true);
        Hook(typeof(PawnRenderNodeWorker),"OffsetFor",nameof(BodyOffset),true);
        Hook(typeof(PawnRenderNode),"HasGraphic",nameof(Layer));
        Hook(typeof(Pawn_AgeTracker),"CheckAgeReversalDemand",nameof(NoReversal));
        Log.Message("[CinderForge] Orkoid physiology active");
    }
    static void Generate(Pawn __0)
    {
        var p=__0;
        var id=p.genes?.Xenotype?.defName;
        if(id is not ("CF_Grot" or "CF_Ork") || p.def!=ThingDefOf.Human) return;
        // Never reinterpret body-part references, including those from previous saves.
        if(p.health.hediffSet.hediffs.Any(x=>x.Part!=null)) return;
        p.def=ThingDef.Named(id+"Race");
        p.health.hediffSet.DirtyCache();
        stageIndex.SetValue(p.ageTracker,0);
        if(p.ageTracker.AgeBiologicalYears<18) {
            p.ageTracker.AgeBiologicalTicks=18L*3600000;
            p.ageTracker.AgeChronologicalTicks=Math.Max(p.ageTracker.AgeBiologicalTicks,p.ageTracker.AgeChronologicalTicks);
        }
        // A stored base colour prevents the engine from inserting a random human pigmentation gene.
        Color pigment=new Color32(169,182,108,255); // Same pigment as the former Skin_Green.
        p.story.SkinColorBase=pigment;
        foreach(var gene in p.genes.GenesListForReading.ToArray())
            if(gene.def.endogeneCategory is EndogeneCategory.Melanin or EndogeneCategory.HairColor)
                p.genes.RemoveGene(gene);
        p.story.SkinColorBase=pigment;
        p.story.skinColorOverride=pigment;
        p.story.bodyType=id=="CF_Grot"?BodyTypeDefOf.Thin:BodyTypeDefOf.Hulk;
        p.story.headType=DefDatabase<HeadTypeDef>.GetNamed(id+"Head");
        p.story.hairDef=HairDefOf.Bald;
        if(p.style!=null) p.style.beardDef=BeardDefOf.NoBeard;
        if(id=="CF_Ork" && Stage(p)==OrkStage.Adult)
            p.health.AddHediff(DefDatabase<HediffDef>.GetNamed("CF_OrkMature"));
        p.needs.AddOrRemoveNeedsAsAppropriate();
    }
    static bool Other(Pawn __0)=>!Is(__0);
    static bool NoReversal(Pawn ___pawn)=>!Is(___pawn);
    static bool Pair(Pawn __0,Pawn __1)=>!Is(__0) && !Is(__1);
    static bool Attraction(Pawn ___pawn,Pawn __0)=>Pair(___pawn,__0);
    static bool Relation(Pawn ___pawn,PawnRelationDef __0,Pawn __1)=>Pair(___pawn,__1)
        || __0.defName is not ("Spouse" or "Fiance" or "Lover" or "ExLover" or "ExSpouse" or "Parent" or "Child" or "Sibling");
    static bool Interaction(Pawn ___pawn,Pawn __0,InteractionDef __1)=>Pair(___pawn,__0)
        || __1?.defName is not ("MarriageProposal" or "RomanceAttempt" or "Breakup");
    static bool Condition(Pawn ___pawn,Hediff __0)
    {
        if(!Is(___pawn) || __0?.def==null) return true;
        var id=__0.def.defName;
        return !id.StartsWith("Pregnan",StringComparison.Ordinal) && id is not ("Labor" or "LaborPushing" or "PostpartumExhaustion" or "Lactating");
    }
    static bool Thought(Pawn __0,ThoughtDef __1)
    {
        if(!Is(__0) || __1==null) return true;
        var id=__1.defName;
        return !(id.Contains("Lovin") || id.Contains("Romance") || id.Contains("Spouse") || id.Contains("Lover")
            || id.Contains("Pregnan") || id.StartsWith("GotMarried",StringComparison.Ordinal) || id.Contains("MarriageProposal"));
    }
    static void HeadOffset(PawnRenderNode __0,PawnDrawParms __1,ref Vector3 __result)
    {
        if(__0 is PawnRenderNode_Head && Is(__1.pawn)) __result.z+=0.055f;
    }
    static void BodyOffset(PawnRenderNode __0,PawnDrawParms __1,ref Vector3 __result)
    {
        if(!Is(__1.pawn)) return;
        // The narrow body PNG has a higher shoulder line than the apparel mesh.
        float shift=__1.pawn.def.defName=="CF_GrotRace"?0.15f:0.11f;
        if(__0 is PawnRenderNode_Body) __result.z-=shift;
        else if(__0 is PawnRenderNode_Apparel { useHeadMesh:false }) __result.z+=shift;
    }
    static bool Layer(PawnRenderNode __instance,Pawn __0) =>
        __instance is not (PawnRenderNode_Hair or PawnRenderNode_Beard or PawnRenderNode_Tattoo) || !Is(__0);
    static void Hair(Pawn __0,ref HairDef __result) { if(Is(__0)) __result=HairDefOf.Bald; }
    static void Beard(Pawn __0,ref BeardDef __result) { if(Is(__0)) __result=BeardDefOf.NoBeard; }
}
