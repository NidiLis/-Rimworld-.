using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace CinderForge;

public class Arsenal : Building_WorkTable
{
    public bool Powered => this.TryGetComp<CompPowerTrader>()?.PowerOn == true;
    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (var item in base.GetGizmos()) yield return item;
        if (Faction != Faction.OfPlayer || !Spawned || !Map.IsPlayerHome) yield break;
        var mission = Current.Game.GetComponent<LastStand>();
        var call = new Command_Action {
            defaultLabel = "Маяк Рубежа",
            defaultDesc = "Добровольная оборона станции от трёх волн. Удержите маяк, чтобы получить 12 продвинутых компонентов и 120 пластали. Одно прохождение на кампанию.",
            icon = def.uiIcon,
            action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "Запустить маяк? Через 12 игровых часов прибудут враги. Затем последуют ещё две волны с перерывами по 12 часов. Стартовая угроза не ниже 350 очков. Снос или перенос маяка прервёт оборону. Отключение питания не остановит атаки.",
                () => mission.Begin(this), true))
        };
        if (mission.Completed) call.Disable("Рубеж удержан");
        else if (mission.Active) call.Disable(mission.Status);
        else if (!Powered) call.Disable("Нет питания");
        else if (!mission.Enemies.Any()) call.Disable("В мире нет враждебных фракций Рубежа");
        yield return call;
    }
    public override string GetInspectString()
    {
        string text = base.GetInspectString();
        var mission = Current.Game.GetComponent<LastStand>();
        return mission?.Beacon == this ? (text+"\n"+mission.Status).Trim() : text;
    }
}

public partial class LastStand : GameComponent
{
    public LastStand(Game game) {}
    Arsenal beacon;
    int wave, next;
    bool complete, fighting;
    public Arsenal Beacon => beacon;
    public bool Active => beacon != null;
    public bool Completed => complete;
    public IEnumerable<Faction> Enemies => Find.FactionManager.AllFactionsListForReading.Where(
        f => !f.defeated && f.def.defName.StartsWith("CF_", StringComparison.Ordinal) && f.HostileTo(Faction.OfPlayer));
    public string Status => fighting ? $"Оборона Рубежа • волна {wave}/3. Устраните угрозы на карте."
        : $"До волны {wave+1}/3 осталось часов: {Math.Max(0,Math.Ceiling((next-Find.TickManager.TicksGame)/2500.0))}";

    public override void ExposeData()
    {
        Scribe_References.Look(ref beacon, "cfBeacon");
        Scribe_Values.Look(ref wave, "cfWave");
        Scribe_Values.Look(ref next, "cfNext");
        Scribe_Values.Look(ref fighting, "cfFighting");
        Scribe_Values.Look(ref complete, "cfCompleted");
    }

    public void Begin(Arsenal station)
    {
        if (Active || complete || !station.Spawned || !station.Powered || !Enemies.Any()) return;
        beacon=station;
        wave=0;
        fighting=false;
        next=Find.TickManager.TicksGame+30000;
        Message("Маяк передаёт координаты. "+Status);
    }

    void Message(string text) => Messages.Message(text,beacon,MessageTypeDefOf.TaskCompletion);

    internal static bool Launch(Map map, Faction enemy, int waveIndex)
    {
        var parms=StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig,map);
        parms.faction=enemy;
        parms.points=Math.Max(350f, StorytellerUtility.DefaultThreatPointsNow(map))*(1+0.35f*waveIndex);
        parms.raidStrategy=RaidStrategyDefOf.ImmediateAttack;
        parms.raidArrivalMode=PawnsArrivalModeDefOf.EdgeWalkIn;
        parms.forced=true;
        return IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
    }

    public override void GameComponentTick()
    {
        if (!Active || Find.TickManager.TicksGame%250!=0) return;
        Advance();
    }

    void Advance()
    {
        if (!beacon.Spawned || beacon.Faction!=Faction.OfPlayer || !beacon.Map.IsPlayerHome)
        {
            Messages.Message("Связь с маяком потеряна. Оборона прервана.",MessageTypeDefOf.NegativeEvent);
            beacon=null;
            return;
        }
        var map=beacon.Map;
        if (Find.TickManager.TicksGame<next || GenHostility.AnyHostileActiveThreatToPlayer(map)) return;
        if (fighting)
        {
            fighting=false;
            if (wave==3)
            {
                Reward(ThingDefOf.ComponentSpacer,12);
                Reward(ThingDefOf.Plasteel,120);
                Find.LetterStack.ReceiveLetter("Рубеж удержан","Флот вышел на сигнал маяка. У станции выгрузили 12 продвинутых компонентов и 120 пластали.",LetterDefOf.PositiveEvent,beacon);
                complete=true;
                beacon=null;
                return;
            }
            next=Find.TickManager.TicksGame+30000;
            Message("Атака отражена. "+Status);
            return;
        }
        if (!Enemies.TryRandomElement(out var enemy) || !Launch(map,enemy,wave))
        {
            Message("Противник не смог высадиться. Маяк отключён, испытание можно начать заново.");
            beacon=null;
            return;
        }
        fighting=true;
        wave++;
        next=Find.TickManager.TicksGame+2500;
        Message($"Волна {wave}/3 — {enemy.Name}");
    }

    void Reward(ThingDef item,int count)
    {
        while (count>0)
        {
            var stack=ThingMaker.MakeThing(item);
            stack.stackCount=Math.Min(count,item.stackLimit);
            count-=stack.stackCount;
            GenPlace.TryPlaceThing(stack,beacon.Position,beacon.Map,ThingPlaceMode.Near);
        }
    }
}
