using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace CinderForge;

internal static class NecronMaterials
{
    internal static ThingDef Metal => ThingDef.Named("CF_Necrodermis");
    internal static WorkTypeDef Work => DefDatabase<WorkTypeDef>.GetNamed("CF_NecronRestoration");
    internal static bool Technical(Pawn p) => p?.skills!=null && (NecronShell.Metal(p) && NecronMind.Role(p)==4
        || p.skills.GetSkill(SkillDefOf.Crafting).Level>=6 && (p.CombinedDisabledWorkTags & WorkTags.Crafting)==0);
    internal static bool Eligible(Pawn p) => p?.skills!=null && (NecronShell.Metal(p) || (p.CombinedDisabledWorkTags & WorkTags.Crafting)==0);
    internal static bool Specialist(Pawn p) => Technical(p) && (!NecronShell.Metal(p) || NecronMind.Rank(p)>0);
    internal static bool ModuleResearch => DefDatabase<ResearchProjectDef>.GetNamed("CF_ModuleResearch").IsFinished;

    internal static Hediff_Injury Wound(Pawn patient,Pawn worker) =>
        patient.health.hediffSet.hediffs.OfType<Hediff_Injury>()
            .Where(h=>h.Part!=null && h.Severity>=.05f && !patient.health.hediffSet.PartIsMissing(h.Part) &&
                (h.Part.def.defName!="CF_Matrix" || Specialist(worker)))
            .OrderByDescending(h=>h.Severity).FirstOrDefault();

    internal static float RepairAmount(Pawn worker,Pawn patient,bool station) =>
        (station?10f:Technical(worker)?8f:5f)*NecronProtocols.Repair(patient);
    internal static int Cost(float severity,bool station) => Math.Max(1,UnityEngine.Mathf.CeilToInt(severity*(station?.8f:1f)/5f));

    internal static bool PatchTarget(Pawn worker,Pawn patient,bool station,bool forced) =>
        Eligible(worker) && NecronShell.Metal(patient) && !patient.Dead && !patient.Drafted &&
        (worker!=patient || station || forced) && patient.Faction==worker.Faction &&
        worker.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);

    internal static int PatchCost(Pawn worker,Pawn patient,Hediff_Injury wound,bool station) =>
        Cost(Math.Min(wound.Severity,RepairAmount(worker,patient,station)),station);

    internal static bool Patch(Pawn worker,Pawn patient,bool station,Func<(ThingDef,int)[],bool> pay)
    {
        if(!PatchTarget(worker,patient,station,true) || Wound(patient,worker) is not {} wound) return false;
        float amount=Math.Min(wound.Severity,RepairAmount(worker,patient,station));
        if(!pay(new[]{(Metal,Cost(amount,station))})) return false;
        wound.Heal(amount);
        return true;
    }

    internal static ThingDef Module(BodyPartRecord part) => part?.def.defName switch {
        "CF_Grip"=>ThingDef.Named("CF_ModuleGrip"),
        "CF_Support"=>ThingDef.Named("CF_ModuleSupport"),
        "CF_Audio"=>ThingDef.Named("CF_ModuleAudio"),
        "CF_Voice"=>ThingDef.Named("CF_ModuleVoice"),
        "CF_Optic"=>ThingDef.Named("CF_ModuleOptic"),
        _=>null
    };

    internal static bool Salvageable(Corpse corpse) => NecronShell.Metal(corpse?.InnerPawn) &&
        (NecronReanimation.Entry(corpse)?.status is ReanimationStatus.Irreversible or ReanimationStatus.Exhausted ||
        NecronReanimation.Destruction(corpse.InnerPawn)!=null);

    internal static int SalvageYield(Corpse corpse)
    {
        var p=corpse.InnerPawn;
        int maximum=NecronMind.Chassis(p) switch {"Lord"=>40,"Cryptek"=>35,"Immortal"=>30,_=>20};
        var parts=p.RaceProps.body.AllParts;
        float integrity=0;
        foreach(var part in parts)
            if(!p.health.hediffSet.PartIsMissing(part))
                integrity+=UnityEngine.Mathf.Clamp01(p.health.hediffSet.GetPartHealth(part)/part.def.GetMaxHealth(p));
        return UnityEngine.Mathf.FloorToInt(maximum*integrity/parts.Count);
    }
}

