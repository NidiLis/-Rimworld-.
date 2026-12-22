using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace CinderForge;

public sealed class ReanimationProfile : Def
{
    public float chance;
    public IntRange hours;
}
internal enum ReanimationStatus { Waiting, Attempting, Failed, Exhausted, Irreversible }

public sealed class ReanimationRecord : IExposable
{
    internal Corpse corpse;
    internal int due;
    internal float selfRoll, repairRoll, stability;
    internal bool recent;
    internal ReanimationStatus status;
    internal string reason;

    public void ExposeData()
    {
        Scribe_References.Look(ref corpse,"corpse");
        Scribe_Values.Look(ref due,"due");
        Scribe_Values.Look(ref selfRoll,"selfRoll");
        Scribe_Values.Look(ref repairRoll,"repairRoll");
        Scribe_Values.Look(ref stability,"stability");
        Scribe_Values.Look(ref recent,"recent");
        Scribe_Values.Look(ref status,"status");
        Scribe_Values.Look(ref reason,"reason");
    }
}

public sealed class NecronReanimation : GameComponent
{
    List<ReanimationRecord> entries=new();
    static readonly System.Reflection.FieldInfo healthState=AccessTools.Field(typeof(Pawn_HealthTracker),"healthState");
    static Pawn restoring;

    public NecronReanimation(Game game) { }
    public override void ExposeData()
    {
        Scribe_Collections.Look(ref entries,"cfReanimationRecords",LookMode.Deep);
        if(Scribe.mode==LoadSaveMode.PostLoadInit) {
            entries ??= new List<ReanimationRecord>();
            foreach(var entry in entries)
                if(entry.status==ReanimationStatus.Attempting) entry.status=ReanimationStatus.Exhausted;
        }
    }

    static NecronReanimation CurrentComponent => Current.Game?.GetComponent<NecronReanimation>();
    internal static ReanimationRecord Entry(Corpse corpse) => CurrentComponent?.entries.Find(e=>e.corpse==corpse);
    static HediffDef Instability => DefDatabase<HediffDef>.GetNamed("CF_PostReanimation");
    static bool Grounded(Corpse corpse) => corpse is { Spawned:true, Destroyed:false } && corpse.Map!=null && corpse.Position.Standable(corpse.Map);
    static ReanimationProfile Profile(Pawn p) =>
        DefDatabase<ReanimationProfile>.GetNamed("CF_Chassis"+NecronMind.Chassis(p));

    public override void GameComponentTick()
    {
        if(Find.TickManager.TicksGame%150!=0) return;
        for(int i=entries.Count-1;i>=0;i--) {
            var e=entries[i];
            if(e.corpse==null || e.corpse.Destroyed || e.corpse.InnerPawn?.Dead!=true) {
                entries.RemoveAt(i);
                continue;
            }
            if(e.status is ReanimationStatus.Irreversible or ReanimationStatus.Exhausted) continue;
            if(CheckDestroyed(e)) continue;
            if(e.status!=ReanimationStatus.Waiting || Find.TickManager.TicksGame<e.due || !Grounded(e.corpse)) continue;
            Attempt(e,null);
        }
    }

    static void Register(Pawn __instance,DeathSnapshot __state)
    {
        if(!__state.eligible || !__instance.Dead || CurrentComponent is not { } component) return;
        var loss=LostParts(__instance).Any(p=>p.def.defName=="CF_Matrix");
        foreach(var witness in __state.witnesses ?? Enumerable.Empty<Pawn>())
            Memory(witness,loss?"CF_MatrixLostMemory":"CF_UnitDown");
        var corpse=__instance.Corpse;
        if(corpse==null || corpse.Destroyed) {
            Notify(__instance,"CF_ReanimationImpossible",null);
            return;
        }
        if(Entry(corpse)!=null) return;
        var e=new ReanimationRecord {
            corpse=corpse,
            due=Find.TickManager.TicksGame+Profile(__instance).hours.RandomInRange*2500,
            selfRoll=Rand.Value, repairRoll=Rand.Value,
            stability=__state.stability,
            recent=__state.recent
        };
        component.entries.Add(e);
        if(!CheckDestroyed(e)) Notify(__instance,"CF_ReanimationActivated",corpse);
    }

