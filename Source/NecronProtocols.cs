using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using UnityEngine;

namespace CinderForge;

internal static class NecronProtocols
{
    internal static int Dynasty(Pawn p) => NecronShell.Metal(p) ? NecronDynasty.IndexFor(p) : -1;
    internal static float Repair(Pawn p) => Dynasty(p)==5 ? 1.15f : 1f;
    internal static int OrderRadius(Pawn p) => Dynasty(p)==0 ? 9 : 8;

    internal static void Install(Harmony harmony)
    {
        void Hook(Type type,string name,string callback,bool prefix=false)
        {
            var target=AccessTools.Method(type,name) ?? throw new MissingMethodException(type.FullName,name);
            var method=new HarmonyMethod(typeof(NecronProtocols),callback);
            harmony.Patch(target,prefix?method:null,prefix?null:method);
        }
        Hook(typeof(StatWorker),nameof(StatWorker.FinalizeValue),nameof(Stat));
        Hook(typeof(StatWorker),nameof(StatWorker.GetExplanationFull),nameof(Explain));
        Hook(typeof(ShotReport),nameof(ShotReport.HitFactorFromShooter),nameof(Accuracy));
        Hook(typeof(Pawn),nameof(Pawn.GetDisabledWorkTypes),nameof(Work));
        Hook(typeof(SocialInteractionUtility),nameof(SocialInteractionUtility.CanReceiveRandomInteraction),nameof(RandomRecipient),true);
        Hook(typeof(Need),"get_ShowOnNeedList",nameof(MoodVisibility));
        Hook(typeof(MentalBreaker),nameof(MentalBreaker.TryDoRandomMoodCausedMentalBreak),nameof(VanillaMoodBreak),true);
        Hook(typeof(MentalStateHandler),nameof(MentalStateHandler.TryStartMentalState),nameof(PsychicResistance),true);
    }

    static float StatFactor(Pawn pawn,StatDef stat) => (Dynasty(pawn),stat.defName) switch {
        (0,"AimingDelayFactor")=>.94f, (0,"WorkSpeedGlobal")=>.97f,
        (1,"MeleeDamageFactor")=>.94f,
        (2,"MeleeDamageFactor")=>1.12f,
        (3,"MoveSpeed")=>1.10f, (3,"IncomingDamageFactor")=>1.08f,
        (4,"IncomingDamageFactor")=>.90f, (4,"MoveSpeed")=>.94f,
        (5,"InjuryHealingFactor")=>1.15f, (5,"MoveSpeed")=>.96f,
        (6,"MeleeDamageFactor")=>1.08f, (6,"AimingDelayFactor")=>.95f,
        _=>1f
    };

    static void Stat(StatDef ___stat,StatRequest req,ref float val)
    {
        if(req.Thing is not Pawn pawn) return;
        if(NecronShell.Metal(pawn)) val *= StatFactor(pawn,___stat);
        if(___stat==StatDefOf.GeneralLaborSpeed && pawn.CurJob?.GetTarget(TargetIndex.A).Thing is Building_NecrodermisSynthesizer)
            val *= NecronShell.Metal(pawn) && NecronMind.Role(pawn)==4 ? 1.2f :
                NecronMaterials.Technical(pawn) ? 1f : .8f;
    }

    static void Explain(StatDef ___stat,StatRequest req,ref string __result)
    {
        if(req.Thing is not Pawn pawn || !NecronShell.Metal(pawn)) return;
        float factor=StatFactor(pawn,___stat);
        string dynasty=NecronDynasty.NameFor(pawn);
        if(factor!=1f)
            __result+="\n"+"CF_DynastyStatFactor".Translate(dynasty,factor.ToStringPercent());
        if(___stat.defName=="ShootingAccuracyPawn" && Dynasty(pawn) is 1 or 2)
            __result+="\n"+(Dynasty(pawn)==1?"CF_MephritHitTip":"CF_NovokhHitTip").Translate(dynasty);
    }

    static void Accuracy(Thing caster,float distance,ref float __result)
    {
        if(caster is not Pawn pawn) return;
        float multiplier=Dynasty(pawn) switch {
            1 when distance<=12f => 1.12f,
            1 => 1.04f,
            2 => .92f,
            _ => 1f
        };
        __result=Mathf.Clamp01(__result*multiplier);
    }

    static bool PsychicResistance(Pawn ___pawn,bool __8,ref bool __result)
    {
        if(!__8 || Dynasty(___pawn)!=5 || !Rand.Chance(.25f)) return true;
        __result=false;
        return false;
    }

    static bool RandomRecipient(Pawn __0) => !NecronShell.Metal(__0) || NecronMind.Rank(__0)>0;
    internal static bool Suppressed(Pawn pawn) => NecronShell.Metal(pawn) && NecronMind.Preservation(pawn)==0;

    static bool VanillaMoodBreak(Pawn ___pawn) => !NecronShell.Metal(___pawn);

    static void MoodVisibility(Need __instance,Pawn ___pawn,ref bool __result)
    {
        if(__instance is Need_Mood && Suppressed(___pawn)) __result=false;
    }

