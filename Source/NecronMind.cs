using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace CinderForge;

public static class NecronMind
{
    sealed class State { public int rank = -1; public int role = -1; public int preservation = -1; public string chassis; }
    static readonly ConditionalWeakTable<Pawn, State> states = new();
    public static bool IsNecron(Pawn p) => p?.genes?.Xenotype?.defName == "CF_Necron";
    public static int Rank(Pawn p) {
        if (!IsNecron(p)) return 4;
        var s = states.GetValue(p, _ => new State());
        if (s.rank < 0) s.rank = p.kindDef?.defName == "CF_NecronElite" ? 3 : 0;
        return s.rank;
    }
    internal static int Role(Pawn p)
    {
        var state=states.GetValue(p,_=>new State());
        // 0.2.18 assigned some ordinary troops by ID. They revert to their normal specialty.
        if (state.role < 0 || (state.role == 2 && Rank(p)==3) || (state.role == 2 && !HasEliteSpecialty(p)))
            state.role = DefaultRole(p);
        return state.role;
    }
    static int DefaultRole(Pawn pawn) => Rank(pawn)==2
        ? (HasEliteSpecialty(pawn) ? 3 : 1)
        : Rank(pawn);
    // Scenario lords are created as Colonist. Recruitment can likewise change PawnKind.
    static bool HasEliteSpecialty(Pawn pawn) => pawn.kindDef?.defName=="CF_NecronElite" || Rank(pawn)==3;
    internal static bool CanDesignateGuard(Pawn pawn) =>
        false; // Legacy self-promotion disabled until separate guard assignments exist.

    internal static void DesignateGuard(Pawn pawn,bool enabled)
    {
        if (!CanDesignateGuard(pawn)) return;
        states.GetValue(pawn,_=>new State()).role = enabled ? 2 : DefaultRole(pawn);
        NecronIdentity.Normalize(pawn);
        pawn.Notify_DisabledWorkTypesChanged();
    }
    internal static int Preservation(Pawn p)
    {
        var state=states.GetValue(p,_=>new State());
        return state.preservation<0 ? state.preservation=Math.Min(2,Rank(p)) : state.preservation;
    }
    internal static string Chassis(Pawn pawn)
    {
        var state=states.GetValue(pawn,_=>new State());
        return state.chassis ??= pawn.kindDef?.defName=="CF_NecronElite" ? "Lord" : "Warrior";
    }
    internal static void SetChassis(Pawn pawn,string chassis) => states.GetValue(pawn,_=>new State()).chassis=chassis;
    public static void Assign(Pawn p, int rank) {
        var state=states.GetValue(p, _ => new State());
        state.rank=rank;
        state.role=rank;
        state.preservation=Math.Min(2,rank);
        p.health.hediffSet.DirtyCache();
        NecronIdentity.Normalize(p);
        // This method assigns initial scenario roles after RimWorld seeded work priorities.
        // Enable the newly available work without resetting any other assignment.
        if (rank>0 && p.IsColonist && p.workSettings is { Initialized: true } work &&
            !p.WorkTypeIsDisabled(WorkTypeDefOf.Warden) && work.GetPriority(WorkTypeDefOf.Warden)==0)
            work.SetPriority(WorkTypeDefOf.Warden, Pawn_WorkSettings.DefaultPriority);
        Log.Message("[CinderForge] Mind rank " + rank + ": " + p.LabelShortCap);
    }
    public static void Save(Pawn __instance) {
        var s = states.GetValue(__instance, _ => new State());
        if(Scribe.mode==LoadSaveMode.Saving && NecronShell.Metal(__instance)) Chassis(__instance);
        Scribe_Values.Look(ref s.chassis, "cfNecronChassis");
        Scribe_Values.Look(ref s.rank, "cfMindRank", -1);
        Scribe_Values.Look(ref s.role, "cfNecronWorkRole", -1);
        Scribe_Values.Look(ref s.preservation, "cfNecronPreservation", -1);
    }
    public static void Capacity(HediffSet __0, PawnCapacityDef __1, ref float __result) {
        if (IsNecron(__0.pawn) && __1.defName == "Talking")
            __result *= Rank(__0.pawn) == 0 ? 0f : Rank(__0.pawn) == 1 ? .5f : 1f;
    }
    public static bool Interact(Pawn ___pawn, Pawn __0, InteractionDef __1, ref bool __result) {
        if ((!IsNecron(___pawn) && !IsNecron(__0))) return true;
        // Recruitment is initiated by the warden. Receiving it does not require the prisoner to speak.
        if (NecronShell.Metal(__0) && (__1 == InteractionDefOf.BuildRapport || __1 == InteractionDefOf.RecruitAttempt)) {
            if (Rank(___pawn) != 0 && __0.health.capacities.CapableOf(PawnCapacityDefOf.Hearing))
                return true;
            __result = false;
            return false;
        }
        var id = __1?.defName ?? "";
        if (Rank(___pawn) == 0 || Rank(__0) == 0 || id.Contains("Romance") || id.Contains("Marriage") || id.Contains("Breakup")) { __result = false; return false; }
        return true;
    }
    public static bool Break(Pawn ___pawn, ref bool __result) {
        if (!IsNecron(___pawn) || Rank(___pawn) > 0) return true;
        __result = false; return false;
    }
    public static void EnsureInteractions(Pawn __0)
    {
        if (NecronShell.Metal(__0) && !__0.Dead) {
            __0.interactions ??= new Pawn_InteractionsTracker(__0);
            __0.needs?.AddOrRemoveNeedsAsAppropriate();
        }
    }