    struct DeathSnapshot
    {
        internal bool eligible, recent;
        internal float stability;
        internal List<Pawn> witnesses;
    }
    static void BeforeDeath(Pawn __instance,out DeathSnapshot __state)
    {
        __state=default;
        if(!NecronShell.Metal(__instance) || __instance.Dead) return;
        __state.eligible=true;
        __state.witnesses=Witnesses(__instance).ToList();
        __state.recent=__instance.health.hediffSet.HasHediff(Instability);
        __state.stability=__instance.needs?.TryGetNeed<Need_ConsciousnessStability>()?.CurLevel ?? .75f;
    }

    static IEnumerable<Pawn> Witnesses(Pawn unit) =>
        unit.Map?.mapPawns.AllPawnsSpawned.Where(p=>p!=unit && p.Faction!=null && p.Faction==unit.Faction &&
            NecronShell.Metal(p) && !NecronProtocols.Suppressed(p) && ThoughtUtility.Witnessed(p,unit))
        ?? Enumerable.Empty<Pawn>();

    static void Memory(Pawn pawn,string id)
    {
        if(!NecronProtocols.Suppressed(pawn))
            pawn.needs?.mood?.thoughts.memories.TryGainMemory(DefDatabase<ThoughtDef>.GetNamed(id));
    }

    static IEnumerable<BodyPartRecord> LostParts(Pawn pawn)
    {
        var set=pawn.health.hediffSet;
        return pawn.RaceProps.body.AllParts.Where(p=>Critical(p) && (set.PartIsMissing(p) || set.GetPartHealth(p)<=0f));
    }

    static bool Critical(BodyPartRecord part) => part?.def.defName is "CF_Hull" or "CF_Core" or "CF_Matrix";
    internal static string Destruction(Pawn pawn)
    {
        var set=pawn.health.hediffSet;
        foreach(var part in pawn.RaceProps.body.AllParts) {
            if(!Critical(part)) continue;
            if(!set.PartIsMissing(part) && set.GetPartHealth(part)>0f) continue;
            return part.def.defName=="CF_Matrix" ? "CF_ReanimationMatrixLost" : "CF_ReanimationStructuralLoss";
        }
        return null;
    }
    static bool CheckDestroyed(ReanimationRecord e)
    {
        var pawn=e.corpse.InnerPawn;
        var reason=Destruction(pawn);
        if(reason==null) return false;
        e.reason=reason;
        e.status=ReanimationStatus.Irreversible;
        Notify(pawn,reason,e.corpse);
        return true;
    }

    internal readonly record struct Estimate(float BaseChance,float Wounds,float Critical,float Stability,
        float Overlap,float Dynasty,float Recent,float Skill,float Minimum,float Chance);

