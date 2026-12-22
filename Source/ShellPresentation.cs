using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using static CinderForge.NecronShell;

namespace CinderForge;

internal static class ShellPresentation
{
    internal static void Install(Harmony harmony)
    {
        void Patch(Type type,string method,string handler,int slot=1,Type[] signature=null)
        {
            try {
                var target=AccessTools.Method(type,method,signature) ?? throw new MissingMethodException(type.FullName,method);
                var action=new HarmonyMethod(handler==nameof(Pair)?typeof(NecronShell):typeof(ShellPresentation),handler);
                harmony.Patch(target,slot==0?action:null,slot==1?action:null,slot==2?action:null);
            } catch(Exception e) { Log.Error("[CinderForge] "+method+" "+e.GetBaseException()); }
        }
        Patch(typeof(Pawn_InteractionsTracker),"TryInteractWith",nameof(Interaction),0);
        Patch(typeof(Pawn),"ExposeData",nameof(Loaded));
        Patch(typeof(PawnRenderNodeWorker_Head),"OffsetFor",nameof(HeadOffset));
        Patch(typeof(PawnRenderNodeWorker),"OffsetFor",nameof(BodyOffset));
        Patch(typeof(HediffSet),"get_HasHead",nameof(Head));
        Patch(typeof(PawnRenderNode),"HasGraphic",nameof(OrganicLayer),0);
        Patch(typeof(PawnStyleItemChooser),"RandomHairFor",nameof(Hair),0);
        Patch(typeof(PawnStyleItemChooser),"RandomBeardFor",nameof(Beard),0);
        Patch(typeof(SkillRecord),"get_Aptitude",nameof(Specialization));
        Patch(typeof(ThoughtWorker),"CurrentState",nameof(State),0);
        Patch(typeof(ThoughtWorker),"CurrentSocialState",nameof(Social),0);
        Patch(typeof(Thought),"get_LabelCap",nameof(Title));
        Patch(typeof(Thought),"get_Description",nameof(Description));
        Patch(typeof(InteractionWorker_MarriageProposal),"RandomSelectionWeight",nameof(Pair),0);
        Patch(typeof(InteractionWorker_MarriageProposal),"AcceptanceChance",nameof(Pair),0);
        foreach(var method in new[]{"FianceReadyToStartCeremony","FianceCanContinueCeremony","Married"})
            Patch(typeof(MarriageCeremonyUtility),method,nameof(Pair),0);
        Patch(typeof(Pawn_AgeTracker),"get_AgeNumberString",nameof(Years),0);
        Patch(typeof(Pawn_AgeTracker),"get_AgeTooltipString",nameof(AgeInfo),0);
        Patch(typeof(Pawn),"MainDesc",nameof(Identity),0);
        Patch(typeof(Hediff_Injury),"get_LabelBase",nameof(Damage));
        Patch(typeof(Hediff_MissingPart),"get_LabelBase",nameof(Damage));
        Patch(typeof(PawnCapacityDef),"GetLabelFor",nameof(Capacity),1,new[]{typeof(Pawn)});
        Patch(typeof(HealthCardUtility),"DrawOverviewTab",nameof(Overview),2);
        Patch(typeof(HealthCardUtility),"DrawHediffListing",nameof(Listing),2);
        Patch(typeof(GeneUIUtility),"DrawGenesInfo",nameof(GenesPanel),2);
        // The small tab button is drawn inside a local function in RimWorld 1.7.
        var button=AccessTools.GetDeclaredMethods(typeof(InspectPaneUtility)).FirstOrDefault(m=>m.Name.StartsWith("<DoTabs>g__Do|"));
        if(button!=null) Patch(button.DeclaringType,button.Name,nameof(TabLabel),2);
        else Log.Warning("[CinderForge] Health tab caption unavailable");
        Log.Message("[CinderForge] 0.2.9 shell presentation installed");
    }