    public static bool Berserk(Pawn ___pawn, MentalStateDef __0, bool __2, bool __4, ref bool __result)
    {
        // These paths can bypass MentalBreaker.TryDoMentalBreak.
        if (!IsNecron(___pawn) || Rank(___pawn) != 0 || __0?.defName != "Berserk" || __2 || !__4)
            return true;
        __result = false;
        return false;
    }

    public static void ReportBerserk(Pawn ___pawn, MentalStateDef __0, string __1, bool __2, bool __4,
        bool __7, bool __8, bool __result)
    {
        if (__result && IsNecron(___pawn) && __0?.defName == "Berserk")
            Log.Message($"[CinderForge] Berserk {___pawn.ThingID} rank={Rank(___pawn)} mood={___pawn.needs?.mood?.CurLevel} forced={__2} moodCause={__4} damage={__7} psycast={__8} reason={__1}");
    }

    public static void ReportUnavailableRecruitment(Pawn __0, Thing __1, bool __2, bool __result)
    {
        if (!__result && __2) DiagnoseRecruitment(__0, __1);
    }

    public static void ReportMissingRecruitmentJob(Pawn __0, Thing __1, bool __2, Job __result)
    {
        if (__result == null && __2) DiagnoseRecruitment(__0, __1);
    }

    public static void ReportRecruitmentMenu(Pawn __0, WorkGiverDef __1, LocalTargetInfo __2,
        FloatMenuOption __result)
    {
        if (__1?.defName=="ChatWithPrisoner" && (__result==null || __result.Disabled))
            DiagnoseRecruitment(__0,__2.Thing);
    }

    static void DiagnoseRecruitment(Pawn warden, Thing target)
    {
        if (target is not Pawn prisoner || prisoner.guest == null || !prisoner.IsPrisonerOfColony ||
            (!NecronShell.Metal(prisoner) && !NecronShell.Metal(warden))) return;

        var mode=prisoner.guest.ExclusiveInteractionMode;
        if (mode != PrisonerInteractionModeDefOf.AttemptRecruit && mode != PrisonerInteractionModeDefOf.ReduceResistance) return;
        string reason;
        if (warden.interactions == null) reason="warden interactions tracker missing";
        else if (!warden.health.capacities.CapableOf(PawnCapacityDefOf.Talking)) reason="warden cannot speak";
        else if (warden.WorkTypeIsDisabled(WorkTypeDefOf.Warden)) reason="warden work disabled";
        else if (warden.Drafted) reason="warden is drafted";
        else if (warden.workSettings is { Initialized: true } work && work.GetPriority(WorkTypeDefOf.Warden)==0)
            reason="warden work is turned off in the Work tab (priority 0)";
        else if (!prisoner.health.capacities.CapableOf(PawnCapacityDefOf.Hearing)) reason="prisoner cannot hear";
        else if (prisoner.InMentalState) reason="prisoner in mental state";
        else if (!prisoner.guest.PrisonerIsSecure) reason="prisoner not secure";
        else if (!prisoner.guest.ScheduledForInteraction) reason="prisoner conversation cooldown";
        else if (!prisoner.Awake()) reason="prisoner not awake";
        else if (prisoner.Downed && !prisoner.InBed()) reason="downed prisoner out of bed";
        else if (mode == PrisonerInteractionModeDefOf.ReduceResistance && prisoner.guest.Resistance <= 0f)
            reason="resistance already zero";
        else reason="check reachability, reservation and forbidden status";

        Log.WarningOnce($"[CinderForge] Forced prisoner chat unavailable: {warden.ThingID} → {prisoner.ThingID}, {reason}.",
            Gen.HashCombineInt(Gen.HashCombineInt(warden.thingIDNumber, prisoner.thingIDNumber), reason.GetHashCode()));
    }

    public static void Install(Harmony h) {
        void Hook(Type t, string name, string handler, bool prefix) {
            try {
                var m = AccessTools.Method(t, name) ?? throw new MissingMethodException(name);
                var cb = new HarmonyMethod(typeof(NecronMind), handler);
                h.Patch(m, prefix ? cb : null, prefix ? null : cb);
                Log.Message("[CinderForge] Mind hook: " + name);
            } catch (Exception e) { Log.Warning("[CinderForge] Mind hook failed: " + name + " " + e.GetBaseException().Message); }
        }
        Hook(typeof(PawnComponentsUtility), "AddComponentsForSpawn", nameof(EnsureInteractions), false);
        Hook(typeof(MentalStateHandler), "TryStartMentalState", nameof(Berserk), true);
        Hook(typeof(MentalStateHandler), "TryStartMentalState", nameof(ReportBerserk), false);
        Hook(typeof(Pawn), "ExposeData", nameof(Save), false);
        Hook(typeof(PawnCapacityUtility), "CalculateCapacityLevel", nameof(Capacity), false);
        Hook(typeof(Pawn_InteractionsTracker), "TryInteractWith", nameof(Interact), true);
        var breaker = typeof(Pawn).Assembly.GetType("Verse.AI.MentalBreaker");
        if (breaker != null) Hook(breaker, "TryDoMentalBreak", nameof(Break), true);
        Hook(typeof(WorkGiver_Warden_Chat), nameof(WorkGiver_Warden_Chat.HasJobOnThing), nameof(ReportUnavailableRecruitment), false);
        Hook(typeof(WorkGiver_Warden_Chat), nameof(WorkGiver_Warden_Chat.JobOnThing), nameof(ReportMissingRecruitmentJob), false);
        Hook(typeof(FloatMenuOptionProvider_WorkGivers), "GetWorkGiverOption", nameof(ReportRecruitmentMenu), false);
        NecronProtocols.Install(h);
        NecronPresentation.Install(h);
    }
}