    // Universal survival tasks are reserved for all chassis. Skilled work is covered
    // by a specialist when one is available on the same map.
    static readonly HashSet<string> Essential=new() {
        "Firefighter","Patient","PatientBedRest","Doctor","BasicWorker","Hauling","Cleaning",
        "Cooking","Growing","PlantCutting","Construction","Childcare"
    };
    static readonly HashSet<string> Technical=new() {"Research","Crafting","Smithing","Tailoring","DarkStudy"};
    sealed class WorkCache
    {
        internal readonly WorkSnapshot current=new();
        internal readonly WorkSnapshot permanent=new();
    }
    sealed class WorkSnapshot
    {
        internal readonly List<WorkTypeDef> disabled=new();
        internal List<WorkTypeDef> engineList;
        internal int tick=int.MinValue;
        internal int role;
    }
    static readonly ConditionalWeakTable<Pawn,WorkCache> WorkLists=new();
    static void Work(Pawn __instance,bool __0,ref List<WorkTypeDef> __result)
    {
        if(!NecronShell.Metal(__instance) || __result==null) return;
        int role=NecronMind.Role(__instance);
        var cache=WorkLists.GetOrCreateValue(__instance);
        var snapshot=__0 ? cache.permanent : cache.current;
        int tick=Find.TickManager?.TicksGame ?? -1;
        if(tick>=0 && snapshot.tick==tick && snapshot.role==role && ReferenceEquals(snapshot.engineList,__result)) {
            __result=snapshot.disabled;
            return;
        }
        snapshot.engineList=__result;
        snapshot.tick=tick;
        snapshot.role=role;
        bool hasCryptek=false, hasLord=false;
        if(__instance.Map is Map map && __instance.Faction==Faction.OfPlayer) {
            foreach(var pawn in map.mapPawns.FreeColonistsSpawned) {
                if(pawn.Downed || pawn.InMentalState) continue;
                if(!NecronShell.Metal(pawn)) {
                    var tags=pawn.CombinedDisabledWorkTags;
                    hasCryptek |= (tags & (WorkTags.Intellectual|WorkTags.Crafting))==0;
                    hasLord |= (tags & WorkTags.Social)==0 && pawn.health.capacities.CapableOf(PawnCapacityDefOf.Talking);
                } else {
                    hasCryptek |= NecronMind.Role(pawn)==4;
                    hasLord |= NecronMind.Role(pawn)==3 && pawn.health.capacities.CapableOf(PawnCapacityDefOf.Talking);
                }
            }
        }
        var result=snapshot.disabled;
        result.Clear();
        result.AddRange(__result);
        foreach(var work in DefDatabase<WorkTypeDef>.AllDefsListForReading) {
            string id=work.defName;
            bool allowed=Essential.Contains(id) || id=="CF_NecronRestoration"
                || (id=="Mining" && role is 0 or 1 or 4)
                || (id=="Hunting" && role is 0 or 1 or 2)
                || (id=="Warden" && (role==3 || (!hasLord && NecronMind.Rank(__instance)>0)))
                || (Technical.Contains(id) && (role==4 || !hasCryptek));
            if(!allowed && !result.Contains(work)) result.Add(work);
        }
        __result=result;
    }
}

public sealed class Need_ConsciousnessStability : Need
{
    public Need_ConsciousnessStability(Pawn pawn) : base(pawn) { }
    public override float CurInstantLevel => CurLevel;
    public override void SetInitialLevel() => CurLevel=.80f;
    (float baseline,float mood,float damage,float consciousness,float dynasty) Factors()
    {
        int preservation=NecronMind.Preservation(pawn);
        int dynasty=NecronProtocols.Dynasty(pawn);
        float baseline=preservation switch {0=>.80f,1=>.73f,_=>.76f};
        float mood=preservation>0 && pawn.needs?.mood is Need_Mood m
            ? (m.CurInstantLevelPercentage-.5f)*(preservation==1?.24f:.40f) : 0f;
        float severity=0f;
        foreach(var h in pawn.health.hediffSet.hediffs) {
            if(h is Hediff_Injury && h.Part!=null)
                severity+=Mathf.Max(0f,h.Severity);
            else if(h is Hediff_MissingPart && h.Part?.parent is BodyPartRecord parent &&
                !pawn.health.hediffSet.PartIsMissing(parent))
                severity+=12f;
        }
        float damage=-Mathf.Min(.70f,severity*.020f);
        float consciousness=-.45f*(1f-Mathf.Clamp01(pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness)));
        return (baseline,mood,damage,consciousness,dynasty==5?.05f:dynasty==6?-.10f:0f);
    }

    static float Equilibrium((float baseline,float mood,float damage,float consciousness,float dynasty) f) =>
        Mathf.Clamp01(f.baseline+f.mood+f.damage+f.consciousness+f.dynasty);

    public override string GetTipString()
    {
        var f=Factors();
        return "CF_StabilityTooltip".Translate(CurLevel.ToStringPercent(),Equilibrium(f).ToStringPercent(),
            f.baseline.ToStringPercent(),Points(f.mood),Points(f.damage),Points(f.consciousness),Points(f.dynasty));
    }

    static string Points(float fraction) => (fraction*100f).ToString("+0.#;-0.#;0");

    public override void NeedInterval()
    {
        // Awake/downed status does not prevent damage from affecting stability.
        if(pawn.Dead || IsFrozen || !pawn.Spawned || pawn.InMentalState) return;
        float target=Equilibrium(Factors());
        CurLevel=Mathf.MoveTowards(CurLevel,target,target<CurLevel?.015f:.006f);
        if(CurLevel>=.30f || !pawn.Awake() || pawn.Downed || !pawn.IsColonist ||
            !Rand.MTBEventOccurs(.35f,60000f,150f)) return;
        string state=NecronProtocols.Dynasty(pawn)==6 && Rand.Bool ? "CF_AggressionEpisode" :
            NecronMind.Preservation(pawn)==0 ? "CF_ProtocolFailure" : "CF_MatrixDegradation";
        if(pawn.mindState.mentalStateHandler.TryStartMentalState(
            DefDatabase<MentalStateDef>.GetNamed(state),"CF_StabilityReason".Translate()))
            CurLevel=.48f;
    }
}
