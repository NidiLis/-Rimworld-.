
using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace CinderForge;

// The worker hauls each reserved stack to the work site. Delivered items are
// escrowed by the active job and returned on any exit, including destruction.
public abstract class JobDriver_NecronSupplied : JobDriver, IThingHolder
{
    ThingOwner<Thing> delivered;
    int deliveryVersion=2;
    protected JobDriver_NecronSupplied() => delivered=new ThingOwner<Thing>(this);
    public IThingHolder ParentHolder => pawn;
    public ThingOwner GetDirectlyHeldThings() => delivered;
    public void GetChildHolders(List<IThingHolder> children) =>
        ThingOwnerUtility.AppendThingHoldersFromThings(children,delivered);

    internal static bool Plan(Pawn worker,Job job,params (ThingDef def,int count)[] costs)
    {
        if(worker.Map is not Map map) return false;
        var targets=new List<LocalTargetInfo>();
        var counts=new List<int>();
        foreach(var (def,count) in costs) {
            int remaining=count;
            int capacity=worker.carryTracker.MaxStackSpaceEver(def);
            if(capacity<=0) return false;
            foreach(var item in worker.inventory.innerContainer.Where(t=>t.def==def)) {
                int take=Math.Min(remaining,item.stackCount);
                targets.Add(item);
                counts.Add(take);
                remaining-=take;
                if(remaining==0) break;
            }
            if(remaining==0) continue;
            foreach(var stack in map.listerThings.ThingsOfDef(def).OrderBy(t=>worker.Position.DistanceToSquared(t.Position))) {
                if(stack.IsForbidden(worker)) continue;
                int take=Math.Min(remaining,stack.stackCount);
                if(!worker.CanReserveAndReach(stack,PathEndMode.Touch,Danger.Some,1,take)) continue;
                for(int left=take;left>0;left-=capacity) {
                    targets.Add(stack);
                    counts.Add(Math.Min(capacity,left));
                }
                remaining-=take;
                if(remaining==0) break;
            }
            if(remaining!=0) return false;
        }
        if(job!=null) {
            job.targetQueueB=targets;
            job.countQueue=counts;
        }
        return true;
    }

    protected bool ReserveMaterials(bool errorOnFailed)
    {
        if(job.targetQueueB==null) return true;
        for(int i=0;i<job.targetQueueB.Count;i++)
            if(job.targetQueueB[i].Thing?.ParentHolder!=pawn.inventory && !pawn.Reserve(job.targetQueueB[i],job,1,job.countQueue[i],null,errorOnFailed)) return false;
        return true;
    }

    protected IEnumerable<Toil> Deliver(Func<LocalTargetInfo> site)
    {
        this.FailOn(()=>deliveryVersion<2);
        AddFinishAction(_=>ReturnMaterials());
        var next=ToilMaker.MakeToil("SelectRestorationMaterial");
        var fromInventory=ToilMaker.MakeToil("TakeRestorationMaterialFromInventory");
        var done=ToilMaker.MakeToil("RestorationMaterialsDelivered");
        yield return Toils_Jump.JumpIf(done,()=>job.targetQueueB.NullOrEmpty());
        next.defaultCompleteMode=ToilCompleteMode.Instant;
        next.initAction=()=>{
            job.targetC=job.targetQueueB[0];
            job.count=job.countQueue[0];
            job.targetQueueB.RemoveAt(0);
            job.countQueue.RemoveAt(0);
        };
        yield return next;
        yield return Toils_Jump.JumpIf(fromInventory,()=>job.targetC.Thing?.ParentHolder==pawn.inventory);
        yield return Toils_Goto.GotoThing(TargetIndex.C,PathEndMode.Touch).FailOnForbidden(TargetIndex.C);
        yield return Toils_General.Do(()=>{
            var stack=job.targetC.Thing;
            if(stack==null || !stack.Spawned || stack.IsForbidden(pawn) ||
                stack.stackCount<job.count || pawn.carryTracker.CarriedThing!=null ||
                pawn.carryTracker.TryStartCarry(stack,job.count,reserve:false)!=job.count)
                EndJobWith(JobCondition.Incompletable);
        });
        var carry=ToilMaker.MakeToil("CarryRestorationMaterialToSite");
        carry.initAction=()=>pawn.pather.StartPath(site(),PathEndMode.Touch);
        carry.defaultCompleteMode=ToilCompleteMode.PatherArrival;
        yield return carry;
        yield return Toils_General.Do(()=>{
            var item=pawn.carryTracker.CarriedThing;
            if(item==null || pawn.carryTracker.innerContainer.TryTransferToContainer(item,delivered,item.stackCount,canMergeWithExistingStacks:false)!=job.count)
                EndJobWith(JobCondition.Incompletable);
        });
        yield return Toils_Jump.JumpIf(next,()=>!job.targetQueueB.NullOrEmpty());
        yield return Toils_Jump.Jump(done);
        fromInventory.defaultCompleteMode=ToilCompleteMode.Instant;
        fromInventory.initAction=()=>{
            var item=job.targetC.Thing;
            if(item==null || pawn.inventory.innerContainer.TryTransferToContainer(item,delivered,job.count,canMergeWithExistingStacks:false)!=job.count)
                EndJobWith(JobCondition.Incompletable);
        };
        yield return fromInventory;
        yield return Toils_Jump.JumpIf(next,()=>!job.targetQueueB.NullOrEmpty());
        done.defaultCompleteMode=ToilCompleteMode.Instant;
        yield return done;
    }

    protected bool Pay(params (ThingDef def,int count)[] costs)
    {
        foreach(var (def,count) in costs)
            if(delivered.Where(t=>t.def==def).Sum(t=>t.stackCount)<count) return false;
        foreach(var (def,count) in costs) {
            int remaining=count;
            foreach(var item in delivered.Where(t=>t.def==def).ToArray()) {
                int take=Math.Min(remaining,item.stackCount);
                if(take==item.stackCount) item.Destroy();
                else item.SplitOff(take).Destroy();
                remaining-=take;
                if(remaining==0) break;
            }
        }
        return true;
    }

    void ReturnMaterials()
    {
        if(delivered.Count==0) return;
        if(pawn.MapHeld is Map map)
            delivered.TryDropAll(pawn.PositionHeld,map,ThingPlaceMode.Near);
        if(delivered.Count>0 && pawn.inventory!=null)
            delivered.TryTransferAllToContainer(pawn.inventory.innerContainer);
    }

    public override void ExposeData()
    {
        Scribe_Values.Look(ref deliveryVersion,"cfPhysicalDeliveryVersion",0);
        base.ExposeData();
        Scribe_Deep.Look(ref delivered,"cfDeliveredRestorationMaterials",this);
        if(Scribe.mode==LoadSaveMode.PostLoadInit) delivered??=new ThingOwner<Thing>(this);
    }
}