public enum RestorationOperation { None, Patch, Install, Reanimate }

public sealed class Building_NecronRestoration : Building
{
    internal Thing patient;
    internal RestorationOperation operation;
    internal int partIndex=-1;
    internal float progress;
    int cachedStaffUntil;
    Pawn availableStaff;
    internal bool Powered => GetComp<CompPowerTrader>()?.PowerOn==true;
    internal bool Complex => def.defName=="CF_NecronComplex";
    internal int WorkTicks => operation==RestorationOperation.Reanimate?5000:operation==RestorationOperation.Install?3000:1500;
    internal BodyPartRecord Part => patient is Pawn p && partIndex>=0 && partIndex<p.RaceProps.body.AllParts.Count
        ? p.RaceProps.body.AllParts[partIndex] : null;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref patient,"cfRestorationTarget");
        Scribe_Values.Look(ref operation,"cfRestorationOperation");
        Scribe_Values.Look(ref partIndex,"cfRestorationPart",-1);
        Scribe_Values.Look(ref progress,"cfRestorationProgress");
    }
    void Queue(Thing target,RestorationOperation mode,int part=-1)
    {
        patient=target; operation=mode; partIndex=part; progress=0f; cachedStaffUntil=0;

    }
    internal void Clear() => Queue(null,RestorationOperation.None);

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach(var gizmo in base.GetGizmos()) yield return gizmo;
        if(Faction!=Faction.OfPlayer) yield break;
        if(patient!=null) {
            yield return Command("CF_CancelRestoration",Clear);
            yield break;
        }
        if(Complex)
            yield return Command("CF_QueueReanimation",ChooseCorpse);
        else
            yield return Command("CF_QueueRepair",ChooseLive);
    }
    static Command_Action Command(string key,Action action) => new() {
        defaultLabel=key.Translate(), defaultDesc=(key+"Desc").Translate(),
        icon=ThingDef.Named("CF_Necrodermis").uiIcon, action=action
    };
    void ChooseCorpse()
    {
        var options=new List<FloatMenuOption>();
        foreach(var corpse in Map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).OfType<Corpse>()) {
            if(!NecronShell.Metal(corpse.InnerPawn)) continue;
            var target=corpse;
            if(corpse.InnerPawn.Faction==Faction && NecronReanimation.Entry(corpse)?.status==ReanimationStatus.Failed)
                options.Add(new FloatMenuOption(corpse.LabelCap,()=>Queue(target,RestorationOperation.Reanimate)));
        }
        Open(options);
    }
    void ChooseLive()
    {
        Open(Map.mapPawns.FreeColonistsSpawned.Where(NecronShell.Metal)
            .Where(p=>p.health.hediffSet.hediffs.Any(h=>h is Hediff_Injury || h is Hediff_MissingPart m && NecronMaterials.Module(m.Part)!=null))
            .Select(p=>new FloatMenuOption(p.LabelShortCap,()=>Queue(p,RestorationOperation.None))).ToList());
    }

    static void Open(List<FloatMenuOption> options)
    {
        if(options.Count==0) options.Add(new FloatMenuOption("CF_NoEligibleTarget".Translate(),null));
        Find.WindowStack.Add(new FloatMenu(options));
    }

    internal bool ValidTarget => patient!=null && !patient.Destroyed && patient.MapHeld==Map &&
        (Complex ? patient is Corpse c && NecronReanimation.Entry(c)?.status==ReanimationStatus.Failed :
            patient is Pawn { Dead:false, Drafted:false });

    bool CanStaff(Pawn worker) =>
        worker!=patient && NecronMaterials.Eligible(worker) && worker.Spawned && worker.Map==Map && !worker.Downed &&
        !worker.Drafted && !worker.InMentalState && worker.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) &&
        (!Complex || NecronMaterials.Specialist(worker));

    IEnumerable<BodyPartRecord> MissingModules(Pawn p) => p.RaceProps.body.AllParts.Where(part=>
        NecronMaterials.Module(part)!=null && p.health.hediffSet.PartIsMissing(part) &&
        !p.health.hediffSet.PartIsMissing(part.parent));

    internal bool Ready(Pawn worker) => Plan(worker,null);

    internal bool Plan(Pawn worker,Job job)
    {
        if(!Powered || !ValidTarget || !CanStaff(worker) || !InteractionCell.Standable(Map)) return false;
        if(Complex)
            return NecronReanimation.CanDeliverForRepair(worker,(Corpse)patient) &&
                JobDriver_NecronSupplied.Plan(worker,job,NecronReanimation.RepairCosts(true));
        var p=(Pawn)patient;
        bool Try(RestorationOperation mode, BodyPartRecord part, (ThingDef,int) cost)
        {
            if(!JobDriver_NecronSupplied.Plan(worker,job,cost)) return false;
            if(job!=null) {
                int index=part==null ? -1 : p.RaceProps.body.AllParts.IndexOf(part);
                job.targetC=new IntVec3((int)mode,0,index+1);
            }
            return true;
        }
        bool CanInstall(BodyPartRecord part) => part!=null && MissingModules(p).Contains(part) &&
            Try(RestorationOperation.Install,part,(NecronMaterials.Module(part),1));
        var wound=NecronMaterials.Wound(p,worker);
        bool Patch() => wound!=null && Try(RestorationOperation.Patch,null,
            (NecronMaterials.Metal,NecronMaterials.PatchCost(worker,p,wound,true)));
        bool install=NecronMaterials.Specialist(worker) && NecronMaterials.ModuleResearch;
        if(install && operation==RestorationOperation.Install && CanInstall(Part)) return true;
        if(operation==RestorationOperation.Patch && Patch()) return true;
        if(install)
            foreach(var part in MissingModules(p))
                if(Try(RestorationOperation.Install,part,(NecronMaterials.Module(part),1))) return true;
        return Patch();
    }

    internal void StartOperation(IntVec3 planned)
    {
        if(Complex) return;
        var mode=(RestorationOperation)planned.x;
        int index=planned.z-1;
        if(mode!=operation || index!=partIndex) progress=0f;
        operation=mode;
        partIndex=index;
        cachedStaffUntil=0;
    }

    internal bool Finish(Pawn worker,Func<(ThingDef,int)[],bool> pay)
    {
        if(!Powered || !ValidTarget || !CanStaff(worker) || patient.PositionHeld!=InteractionCell || !patient.Spawned) return false;
        if(Complex) {
            if(!NecronReanimation.Repair(worker,(Corpse)patient,true,pay)) return false;
            Clear();
            return true;
        }
        var p=(Pawn)patient;
        switch(operation) {
            case RestorationOperation.Patch:
                if(!NecronMaterials.Patch(worker,p,true,pay)) return false;
                break;
            case RestorationOperation.Install:
                var part=Part;
                if(!NecronMaterials.Specialist(worker) || !NecronMaterials.ModuleResearch || part==null ||
                    !MissingModules(p).Contains(part) || !pay(new[]{(NecronMaterials.Module(part),1)})) return false;
                float manipulationBefore=p.health.capacities.GetLevel(PawnCapacityDefOf.Manipulation);
                p.health.RestorePart(part);
                p.health.hediffSet.DirtyCache();
                p.health.capacities.Notify_CapacityLevelsDirty();
                float manipulationAfter=p.health.capacities.GetLevel(PawnCapacityDefOf.Manipulation);
                Log.Message($"[CinderForge] Module installed: pawn={p.ThingID} part={part.def.defName} " +
                    $"parentMissing={p.health.hediffSet.PartIsMissing(part.parent)} " +
                    $"manipulation={manipulationBefore:0.###}->{manipulationAfter:0.###}");
                break;
            default:return false;
        }
        operation=RestorationOperation.None;
        partIndex=-1;
        progress=0f;
        cachedStaffUntil=0;
        if(!MissingModules(p).Any() && !p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(h=>h.Severity>=.05f))
            Clear();
        return true;
    }

    public override string GetInspectString()
    {
        string result=base.GetInspectString();
        if(patient==null) return result;
        var staff=Map?.mapPawns.FreeColonistsSpawned.Where(CanStaff)
            .Where(p=>p.workSettings?.Initialized==true && p.workSettings.WorkIsActive(NecronMaterials.Work)).ToList();
        var active=staff?.FirstOrDefault(p=>p.CurJob?.GetTarget(TargetIndex.A).Thing==this);
        int tick=Find.TickManager.TicksGame;
        if(active==null && tick>=cachedStaffUntil) {
            availableStaff=staff?.FirstOrDefault(Ready);
            cachedStaffUntil=tick+60;
        }
        var available=active ?? availableStaff;
        string status=!ValidTarget?"CF_RestoreInvalid":!Powered?"CF_RestoreNoPower":
            active!=null?"CF_RestoreActive":available!=null?"CF_RestoreReady":staff?.Count>0?"CF_RestoreSupplies":"CF_RestoreNoStaff";
        var text=result+"\n"+"CF_RestoreInspect".Translate(("CF_Operation"+operation).Translate(),patient?.LabelShort ?? "—",
            (progress/WorkTicks).ToStringPercent(),status.Translate());
        if(operation==RestorationOperation.Reanimate && patient is Corpse corpse) {
            text+="\n"+"CF_ComplexCost".Translate();
            var worker=available ?? staff?.FirstOrDefault();
            if(worker!=null && NecronReanimation.Entry(corpse) is { } e)
            {
                var estimate=NecronReanimation.Factors(e,worker,true);
                text+="\n"+"CF_RepairPreview".Translate(worker.LabelShortCap,NecronReanimation.Percent(estimate.BaseChance),
                    NecronReanimation.Percent(estimate.Chance))+"\n"+NecronReanimation.Explain(estimate);
            }
        }
        if(operation==RestorationOperation.Install && NecronMaterials.Module(Part) is ThingDef module)
            text+="\n"+"CF_ModuleCost".Translate(module.LabelCap);
        if(operation is RestorationOperation.Patch or RestorationOperation.None && patient is Pawn p)
        {
            var worker=available ?? staff?.FirstOrDefault();
            var wound=worker==null ? null : NecronMaterials.Wound(p,worker);
            if(wound!=null)
                text+="\n"+"CF_StationRepairCost".Translate(NecronMaterials.Cost(
                    Math.Min(wound.Severity,NecronMaterials.RepairAmount(worker,p,true)),true));
        }
        if(!Complex && patient is Pawn shell) {
            var missing=MissingModules(shell).Select(NecronMaterials.Module).GroupBy(d=>d)
                .Select(g=>g.Key.LabelCap.ToString()+" ×"+g.Count()).ToArray();
            if(missing.Length>0) {
                text+="\n"+"CF_RestoreModulesPending".Translate(string.Join(", ",missing));
                if(!NecronMaterials.ModuleResearch) text+="\n"+"CF_ModuleResearchRequired".Translate();
                else if(staff?.Any(NecronMaterials.Specialist)!=true) text+="\n"+"CF_ModuleSpecialistRequired".Translate();
            }
        }
        return text;
    }
}

