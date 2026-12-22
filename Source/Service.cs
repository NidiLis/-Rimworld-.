using System;
using System.Collections.Generic;
using Verse;
using RimWorld;

namespace CinderForge;

public class ServiceRank : Hediff
{
    int readyAt;
    string Line => def.defName.Substring(0, def.defName.Length - "_Service".Length);
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref readyAt, "cfOrderReadyAt");
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        var inherited = base.GetGizmos();
        if (inherited != null) foreach (var g in inherited) yield return g;
        if (!pawn.Spawned || !pawn.IsColonistPlayerControlled || pawn.Downed || CurStageIndex < 1) yield break;
        var effect = DefDatabase<HediffDef>.GetNamed(Line+"Order");
        var command = new Command_Action {
            defaultLabel = effect.label,
            defaultDesc = effect.description + "\nДлительность — час. " +
                (CurStageIndex >= 3 ? "Действует также на колонистов в радиусе " + NecronProtocols.OrderRadius(pawn) + " клеток." : "Личный приказ. На четвёртом ранге становится групповым.") +
                "\nВосстановление — 12 часов, на высшем ранге — 8. Приказы не складываются.",
            icon = DefDatabase<GeneDef>.GetNamed(Line+"Gene").Icon,
            action = () => Issue(effect)
        };
        int left = readyAt - Find.TickManager.TicksGame;
        if (left > 0) command.Disable("Осталось часов: " + Math.Ceiling(left / 2500.0));
        else if (UnderOrders(pawn)) command.Disable("Уже выполняет приказ");
        yield return command;
    }

    static bool UnderOrders(Pawn target) =>
        target.health.hediffSet.hediffs.Exists(h => h.def.defName.StartsWith("CF_", StringComparison.Ordinal)
            && h.def.defName.EndsWith("Order", StringComparison.Ordinal));

    void Issue(HediffDef effect)
    {
        if (!pawn.Spawned || pawn.Downed || readyAt > Find.TickManager.TicksGame || UnderOrders(pawn)) return;
        readyAt = Find.TickManager.TicksGame + (CurStageIndex == 4 ? 20000 : 30000);
        foreach (var ally in pawn.Map.mapPawns.FreeColonistsSpawned)
        {
            if (pawn != ally && (CurStageIndex < 3 || !ally.Position.InHorDistOf(pawn.Position, NecronProtocols.OrderRadius(pawn)))) continue;
            if (UnderOrders(ally)) continue;
            ally.health.AddHediff(effect);
            if (effect.defName == "CF_NecronOrder")
                foreach (var h in ally.health.hediffSet.hediffs)
                    if (h is Hediff_Injury wound && !wound.IsPermanent()) { wound.Heal(6); break; }
        }
        Messages.Message(pawn.LabelShortCap + " — " + effect.label, pawn, MessageTypeDefOf.TaskCompletion);
    }

    public override string TipStringExtra => "Заслуги: " + (int)(Severity - 1) +
        " / 300\nПовышения за 20, 60, 150 и 300 очков. Учитываются победы, ремесло, стройка, медицина и наука.";
}

public class Service : GameComponent
{
    public Service(Game game) { }
    static readonly RecordDef Crafted = DefDatabase<RecordDef>.GetNamed("ThingsCrafted");
    static readonly RecordDef Built = DefDatabase<RecordDef>.GetNamed("ThingsConstructed");
    static readonly RecordDef Research = DefDatabase<RecordDef>.GetNamed("ResearchPointsResearched");
    static readonly RecordDef Medic = DefDatabase<RecordDef>.GetNamed("TimesTendedTo");

    public override void GameComponentTick()
    {
        if (Find.TickManager.TicksGame % 2500 != 0) return;
        foreach (var p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
        {
            UpdateRank(p);
            if (!p.Spawned && NecronShell.Metal(p) && !p.Dead)
            {
                NecronIdentity.Normalize(p);
                NecronPhysiology.Maintain(p);
            }
        }
    }

    public static void UpdateRank(Pawn p)
    {
        var id = p.genes?.Xenotype?.defName;
        var def = id != null && id.StartsWith("CF_", StringComparison.Ordinal)
            ? DefDatabase<HediffDef>.GetNamedSilentFail(id + "_Service") : null;
        ServiceRank current = null;
        var list = p.health.hediffSet.hediffs;
        for (int i = list.Count - 1; i >= 0; i--)
            if (list[i] is ServiceRank rank)
            {
                if (rank.def != def) p.health.RemoveHediff(rank);
                else current = rank;
            }
        if (def == null || p.records == null) return;
        var r = p.records;
        int merit = (int)(5 * r.GetValue(RecordDefOf.KillsHumanlikes) +
            5 * r.GetValue(RecordDefOf.KillsMechanoids) + r.GetValue(Crafted) +
            r.GetValue(Built) / 4 + r.GetValue(Research) / 80 + r.GetValue(Medic) * 2);
        current ??= (ServiceRank)p.health.AddHediff(def);
        var stage = current.CurStageIndex;
        int target = Math.Min(301, merit + 1);
        if (current.Severity == target) return;
        current.Severity = target;
        if (current.CurStageIndex > stage)
            Messages.Message(p.LabelShortCap + " получает звание «" + current.CurStage.label + "».", p, MessageTypeDefOf.PositiveEvent);
    }
}

public class Induction : Recipe_Surgery
{
    public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null) =>
        thing is Pawn p && p.genes?.Xenotype == XenotypeDefOf.Baseliner &&
        p.genes.Xenogenes.Count == 0 && p.ageTracker.AgeBiologicalYears >= 18 &&
        base.AvailableOnNow(thing, part);

    public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn surgeon, List<Thing> ingredients, Bill bill)
    {
        if (!AvailableOnNow(pawn, part) || CheckSurgeryFail(surgeon, pawn, ingredients, part, bill)) return;
        var type = DefDatabase<XenotypeDef>.GetNamed(recipe.defName.Substring("Induct_".Length));
        pawn.genes.SetXenotype(type);
        Service.UpdateRank(pawn);
        Messages.Message(pawn.LabelShortCap + " прошёл посвящение. Линия: " + type.label, pawn, MessageTypeDefOf.PositiveEvent);
    }
}

