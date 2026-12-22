using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace CinderForge;

internal static class NecronPresentation
{
    internal static void Install(Harmony harmony)
    {
        void Hook(Type owner,string name,string callback,int kind=0)
        {
            try {
                var target=AccessTools.Method(owner,name) ?? throw new MissingMethodException(owner.FullName,name);
                var method=new HarmonyMethod(typeof(NecronPresentation),callback);
                harmony.Patch(target,kind==0?method:null,kind==1?method:null,kind==2?method:null);
            } catch (Exception e) {
                Log.Warning($"[CinderForge] Necron presentation hook {owner.Name}.{name}: {e.GetBaseException().Message}");
            }
        }
        Hook(typeof(PlayLogEntry_Interaction),"ToGameStringFromPOV_Worker",nameof(InteractionText));
        Hook(typeof(InteractionWorker_RecruitAttempt),nameof(InteractionWorker_RecruitAttempt.Interacted),nameof(RecruitLetter),1);
        Hook(typeof(NeedsCardUtility),nameof(NeedsCardUtility.GetSize),nameof(HideMoodPanel),2);
        Hook(typeof(NeedsCardUtility),nameof(NeedsCardUtility.DoNeedsMoodAndThoughts),nameof(HideMoodPanel),2);
        Hook(typeof(Need_Mood),"get_CurInstantLevel",nameof(NeutralMood));
        Hook(typeof(MentalStateHandler),nameof(MentalStateHandler.TryStartMentalState),nameof(SuppressEmotionalState));
        Hook(typeof(Pawn),nameof(Pawn.GetGizmos),nameof(RoleCommand),1);
        Hook(typeof(Pawn),nameof(Pawn.GetJobReport),nameof(IdleReport),1);
    }

    static void IdleReport(Pawn __instance,ref string __result)
    {
        if(NecronShell.Metal(__instance) && __instance.CurJob?.def.defName=="Wait_Wander")
            __result="CF_NecronIdleReport".Translate();
    }

    static bool InteractionText(PlayLogEntry_Interaction __instance, InteractionDef ___intDef,
        Pawn ___initiator, Pawn ___recipient,List<RulePackDef> ___extraSentencePacks,ref string __result)
    {
        if(___initiator==null || !NecronShell.Metal(___recipient)) return true;
        uint seed=(uint)__instance.LogID;
        string key;
        if(___intDef==InteractionDefOf.BuildRapport)
            key="CF_Rapport"+seed%8;
        else if(___intDef==InteractionDefOf.RecruitAttempt) {
            key=___extraSentencePacks?.Contains(RulePackDefOf.Sentence_RecruitAttemptAccepted)==true
                ? "CF_RecruitAccepted" : ___extraSentencePacks?.Contains(RulePackDefOf.Sentence_RecruitAttemptRejected)==true
                    ? "CF_RecruitRejected" : "CF_RecruitOffer"+seed%8;
        } else {
            if(!NecronShell.Metal(___initiator) || ___intDef?.defName is not ("Chitchat" or "DeepTalk" or "KindWords" or "Slight" or "Insult"))
                return true;
            key=___intDef.defName is "Slight" or "Insult" ? "CF_NecronDispute"+seed%3 : "CF_NecronTalk"+seed%24;
        }
        __result=key.Translate(___initiator.LabelShort,___recipient.LabelShort);
        return false;
    }

    static void RecruitLetter(Pawn __1,ref string __3,ref string __4)
    {
        if(!NecronShell.Metal(__1) || __1.Faction!=Faction.OfPlayer || __4.NullOrEmpty()) return;
        __4="CF_RecruitLetterTitle".Translate();
        __3="CF_RecruitLetterText".Translate(__1.LabelShort);
    }

    static Need_Mood VisibleMood(Pawn_NeedsTracker needs,Pawn pawn) =>
        NecronProtocols.Suppressed(pawn) ? null : needs.mood;

    static IEnumerable<CodeInstruction> HideMoodPanel(IEnumerable<CodeInstruction> instructions,System.Reflection.MethodBase __originalMethod)
    {
        var mood=AccessTools.Field(typeof(Pawn_NeedsTracker),nameof(Pawn_NeedsTracker.mood));
        bool pawnIsFirst=__originalMethod.Name==nameof(NeedsCardUtility.GetSize);
        foreach(var instruction in instructions) {
            if(instruction.LoadsField(mood)) {
                yield return new CodeInstruction(pawnIsFirst?OpCodes.Ldarg_0:OpCodes.Ldarg_1)
                    .MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
                yield return CodeInstruction.Call(typeof(NecronPresentation),nameof(VisibleMood));
            } else yield return instruction;
        }
    }

    static bool NeutralMood(Pawn ___pawn,ref float __result)
    {
        if(!NecronProtocols.Suppressed(___pawn)) return true;
        __result=.50f;
        return false;
    }

    static bool SuppressEmotionalState(Pawn ___pawn,bool __2,bool __4) =>
        __2 || !__4 || !NecronProtocols.Suppressed(___pawn);

    static void RoleCommand(Pawn __instance,ref IEnumerable<Gizmo> __result)
    {
        if (NecronShell.Metal(__instance))
            __result=AppendRoleCommand(__result,__instance);
    }

    static IEnumerable<Gizmo> AppendRoleCommand(IEnumerable<Gizmo> original,Pawn __instance)
    {
        foreach(var gizmo in original) yield return gizmo;
        if (__instance.Spawned && __instance.IsColonistPlayerControlled && !__instance.Drafted && !__instance.Downed) {
            var carrier=__instance;
            yield return new Command_Action {
                defaultLabel="CF_LoadNecrodermis".Translate(),
                defaultDesc="CF_LoadNecrodermisDesc".Translate(),
                icon=carrier.genes.Xenotype.Icon,
                action=()=> {
                    var options=new List<FloatMenuOption>();
                    var takeDef=DefDatabase<JobDef>.GetNamedSilentFail("TakeInventory");
                    if(takeDef!=null && carrier.inventory!=null && carrier.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)) {
                        foreach(var stack in carrier.Map.listerThings.ThingsOfDef(NecronMaterials.Metal)) {
                            if(stack.IsForbidden(carrier) || !carrier.CanReserveAndReach(stack,PathEndMode.Touch,Danger.Some,1,1)) continue;
                            var target=stack;
                            options.Add(new FloatMenuOption(target.LabelCap+" "+target.Position,()=> {
                                var job=JobMaker.MakeJob(takeDef,target);
                                job.count=1;
                                carrier.jobs.TryTakeOrderedJob(job,JobTag.Misc);
                            }));
                        }
                    }
                    if(options.Count==0) options.Add(new FloatMenuOption("CF_NoEligibleTarget".Translate(),null));
                    Find.WindowStack.Add(new FloatMenu(options));
                }
            };
        }
        if(!NecronMind.CanDesignateGuard(__instance)) yield break;
        var pawn=__instance;
        bool guard=NecronMind.Role(pawn)==2;
        yield return new Command_Action {
            defaultLabel=(guard?"CF_RestoreSpecialty":"CF_AssignGuard").Translate(),
            defaultDesc="CF_GuardDescription".Translate(),
            icon=pawn.genes.Xenotype.Icon,
            action=()=>NecronMind.DesignateGuard(pawn,!guard)
        };
    }
}