public sealed class Building_NecrodermisSynthesizer : Building_WorkTable
{
    // Separate bill table and salvage queue on the same building.
    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach(var gizmo in base.GetGizmos()) yield return gizmo;
        if(Faction!=Faction.OfPlayer) yield break;
        yield return new Command_Action {
            defaultLabel="CF_QueueSalvage".Translate(),defaultDesc="CF_QueueSalvageDesc".Translate(),
            icon=NecronMaterials.Metal.uiIcon,
            action=()=>{
                var options=new List<FloatMenuOption>();
                foreach(var corpse in Map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).OfType<Corpse>()) {
                    if(!NecronShell.Metal(corpse.InnerPawn)) continue;
                    var target=corpse;
                    options.Add(new FloatMenuOption("CF_SalvageOption".Translate(target.LabelCap,NecronMaterials.SalvageYield(target)),()=>{
                        void Start() { if(!Destroyed && target.Spawned) SalvageOrders.Queue(this,target); }
                        if(NecronMaterials.Salvageable(target)) Start();
                        else Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("CF_SalvageConfirm".Translate(target.LabelCap),Start,true));
                    }));
                }
                if(options.Count==0) options.Add(new FloatMenuOption("CF_NoEligibleTarget".Translate(),null));
                Find.WindowStack.Add(new FloatMenu(options));
            }
        };
        if(SalvageOrders.Target(this)!=null)
            yield return new Command_Action {defaultLabel="CF_CancelRestoration".Translate(),action=()=>SalvageOrders.Queue(this,null)};
    }
    public override string GetInspectString()
    {
        var corpse=SalvageOrders.Target(this);
        return base.GetInspectString()+(corpse==null?"":"\n"+"CF_SalvageOption".Translate(corpse.LabelCap,NecronMaterials.SalvageYield(corpse)));
    }
}