    // Only the nine former xenogenes and vanilla pigmentation are migration targets.
    static readonly HashSet<string> legacy=new() {
        "Skin_SlateGray","Body_Thin","Hair_BaldOnly","Beard_NoBeardOnly","PsychicAbility_Deaf",
        "WoundHealing_SuperFast","Pain_Reduced","AptitudeTerrible_Social","AptitudeTerrible_Plants"
    };
    public static void Initialize(Pawn p)
    {
        if(!Metal(p) || p.genes==null || p.story==null) return;
        Color metal=Color.white; // Existing art already contains metal shading and green optics.
        p.story.SkinColorBase=metal;
        foreach(var g in p.genes.GenesListForReading.ToArray())
            if(legacy.Contains(g.def.defName) || g.def.endogeneCategory is EndogeneCategory.Melanin or EndogeneCategory.HairColor)
                p.genes.RemoveGene(g);
        p.story.SkinColorBase=metal;
        p.story.skinColorOverride=metal;
        p.story.bodyType=BodyTypeDefOf.Thin;
        p.story.hairDef=HairDefOf.Bald;
        if(p.style!=null) p.style.beardDef=BeardDefOf.NoBeard;
        p.story.headType=DefDatabase<HeadTypeDef>.GetNamed("CF_NecronHead");
    }
    static void Loaded(Pawn __instance)
    {
        if(Scribe.mode==LoadSaveMode.PostLoadInit && Metal(__instance)) Initialize(__instance);
    }
    static bool Interaction(Pawn ___pawn,Pawn __0,InteractionDef __1)
        => Pair(___pawn,__0) || __1?.defName is not ("MarriageProposal" or "RomanceAttempt" or "Breakup");
    static bool OrganicLayer(PawnRenderNode __instance,Pawn __0)
        => __instance is not (PawnRenderNode_Hair or PawnRenderNode_Beard or PawnRenderNode_Tattoo) || !Metal(__0);
    static bool Hair(Pawn __0,ref HairDef __result)
    {
        if(!Metal(__0)) return true;
        __result=HairDefOf.Bald; return false;
    }
    static bool Beard(Pawn __0,ref BeardDef __result)
    {
        if(!Metal(__0)) return true;
        __result=BeardDefOf.NoBeard; return false;
    }
    // Keep apparel attached to its own branch of the render tree.
    static void HeadOffset(PawnRenderNode __0,PawnDrawParms __1,ref Vector3 __result)
    {
        if(__0 is PawnRenderNode_Head && Metal(__1.pawn)) __result.z+=0.12f;
    }
    static void BodyOffset(PawnRenderNode __0,PawnDrawParms __1,ref Vector3 __result)
    {
        if(!Metal(__1.pawn)) return;
        // Body layers inherit the parent offset. Keep standard uniforms at their native origin.
        float shift=__1.pawn.Dead?0.16f:0.21f;
        if(__0 is PawnRenderNode_Body) __result.z-=shift;
        else if(__0 is PawnRenderNode_Apparel { useHeadMesh:false }) __result.z+=shift;
    }
    static void Head(HediffSet __instance,ref bool __result)
    {
        if(!Metal(__instance.pawn)) return;
        foreach(var part in __instance.pawn.RaceProps.body.AllParts)
            if(part.def.defName=="CF_Skull") { __result=!__instance.PartIsMissing(part); return; }
    }
    static void Specialization(SkillRecord __instance,ref int __result)
    {
        var p=__instance.Pawn;
        if(!Metal(p) || (__instance.def!=SkillDefOf.Social && __instance.def!=SkillDefOf.Plants)) return;
        __result+=p.story?.Adulthood?.defName switch {
            "CF_DynastyWarrior"=>-8, "CF_DynastyImmortal"=>-4, "CF_DynastyGuard"=>-2, _=>0
        };
    }
    internal static bool Dress(string id) => id!=null && (id.StartsWith("Groin",StringComparison.Ordinal)
        || id.StartsWith("AnyBodyPart",StringComparison.Ordinal) || id is "Naked" or "HappyNude" or "ClothedNudist" or "WrongApparelGender");
    internal static bool OrganicThought(string id) => Dress(id) || id.Contains("Pregnan") || id.Contains("Romance")
        || id.StartsWith("GotMarried",StringComparison.Ordinal) || id.Contains("MarriageProposal") || id.Contains("Honeymoon") || id.Contains("Fiance")
        || id is "GotMarried" or "Wedding" or "NeedBeauty" or "NeedOutdoors" or "NeedIndoors" or "Cold" or "Hot"
            or "NeedRoomSize" or "MasochistPain" or "Drunk" or "EnvironmentCold" or "EnvironmentHot" or "TooCold" or "TooHot" or "Wet" or "Sick" or "FoodPoisoning" or "Aching" or "DisturbedSleep";
    static bool State(ThoughtWorker __instance,Pawn __0) => !Metal(__0) || __instance.def==null || Thought(__0,__instance.def);
    static bool Social(ThoughtWorker __instance,Pawn __0,Pawn __1)
        => (!Metal(__0) && !Metal(__1)) || !Dress(__instance.def?.defName);
    static void Title(RimWorld.Thought __instance,ref string __result)
    {
        if(!Metal(__instance.pawn)) return;
        __result=__instance.def.defName switch {
            "Expectations" or "ExpectationsSlave"=>"Протоколы адаптации",
            "NewColonyOptimism" or "NewColonyHope"=>"Импульс пробуждения", _=>__result };
    }
    static void Description(RimWorld.Thought __instance,ref string __result)
    {
        if(!Metal(__instance.pawn)) return;
        __result=__instance.def.defName switch {
            "Expectations" or "ExpectationsSlave"=>"Матрица согласует требования династии с имеющимися ресурсами.",
            "NewColonyOptimism" or "NewColonyHope"=>"После выхода из стазиса цель ясна. Предстоит восстановить владения династии.", _=>__result };
    }
    static bool Years(Pawn_AgeTracker __instance,Pawn ___pawn,ref string __result)
    {
        if(!Metal(___pawn)) return true;
        __result=__instance.AgeChronologicalYears.ToString(); return false;
    }
    static bool AgeInfo(Pawn_AgeTracker __instance,Pawn ___pawn,ref string __result)
    {
        if(!Metal(___pawn)) return true;
        string identity=___pawn.gender switch { Gender.Female=>"женская",Gender.Male=>"мужская",_=>"не указана" };
        __result=$"Хронологический возраст — {__instance.AgeChronologicalYears} лет\nБиологическое старение отсутствует\nКорпус не имеет биологического пола\nИдентичность — {identity}";
        return false;
    }
    static void Identity(Pawn __instance,ref bool writeGender)
    {
        if(Metal(__instance)) writeGender=false;
    }
    static void Damage(Hediff __instance,ref string __result)
    {
        if(!Metal(__instance.pawn)) return;
        if(__instance is Hediff_MissingPart) { __result="CF_ShellDamageMissing".Translate().ToString(); return; }
        __result=__instance.IsPermanent()?"CF_ShellDamagePermanent".Translate().ToString():__instance.def.defName switch {
            "Crush"=>"CF_ShellDamageCrush".Translate().ToString(), "Cut" or "SurgicalCut" or "ExecutionCut"=>"CF_ShellDamageCut".Translate().ToString(),
            "Bruise"=>"CF_ShellDamageBruise".Translate().ToString(),"Crack" or "Fracture"=>"CF_ShellDamageFracture".Translate().ToString(),"Gunshot"=>"CF_ShellDamageGunshot".Translate().ToString(),
            "Burn" or "BeamWound"=>"CF_ShellDamageBurn".Translate().ToString(),"Frostbite"=>"CF_ShellDamageFrostbite".Translate().ToString(),
            "ElectricalBurn"=>"CF_ShellDamageElectrical".Translate().ToString(),"ChemicalBurn" or "AcidBurn"=>"CF_ShellDamageCorrosion".Translate().ToString(),
            "Scratch"=>"CF_ShellDamageScratch".Translate().ToString(),"Stab"=>"CF_ShellDamageStab".Translate().ToString(),"Bite" or "Shredded"=>"CF_ShellDamageTear".Translate().ToString(),
            _=>"CF_ShellDamageGeneric".Translate().ToString() };
    }
    static void Capacity(PawnCapacityDef __instance,Pawn __0,ref string __result)
    {
        if(Metal(__0) && __instance==PawnCapacityDefOf.Manipulation) __result="манипуляции";
    }