    internal static Estimate Factors(ReanimationRecord e,Pawn worker,bool complex=false)
    {
        var p=e.corpse.InnerPawn;
        float wounds=0f;
        float critical=0f;
        var set=p.health.hediffSet;
        foreach(var h in set.hediffs)
            if(h is Hediff_Injury && !Critical(h.Part)) wounds+=Mathf.Max(0,h.Severity);
            else if(h is Hediff_MissingPart && !Critical(h.Part) && h.Part?.parent is BodyPartRecord parent &&
                !set.PartIsMissing(parent)) wounds+=12;
        foreach(var part in p.RaceProps.body.AllParts)
            if(Critical(part)) {
                float remaining=Mathf.Clamp01(set.GetPartHealth(part)/part.def.GetMaxHealth(p));
                critical+=(1-remaining)*(part.def.defName=="CF_Matrix"?.12f:.06f);
            }
        float woundPenalty=-Mathf.Min(.20f,wounds*.0035f);
        float criticalPenalty=-Mathf.Min(.15f,critical);
        float mind=Mathf.Max(-.10f,(e.stability-.75f)*.20f);
        // Stability already reflects damage. Charge only the part of its penalty not
        // already covered by the two direct damage penalties.
        float overlap=Mathf.Min(Mathf.Max(0,-mind),-woundPenalty-criticalPenalty);
        float dynasty=NecronProtocols.Dynasty(p) switch {5=>.10f,4=>.05f,6=>-.05f,_=>0f};
        float skill=worker==null ? 0f :
            Mathf.Clamp((worker.skills.GetSkill(SkillDefOf.Crafting).Level-8)*.0125f +
                (worker.GetStatValue(StatDefOf.GeneralLaborSpeed)-1f)*.05f,-.15f,.15f);
        float baseChance=worker==null?Profile(p).chance:RepairBase(worker);
        float minimum=worker==null?.05f:baseChance>=.80f?.25f:baseChance>=.60f?.15f:.05f;
        float recent=worker==null && e.recent?-.20f:0f;
        float chance=e.status==ReanimationStatus.Irreversible || Destruction(p)!=null ? 0f :
            Mathf.Min(.95f,Mathf.Clamp(baseChance+woundPenalty+criticalPenalty+mind+overlap+dynasty+recent+skill,minimum,.95f)+(complex?.20f:0f));
        return new Estimate(baseChance,woundPenalty,criticalPenalty,mind,overlap,dynasty,recent,skill,minimum,chance);
    }

    static float RepairBase(Pawn worker)
    {
        if(NecronShell.Metal(worker) && NecronMind.Role(worker)==4) return .80f;
        if(!worker.WorkTypeIsDisabled(WorkTypeDefOf.Crafting) && worker.skills.GetSkill(SkillDefOf.Crafting).Level>=6) return .60f;
        return .35f;
    }

    internal static bool CanRepair(Pawn worker,Corpse corpse) =>
        Grounded(corpse) && CanDeliverForRepair(worker,corpse);

