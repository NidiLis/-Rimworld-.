using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CinderForge;

internal static class NecronRemains
{
    internal static void Install(Harmony harmony)
    {
        void Hook(Type owner,string name,string callback,bool prefix=true,Type[] signature=null,Type declaringType=null)
        {
            try {
                var original=AccessTools.Method(owner,name,signature) ?? throw new MissingMethodException(owner.FullName,name);
                var method=new HarmonyMethod(declaringType ?? typeof(NecronRemains),callback);
                harmony.Patch(original,prefix?method:null,prefix?null:method);
                Log.Message($"[CinderForge] Remains hook: {owner.Name}.{name}");
            } catch(Exception e) { Log.Error($"[CinderForge] Remains hook {name}: {e.GetBaseException().Message}"); }
        }

        Hook(typeof(Pawn_HealthTracker),nameof(Pawn_HealthTracker.NotifyPlayerOfKilled),nameof(ShutdownLetter));
        Hook(typeof(Alert_ColonistLeftUnburied),nameof(Alert_ColonistLeftUnburied.IsCorpseOfColonist),nameof(ExcludeBurialAlert));
        Hook(typeof(Precept_Ritual),nameof(Precept_Ritual.AddObligation),nameof(AllowObligation));
        Hook(typeof(Precept_Ritual),nameof(Precept_Ritual.ExposeData),nameof(CleanOldObligations),false);
        Hook(typeof(SteadyEnvironmentEffects),nameof(SteadyEnvironmentEffects.FinalDeteriorationRate),nameof(Weathering),
            signature:new[]{typeof(Thing),typeof(bool),typeof(bool),typeof(TerrainDef),typeof(List<string>)});
        Hook(typeof(Corpse),"get_LabelNoCount",nameof(CorpseName));
        Hook(typeof(Corpse),nameof(Corpse.GetInspectString),nameof(NecronReanimation.Inspect),false,declaringType:typeof(NecronReanimation));
        Hook(typeof(FloatMenuOptionProvider_WorkGivers),"GetWorkGiverOption",nameof(RepairPreview),false);
    }

    static bool IsShell(Thing target) => target is Corpse corpse && NecronShell.Metal(corpse.InnerPawn);

    static bool Weathering(Thing __0,ref float __result)
    {
        if(!IsShell(__0)) return true;
        __result=0f;
        return false;
    }

    static bool ExcludeBurialAlert(Corpse __0,ref bool __result)
    {
        if(!IsShell(__0)) return true;
        __result=false;
        return false;
    }

    static bool Funeral(Precept_Ritual ritual) =>
        ritual?.sourcePattern?.defName is "FuneralStandard" or "FuneralNoCorpse" ||
        ritual?.def?.defName is "Funeral" or "FuneralNoCorpse";

    static bool ShellObligation(RitualObligation obligation)
    {
        var target=obligation?.FirstValidTarget.Thing;
        return IsShell(target) || NecronShell.Metal(target as Pawn);
    }

    static bool AllowObligation(Precept_Ritual __instance,RitualObligation __0) =>
        !Funeral(__instance) || !ShellObligation(__0);

    static void CleanOldObligations(Precept_Ritual __instance)
    {
        if(Scribe.mode==LoadSaveMode.PostLoadInit && Funeral(__instance))
            __instance.activeObligations?.RemoveAll(ShellObligation);
    }

    static bool ShutdownLetter(Pawn ___pawn)
    {
        if(!NecronShell.Metal(___pawn)) return true;
        var corpse=___pawn.Corpse;
        var reason=corpse==null?"CF_ReanimationImpossible":NecronReanimation.Destruction(___pawn);
        string text=reason==null?"CF_ShutdownText".Translate(___pawn.LabelShortCap):reason.Translate(___pawn.LabelShortCap);
        if(___pawn.Faction==Faction.OfPlayer)
            Find.LetterStack.ReceiveLetter("CF_ShutdownTitle".Translate(___pawn.LabelShortCap),
                text,LetterDefOf.Death,(Thing)corpse ?? ___pawn);
        else
            Messages.Message(text,(Thing)corpse ?? ___pawn,MessageTypeDefOf.PawnDeath);
        return false;
    }

    static bool CorpseName(Corpse __instance,ref string __result)
    {
        if(!IsShell(__instance)) return true;
        var pawn=__instance.InnerPawn;
        bool lost=NecronReanimation.Entry(__instance)?.status==ReanimationStatus.Irreversible
            || NecronReanimation.Destruction(pawn)!=null;
        __result=(lost?"CF_DestroyedShell":"CF_DamagedShell").Translate(pawn.LabelShortCap);
        return false;
    }

    static void RepairPreview(Pawn __0,WorkGiverDef __1,LocalTargetInfo __2,FloatMenuOption __result)
    {
        if(__result==null || __result.Disabled || __1?.defName!="CF_RecoverNecron" || __2.Thing is not Corpse corpse ||
            NecronReanimation.Entry(corpse) is not { status:ReanimationStatus.Failed } entry) return;
        var estimate=NecronReanimation.Factors(entry,__0);
        __result.Label+=" ("+NecronReanimation.Percent(estimate.Chance)+")";
        __result.tooltip=new TipSignal("CF_RepairPreview".Translate(__0.LabelShortCap,
            NecronReanimation.Percent(estimate.BaseChance),NecronReanimation.Percent(estimate.Chance))+
            "\n"+NecronReanimation.Explain(estimate)+"\n"+"CF_FieldCost".Translate());
    }
}