public sealed class SalvageOrders : GameComponent
{
    Dictionary<Building_NecrodermisSynthesizer,Corpse> queue=new();
    List<Building_NecrodermisSynthesizer> keys;
    List<Corpse> values;
    bool seededWork;
    public SalvageOrders(Game game) { }
    public override void StartedNewGame() => seededWork=true;
    public override void LoadedGame()
    {
        if(seededWork) return;
        seededWork=true;
        var work=NecronMaterials.Work;
        foreach(var map in Find.Maps)
            foreach(var pawn in map.mapPawns.FreeColonists)
                if(NecronMaterials.Eligible(pawn) && pawn.workSettings?.Initialized==true &&
                    !pawn.WorkTypeIsDisabled(work) && pawn.workSettings.GetPriority(work)==0)
                    pawn.workSettings.SetPriority(work,3);
    }
    static SalvageOrders CurrentOrders=>Current.Game?.GetComponent<SalvageOrders>();
    internal static Corpse Target(Building_NecrodermisSynthesizer table) =>
        CurrentOrders?.queue?.TryGetValue(table,out var c)==true && c!=null && !c.Destroyed ? c : null;
    internal static void Queue(Building_NecrodermisSynthesizer table,Corpse corpse)
    {
        if(CurrentOrders is not {} service) return;
        if(corpse==null) service.queue.Remove(table);
        else service.queue[table]=corpse;
    }
    public override void ExposeData()
    {
        Scribe_Values.Look(ref seededWork,"cfRestorationWorkMigrated");
        Scribe_Collections.Look(ref queue,"cfSalvageOrders",LookMode.Reference,LookMode.Reference,ref keys,ref values);
        if(Scribe.mode==LoadSaveMode.PostLoadInit) queue??=new();
    }
    public override void GameComponentTick()
    {
        if(Find.TickManager.TicksGame%2500==0)
            foreach(var item in queue.Where(e=>e.Key==null || e.Key.Destroyed || e.Value==null || e.Value.Destroyed).ToArray())
                queue.Remove(item.Key);
    }
}
public sealed class WorkGiver_NecronSynthesis : WorkGiver_DoBill
{
    public override Job JobOnThing(Pawn worker,Thing target,bool forced=false)
    {
        if(target is not Building_NecrodermisSynthesizer synth || !NecronMaterials.Eligible(worker) ||
            synth.GetComp<CompPowerTrader>()?.PowerOn!=true || SalvageOrders.Target(synth)!=null) return null;
        if(!forced && !NecronMaterials.Technical(worker) && worker.Map.mapPawns.FreeColonistsSpawned.Any(p=>
            p!=worker && !p.Downed && !p.Drafted && !p.InMentalState && p.Awake() &&
            NecronMaterials.Technical(p) && p.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) &&
            p.workSettings?.Initialized==true && p.workSettings.WorkIsActive(def.workType) &&
            !synth.IsForbidden(p) && p.CanReach(synth,PathEndMode.InteractionCell,Danger.Some))) return null;
        return base.JobOnThing(worker,synth,forced);
    }
}