    internal static bool CanDeliverForRepair(Pawn worker,Corpse corpse)
    {
        return corpse is { Spawned:true, Destroyed:false } && corpse.InnerPawn?.Faction==worker.Faction &&
            Entry(corpse)?.status==ReanimationStatus.Failed && worker.skills!=null &&
            worker.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) &&
            (!worker.WorkTypeIsDisabled(WorkTypeDefOf.Crafting) ||
                (NecronShell.Metal(worker) && !worker.WorkTypeIsDisabled(WorkTypeDefOf.Construction)));
    }

    internal static (ThingDef,int)[] RepairCosts(bool complex) => complex
        ? new[]{(NecronMaterials.Metal,15),(ThingDefOf.ComponentIndustrial,1)}
        : new[]{(NecronMaterials.Metal,5)};

    internal static bool Repair(Pawn worker,Corpse corpse,bool complex,Func<(ThingDef,int)[],bool> pay)
    {
        if(!CanRepair(worker,corpse) || Entry(corpse) is not {} e || CheckDestroyed(e) || !pay(RepairCosts(complex))) return false;
        Attempt(e,worker,complex);
        return true;
    }

    static void Attempt(ReanimationRecord e,Pawn worker,bool complex=false)
    {
        var pawn=e.corpse.InnerPawn;
        e.status=ReanimationStatus.Attempting;
        float roll=worker==null ? e.selfRoll : e.repairRoll;
        if(roll<Factors(e,worker,complex).Chance && Restore(e.corpse)) {
            if(pawn.needs?.TryGetNeed<Need_ConsciousnessStability>() is { } need)
                need.CurLevel=Mathf.Max(0,e.stability-.25f);
            Memory(pawn,"CF_RestoredMemory");
            foreach(var witness in Witnesses(pawn)) Memory(witness,"CF_AllyRestored");
            CurrentComponent.entries.Remove(e);
            Notify(pawn,"CF_ReanimationSuccess",pawn);
            return;
        }
        e.status=worker==null ? ReanimationStatus.Failed : ReanimationStatus.Exhausted;
        Notify(pawn,worker==null?"CF_ReanimationFailed":"CF_RepairFailed",e.corpse);
    }

    // Only the synchronous protocol call can use the minimal health restoration.
    static bool AllowResurrect(Pawn __0,ref bool __result)
    {
        if(!NecronShell.Metal(__0) || ReferenceEquals(restoring,__0)) return true;
        __result=false;
        return false;
    }

    static bool Restore(Corpse corpse)
    {
        if(!Grounded(corpse) || corpse.InnerPawn is not { Dead:true } pawn || Destruction(pawn)!=null) return false;
        var health=pawn.health;
        var set=health.hediffSet;
        var original=set.hediffs.OfType<Hediff_Injury>().Select(h=>(hediff:h,severity:h.Severity)).ToList();
        var work=pawn.workSettings is { Initialized:true }
            ? DefDatabase<WorkTypeDef>.AllDefs.Select(w=>(w,priority:pawn.workSettings.GetPriority(w))).ToArray()
            : null;
        bool viable=false;
        // Test the same death predicates the live health tracker will apply.
        healthState.SetValue(health,PawnHealthState.Mobile);
        try {
            set.DirtyCache();
            viable=!health.ShouldBeDead();
            foreach(var wound in original.OrderByDescending(x=>Critical(x.hediff.Part)).ThenByDescending(x=>x.severity)) {
                if(viable) break;
                // Preserve an injury record even when it must be repaired to support life.
                while(wound.hediff.Severity>1f && !viable) {
                    wound.hediff.Severity=Mathf.Max(1f,wound.hediff.Severity-1f);
                    set.DirtyCache();
                    viable=!health.ShouldBeDead();
                }
            }
        } finally {
            healthState.SetValue(health,PawnHealthState.Dead);
            if(!viable) foreach(var wound in original) wound.hediff.Severity=wound.severity;
            set.DirtyCache();
        }
        if(!viable) return false;
        restoring=pawn;
        try {
            if(!ResurrectionUtility.TryResurrect(pawn,new ResurrectionParams {
                restoreMissingParts=false, removeDiedThoughts=false
            })) {
                foreach(var wound in original) wound.hediff.Severity=wound.severity;
                set.DirtyCache();
                return false;
            }
        } finally { restoring=null; }
        if(work!=null && pawn.workSettings!=null)
            foreach(var (type,priority) in work)
                if(!pawn.WorkTypeIsDisabled(type)) pawn.workSettings.SetPriority(type,priority);
        NecronMind.EnsureInteractions(pawn);

        if(pawn.health.hediffSet.GetFirstHediffOfDef(Instability) is { } old) pawn.health.RemoveHediff(old);
        pawn.health.AddHediff(Instability);
        return !pawn.Dead;
    }

    static bool PreserveHealth(Pawn_HealthTracker __instance,Pawn ___pawn,ref PawnHealthState ___healthState)
    {
        if(!ReferenceEquals(restoring,___pawn)) return true;
        ___healthState=PawnHealthState.Mobile;
        var hediffs=__instance.hediffSet.hediffs.ToArray();
        foreach(var h in hediffs) h.Notify_Resurrected();
        __instance.hediffSet.DirtyCache();
        __instance.Notify_HediffChanged(null);
        return false;
    }

    static void Notify(Pawn pawn,string key,Thing target)
    {
        if(pawn.Faction==Faction.OfPlayer)
            Messages.Message(key.Translate(pawn.LabelShortCap),target,MessageTypeDefOf.NeutralEvent);
    }

    internal static void Inspect(Corpse __instance,ref string __result)
    {
        if(!NecronShell.Metal(__instance.InnerPawn)) return;
        var age="DeadTime".Translate(__instance.Age.ToStringTicksToPeriodVague(vagueMin:true,vagueMax:false)).ToString();
        __result=string.Join("\n",__result.Split('\n').Where(line=>line.Trim()!=age));
        __result+="\n"+"CF_MetalIntegrity".Translate(((float)__instance.HitPoints/__instance.MaxHitPoints).ToStringPercent());
        var lost=LostParts(__instance.InnerPawn).Select(p=>p.Label).Distinct().ToList();
        if(lost.Count>0) __result+="\n"+"CF_CriticalLost".Translate(string.Join(", ",lost));
        var e=Entry(__instance);
        if(e==null) { __result+="\n"+"CF_ReanimationUnregistered".Translate(); return; }
        __result+="\n"+("CF_ReanimationState"+e.status).Translate();
        if(e.status==ReanimationStatus.Irreversible) {
            __result+="\n"+e.reason.Translate(__instance.InnerPawn.LabelShortCap);
            return;
        }
        if(e.status is ReanimationStatus.Waiting or ReanimationStatus.Failed) {
            if(e.status==ReanimationStatus.Waiting) {
                var f=Factors(e,null);
                __result+="\n"+"CF_SelfReanimationChance".Translate(Percent(f.Chance),Percent(f.BaseChance))+
                    "\n"+Explain(f);
            }
        }
        if(e.status==ReanimationStatus.Waiting) {
            __result+="\n"+"CF_ReanimationETA".Translate((Mathf.Max(0,e.due-Find.TickManager.TicksGame)/2500f).ToString("0.#"));
            if(!Grounded(__instance)) __result+="\n"+"CF_ReanimationGround".Translate();
        } else if(e.status==ReanimationStatus.Failed)
            __result+="\n"+"CF_RepairAvailable".Translate()+"\n"+"CF_FieldCost".Translate();
    }

    internal static string Explain(Estimate f) => "CF_ReanimationBreakdown".Translate(
        Pp(f.Wounds),Pp(f.Critical),Pp(f.Stability),Pp(f.Overlap),Pp(f.Dynasty),Pp(f.Recent),Pp(f.Skill),Percent(f.Minimum));
    internal static string Percent(float f) => f.ToStringPercent("F1");
    static string Pp(float f) => (f*100).ToString("+0.#;-0.#;0");
    static bool BlockSerum(Thing __1) => __1 is not Corpse corpse || !NecronShell.Metal(corpse.InnerPawn);

    static void LimitPassiveRepair(Hediff_Injury __0,ref bool __result)
    {
        if(__result && __0.Severity>=5f && NecronShell.Metal(__0.pawn)) __result=false;
    }

    static void FilterColonistDeathMemory(Pawn __0,List<IndividualThoughtToAdd> __3)
    {
        if(NecronShell.Metal(__0))
            __3.RemoveAll(entry=>entry.thought.def==ThoughtDefOf.KnowColonistDied);
    }

    internal static void Install(Harmony harmony)
    {
        void Hook(Type owner,string name,string prefix=null,string postfix=null)
        {
            try {
                var target=AccessTools.Method(owner,name) ?? throw new MissingMethodException(owner.FullName,name);
                harmony.Patch(target,prefix==null?null:new HarmonyMethod(typeof(NecronReanimation),prefix),
                    postfix==null?null:new HarmonyMethod(typeof(NecronReanimation),postfix));
            } catch(Exception e) { Log.Error($"[CinderForge] Reanimation {name}: {e.GetBaseException().Message}"); }
        }
        Hook(typeof(Pawn),nameof(Pawn.Kill),nameof(BeforeDeath),nameof(Register));
        Hook(typeof(Pawn_HealthTracker),nameof(Pawn_HealthTracker.Notify_Resurrected),nameof(PreserveHealth));
        Hook(typeof(ResurrectionUtility),nameof(ResurrectionUtility.TryResurrect),nameof(AllowResurrect));
        Hook(typeof(ResurrectionUtility),nameof(ResurrectionUtility.TryResurrectWithSideEffects),nameof(AllowResurrect));
        Hook(typeof(CompTargetEffect_Resurrect),nameof(CompTargetEffect_Resurrect.DoEffectOn),nameof(BlockSerum));
        Hook(typeof(HediffUtility),nameof(HediffUtility.CanHealNaturally),postfix:nameof(LimitPassiveRepair));
        Hook(typeof(HediffUtility),nameof(HediffUtility.CanHealFromTending),postfix:nameof(LimitPassiveRepair));
        Hook(typeof(PawnDiedOrDownedThoughtsUtility),nameof(PawnDiedOrDownedThoughtsUtility.GetThoughts),
            postfix:nameof(FilterColonistDeathMemory));
        NecronRemains.Install(harmony);
    }
}