    // Intercept only the relevant calls inside the pawn's own panel.
    static string TabKey(InspectTabBase tab)
    {
        if(tab is ITab_Pawn_Health && Find.Selector.SingleSelectedThing is Thing thing &&
            Metal(thing as Pawn ?? (thing as Corpse)?.InnerPawn)) return "CF_ShellTab";
        return tab.labelKey;
    }
    static IEnumerable<CodeInstruction> TabLabel(IEnumerable<CodeInstruction> instructions)
    {
        var field=AccessTools.Field(typeof(InspectTabBase),"labelKey");
        foreach(var op in instructions) {
            if(op.LoadsField(field)) { op.opcode=OpCodes.Call; op.operand=AccessTools.Method(typeof(ShellPresentation),nameof(TabKey)); }
            yield return op;
        }
    }
    static bool CanSelfTend(Pawn p) => !Metal(p) && p.IsColonist;
    static string Healthy(string original,Pawn p) => Metal(p)?"CF_ShellHealthy":original;
    static void Stats(Rect rect,int gcx,int met,int arc,bool drawMax,bool ignoreLimits,int maxGCX,Thing target)
    {
        if(target is Pawn p && Metal(p)) Widgets.Label(rect,"Металлический корпус. Биологический метаболизм отсутствует.");
        else BiostatsTable.Draw(rect,gcx,met,arc,drawMax,ignoreLimits,maxGCX);
    }
    static IEnumerable<CodeInstruction> Overview(IEnumerable<CodeInstruction> instructions)
    {
        var original=AccessTools.PropertyGetter(typeof(Pawn),"IsColonist");
        foreach(var op in instructions) {
            if(op.Calls(original)) { op.opcode=OpCodes.Call; op.operand=AccessTools.Method(typeof(ShellPresentation),nameof(CanSelfTend)); }
            yield return op;
        }
    }
    static IEnumerable<CodeInstruction> Listing(IEnumerable<CodeInstruction> instructions)
    {
        foreach(var op in instructions) {
            yield return op;
            if(op.opcode==OpCodes.Ldstr && (string)op.operand=="NoHealthConditions") {
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return CodeInstruction.Call(typeof(ShellPresentation),nameof(Healthy));
            }
        }
    }
    static IEnumerable<CodeInstruction> GenesPanel(IEnumerable<CodeInstruction> instructions)
    {
        var original=AccessTools.Method(typeof(BiostatsTable),"Draw");
        foreach(var op in instructions) {
            if(op.Calls(original)) {
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return CodeInstruction.Call(typeof(ShellPresentation),nameof(Stats));
            } else yield return op;
        }
    }
}

// Applied after equipment and blindness offsets. Does not change the organic calculation.
public sealed class MetalPsychicSensitivity : StatPart
{
    public override void TransformValue(StatRequest req, ref float val)
    {
        if(req.Thing is Pawn p && Metal(p)) val=0f;
    }
    public override string ExplanationPart(StatRequest req) =>
        req.Thing is Pawn p && Metal(p) ? "Матрица сознания ×0%" : null;
}