public sealed class WorkGiver_NecronMaintenance : WorkGiver_Scanner
{
    public override bool Prioritized=>true;
    public override float GetPriority(Pawn worker,TargetInfo target) =>
        target.Thing is Building_NecronRestoration ? 1f : 0f;
    public override PathEndMode PathEndMode=>PathEndMode.Touch;
    public override ThingRequest PotentialWorkThingRequest=>ThingRequest.ForGroup(ThingRequestGroup.Undefined);
    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn p) =>
        p.Map.listerBuildings.allBuildingsColonist.Where(b=>b is Building_NecronRestoration or Building_NecrodermisSynthesizer)
            .Cast<Thing>().Concat(p.Map.mapPawns.FreeColonistsSpawned.Where(NecronShell.Metal));
    public override bool HasJobOnThing(Pawn worker,Thing target,bool forced=false) =>
        FindJob(worker,target,forced,false,out _);

    public override Job JobOnThing(Pawn worker,Thing target,bool forced=false) =>
        FindJob(worker,target,forced,true,out var result) ? result : null;

    bool FindJob(Pawn worker,Thing target,bool forced,bool create,out Job result)
    {
        result=null;
        if(!NecronMaterials.Eligible(worker) || target==null || !target.Spawned ||
            target.IsForbidden(worker) || !worker.CanReserve(target)) return false;
        var station=target as Building_NecronRestoration;
        var synth=target as Building_NecrodermisSynthesizer;
        Thing patient=station!=null ? station.patient : synth!=null ? SalvageOrders.Target(synth) : target as Pawn;
        if(patient==null || !patient.Spawned || patient.IsForbidden(worker) ||
            !worker.CanReserve(patient) || patient is Pawn { Drafted:true }) return false;
        if(target is Building building && (!building.InteractionCell.Standable(worker.Map) ||
            !worker.CanReach(patient,PathEndMode.Touch,Danger.Some) ||
            !worker.CanReach(building.InteractionCell,PathEndMode.Touch,Danger.Some))) return false;

        if(!forced && station==null && synth==null &&
            worker.Map.listerBuildings.allBuildingsColonist.OfType<Building_NecronRestoration>()
                .Any(b=>!b.Complex && b.Powered && b.patient==patient)) return false;
        if(create) result=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("CF_MaintainNecron"),target,patient);
        if(station!=null) return station.Plan(worker,result);
        if(synth!=null) return synth.GetComp<CompPowerTrader>()?.PowerOn==true;
        var p=(Pawn)patient;
        if(!NecronMaterials.PatchTarget(worker,p,false,forced) ||
            NecronMaterials.Wound(p,worker) is not {} wound || (!forced && wound.Severity<5f)) return false;
        if(JobDriver_NecronSupplied.Plan(worker,result,(NecronMaterials.Metal,NecronMaterials.PatchCost(worker,p,wound,false))))
            return true;
        if(forced) JobFailReason.Is("CF_FieldSuppliesUnavailable".Translate());
        return false;
    }
}