public sealed class WorkGiver_NecronRecovery : WorkGiver_Scanner
{
    public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForGroup(ThingRequestGroup.Corpse);
    public override PathEndMode PathEndMode => PathEndMode.Touch;
    public override bool HasJobOnThing(Pawn pawn,Thing target,bool forced=false)
    {
        if(target is not Corpse corpse || !NecronReanimation.CanRepair(pawn,corpse)
            || target.IsForbidden(pawn) || !pawn.CanReserve(target,ignoreOtherReservations:forced)
            || QueuedForComplex(corpse)) return false;
        if(!JobDriver_NecronSupplied.Plan(pawn,null,NecronReanimation.RepairCosts(false))) {
            if(forced) JobFailReason.Is("CF_FieldSuppliesUnavailable".Translate());
            return false;
        }
        if(forced || (NecronShell.Metal(pawn) && NecronMind.Role(pawn)==4)) return true;
        foreach(var specialist in pawn.Map.mapPawns.FreeColonistsSpawned)
            if(specialist!=pawn && NecronShell.Metal(specialist) && NecronMind.Role(specialist)==4 &&
                !specialist.Downed && !specialist.Drafted && !specialist.InMentalState && specialist.Awake() &&
                specialist.workSettings?.WorkIsActive(def.workType)==true &&
                NecronReanimation.CanRepair(specialist,corpse) && !corpse.IsForbidden(specialist) &&
                JobDriver_NecronSupplied.Plan(specialist,null,NecronReanimation.RepairCosts(false)) &&
                specialist.CanReserveAndReach(corpse,PathEndMode.Touch,Danger.Some))
                return false;
        return true;
    }
    static bool QueuedForComplex(Corpse corpse) => corpse.Map.listerBuildings.allBuildingsColonist
        .OfType<Building_NecronRestoration>().Any(b=>b.Complex && b.patient==corpse && b.ValidTarget);
    public override Job JobOnThing(Pawn pawn,Thing target,bool forced=false)
    {
        if(!HasJobOnThing(pawn,target,forced)) return null;
        var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("CF_RepairNecron"),target);
        return JobDriver_NecronSupplied.Plan(pawn,job,NecronReanimation.RepairCosts(false)) ? job : null;
    }
}

public sealed class JobDriver_NecronRecovery : JobDriver_NecronSupplied
{
    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed) && ReserveMaterials(errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(()=>!NecronReanimation.CanRepair(pawn,job.targetA.Thing as Corpse));
        foreach(var toil in Deliver(()=>job.targetA)) yield return toil;
        yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
        var work=Toils_General.Wait(2500,TargetIndex.A);
        work.WithProgressBarToilDelay(TargetIndex.A);
        yield return work;
        yield return Toils_General.Do(()=>NecronReanimation.Repair(pawn,job.targetA.Thing as Corpse,false,Pay));
    }
}