public sealed class JobDriver_NecronMaintenance : JobDriver_NecronSupplied
{
    Thing Destination=>job.targetA.Thing;
    Thing Patient=>job.targetB.Thing;
    Building_NecronRestoration Station=>Destination as Building_NecronRestoration;
    Building_NecrodermisSynthesizer Synth=>Destination as Building_NecrodermisSynthesizer;
    bool SameOrder()=> Station is {} s ? s.patient==Patient :
        Synth is {} bench ? SalvageOrders.Target(bench)==Patient : Destination==Patient;
    public override bool TryMakePreToilReservations(bool errorOnFailed) =>
        pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed) &&
        (Destination==Patient || pawn.Reserve(job.targetB,job,1,-1,null,errorOnFailed)) && ReserveMaterials(errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(()=>Patient==null || Patient.Destroyed || Patient.MapHeld!=pawn.Map || !SameOrder() ||
            Patient is Pawn { Dead:true } or Pawn { Drafted:true } || Station is { Powered:false });
        if(Station is { Complex:false } repairStation)
            yield return Toils_General.Do(()=>repairStation.StartOperation(job.targetC.Cell));
        foreach(var toil in Deliver(()=>Destination is Building b ? new LocalTargetInfo(b.InteractionCell) : Patient))
            yield return toil;
        if(Destination is Building building) {
            var cell=building.InteractionCell;
            yield return Toils_General.Do(()=>{ job.targetC=cell;job.count=1; });
            var placed=ToilMaker.MakeToil("CF_PatientPlaced");
            var approach=ToilMaker.MakeToil("CF_PatientApproach");
            var self=Toils_Goto.GotoCell(TargetIndex.C,PathEndMode.OnCell);
            yield return Toils_Jump.JumpIf(placed,()=>Patient.PositionHeld==cell);
            yield return Toils_Jump.JumpIf(self,()=>Patient==pawn);
            yield return Toils_Jump.JumpIf(approach,()=>Patient is Pawn { Downed:false });
            yield return Toils_Goto.GotoThing(TargetIndex.B,PathEndMode.Touch);
            yield return Toils_Haul.StartCarryThing(TargetIndex.B,reserve:false);
            yield return Toils_Haul.CarryHauledThingToCell(TargetIndex.C,PathEndMode.OnCell);
            yield return Toils_General.Do(()=>{
                if(!pawn.carryTracker.TryDropCarriedThing(cell,ThingPlaceMode.Direct,out _))
                    EndJobWith(JobCondition.Incompletable);
            });
            yield return Toils_Jump.Jump(placed);
            approach.defaultCompleteMode=ToilCompleteMode.Delay;
            approach.defaultDuration=1200;
            approach.initAction=()=>{
                if(Patient is Pawn living)
                    living.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto,cell),JobTag.Misc);
            };
            approach.tickAction=()=>{
                if(Station?.Powered!=true) EndJobWith(JobCondition.Incompletable);
                else if(Patient.Position==cell) { HoldPatient(true); ReadyForNextToil(); }
            };
            yield return approach;
            yield return Toils_Jump.Jump(placed);
            yield return self;
            placed.defaultCompleteMode=ToilCompleteMode.Instant;
            placed.initAction=()=>HoldPatient(true);
            yield return placed;
        }
        var fieldApproach=Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
        if(Destination is Building)
            yield return Toils_Goto.GotoCell(TargetIndex.C,PathEndMode.Touch);
        else if(Patient!=pawn)
            yield return fieldApproach;
        var work=ToilMaker.MakeToil("CF_RestorationWork");
        work.defaultCompleteMode=ToilCompleteMode.Never;
        work.initAction=()=>HoldPatient(true);
        work.tickAction=()=>{
            if(Destination is Building b && Patient.PositionHeld!=b.InteractionCell) {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            if(Station is {} station) {
                if(!station.Powered) { EndJobWith(JobCondition.Incompletable); return; }

                HoldPatient();
                station.progress+=1f;
                if(station.progress>=station.WorkTicks) {
                    station.Finish(pawn,Pay);
                    ReadyForNextToil();
                }
            } else if(Synth is {} synth) {
                if(synth.GetComp<CompPowerTrader>()?.PowerOn!=true) { EndJobWith(JobCondition.Incompletable); return; }
                if(++elapsed>=1800) {
                    var corpse=(Corpse)Patient;
                    int count=NecronMaterials.SalvageYield(corpse);
                    corpse.Destroy();
                    SalvageOrders.Queue(synth,null);
                    if(count>0) {
                        var metal=ThingMaker.MakeThing(NecronMaterials.Metal);
                        metal.stackCount=count;
                        GenPlace.TryPlaceThing(metal,synth.InteractionCell,synth.Map,ThingPlaceMode.Near);
                    }
                    ReadyForNextToil();
                }
            } else {
                if(!pawn.Position.AdjacentTo8WayOrInside(Patient.PositionHeld)) { JumpToToil(fieldApproach); return; }
                HoldPatient();
                if(++elapsed>=2250) {
                    NecronMaterials.Patch(pawn,(Pawn)Patient,false,Pay);
                    ReadyForNextToil();
                }
            }
        };
        work.WithProgressBar(TargetIndex.A,()=>Station is {} s ? s.progress/s.WorkTicks : elapsed/(Synth==null?2250f:1800f));
        yield return work;
    }

    int elapsed;
    void HoldPatient(bool force=false)
    {
        if(Patient is Pawn { Downed:false } target && target!=pawn && (force || pawn.IsHashIntervalTick(60)))
            PawnUtility.ForceWait(target,100,pawn,false,false);
    }
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref elapsed,"cfMaintenanceElapsed");
    }
}
