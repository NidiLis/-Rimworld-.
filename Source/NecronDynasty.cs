using System;
using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CinderForge;

// Individual identity; campaign choice applies only to the initial roster.
public class NecronDynasty : GameComponent
{
    public NecronDynasty(Game game) { }
    private int selected = -1;
    private int nextOffer;
    private bool enabled;
    private List<Pawn> starting = new();
    private bool rosterCaptured;
    private sealed class Identity { public int index = -1; }
    private static readonly ConditionalWeakTable<Pawn, Identity> identities = new();
    private static bool IsNecron(Pawn p) => p?.genes?.Xenotype?.defName == "CF_Necron";
    private static Identity Data(Pawn p) => identities.GetValue(p, _ => new Identity());
    private static int Ensure(Pawn p)
    {
        var data = Data(p);
        if (data.index < 0 || data.index >= Names.Length) {
            // Stable fallback for old pawns; no consumption of the simulation RNG by UI.
            data.index = (int)((uint)p.thingIDNumber * 2654435761u % (uint)Names.Length);
        }
        return data.index;
    }
    internal static int IndexFor(Pawn pawn) => Ensure(pawn);
    public static bool Assign(Pawn p, int index)
    {
        if (!IsNecron(p) || index < 0 || index >= Names.Length) return false;
        Data(p).index = index;
        return true;
    }
    public static string NameFor(Pawn p)
    {
        if (!IsNecron(p)) return null;
        var component = Current.Game?.GetComponent<NecronDynasty>();
        if (component != null && component.enabled && component.selected < 0 && component.starting.Contains(p))
            return "CF_DynastyUnchosen".Translate();
        return DynastyName(Ensure(p));
    }
    public static void Install(Harmony h)
    {
        void Hook(Type type, string name, string handler, bool prefix = false)
        {
            try {
                var target = AccessTools.Method(type, name) ?? throw new MissingMethodException(type.FullName, name);
                var patch = new HarmonyMethod(typeof(NecronDynasty), handler);
                h.Patch(target, prefix ? patch : null, prefix ? null : patch);
                Log.Message("[CinderForge] Dynasty hook: " + name);
            } catch (Exception e) { Log.Error("[CinderForge] Dynasty hook " + name + ": " + e.GetBaseException()); }
        }
        Hook(typeof(Pawn), "ExposeData", nameof(ExposePawn));
        Hook(typeof(PawnGenerator), "GenerateGenes", nameof(Generated));
        Hook(typeof(Game), "InitNewGame", nameof(CaptureBeforeStart), true);
        var desc = AccessTools.Method(typeof(Pawn), "MainDesc");
        if (desc?.ReturnType == typeof(string)) Hook(typeof(Pawn), "MainDesc", nameof(Describe));
        else if (desc?.ReturnType == typeof(TaggedString)) Hook(typeof(Pawn), "MainDesc", nameof(DescribeTagged));
        else Log.Warning("[CinderForge] Dynasty: character description API unavailable");

    }
    public static void Generated(Pawn __0)
    {
        if (IsNecron(__0) && Data(__0).index < 0) Data(__0).index = Rand.Range(0, Names.Length);
    }
    public static void ExposePawn(Pawn __instance)
    {
        if (!IsNecron(__instance) && Scribe.mode == LoadSaveMode.Saving) return;
        var data = Data(__instance);
        if (Scribe.mode == LoadSaveMode.Saving && IsNecron(__instance)) Ensure(__instance);
        Scribe_Values.Look(ref data.index, "cfIndividualDynasty", -1);
    }
    public static void Describe(Pawn __instance, ref string __result)
    {
        var name = NameFor(__instance);
        if (name != null) {
            var label="CF_DynastyDisplay".Translate(name).ToString();
            if(!__result.Contains(label)) __result += " — " + label;
        }
    }
    public static void DescribeTagged(Pawn __instance, ref TaggedString __result)
    {
        var name = NameFor(__instance);
        if (name != null) {
            var label="CF_DynastyDisplay".Translate(name).ToString();
            if(!__result.ToString().Contains(label)) __result = __result.ToString() + " — " + label;
        }
    }
    public static void Inspect(Pawn __instance, ref string __result)
    {
        var name = NameFor(__instance);
        if (name != null) __result += "\n" + "CF_DynastyDisplay".Translate(name);
    }
    public static void CaptureBeforeStart(Game __instance)
    {
        var component = __instance.GetComponent<NecronDynasty>();
        if (component == null) return;
        try {
            var init = AccessTools.Property(typeof(Game), "InitData")?.GetValue(__instance)
                ?? AccessTools.Field(typeof(Game), "initData")?.GetValue(__instance);
            if (init == null) return;
            var type = init.GetType();
            var pawns = AccessTools.Field(type, "startingAndOptionalPawns")?.GetValue(init) as IEnumerable<Pawn>;
            var count = AccessTools.Field(type, "startingPawnCount")?.GetValue(init)
                ?? AccessTools.Property(type, "StartingPawnCount")?.GetValue(init);
            if (pawns == null || count is not int n || n <= 0) return;
            component.starting = pawns.Take(n).Where(IsNecron).ToList();
            component.rosterCaptured = true;
            Log.Message("[CinderForge] Dynasty: initial roster captured, necrons=" + component.starting.Count);
        } catch (Exception e) { Log.Warning("[CinderForge] Dynasty: roster capture unavailable: " + e.GetBaseException().Message); }
    }

    private static readonly string[] Names = {
        "Саутех", "Мефрит", "Новокх", "Нефрех", "Нихилакх", "Сарехан", "Майнарх"
    };
    private static string DynastyName(int index) => ("CF_DynastyName"+index).Translate();
    private static string DynastyEffects(int index) => ("CF_DynastyEffects"+index).Translate();
    public override void StartedNewGame()
    {
        if (!rosterCaptured) {
            starting = Find.Maps.Where(m => m.IsPlayerHome).SelectMany(m => m.mapPawns.FreeColonistsSpawned).Where(IsNecron).Distinct().ToList();
            rosterCaptured = true;
            Log.Warning("[CinderForge] Dynasty: using initial spawned roster fallback, necrons=" + starting.Count);
        }
        var scenarioName = Find.Scenario?.name ?? "";
        if (starting.Count >= 3 && scenarioName.Contains("Пробуждение гробницы")) {
            int rank = scenarioName.Contains("Бессмертный") ? 1 : scenarioName.Contains("Криптек") ? 4 : 3;
            string chassis=rank==1?"Immortal":rank==4?"Cryptek":"Lord";
            for(int i=0;i<starting.Count;i++) {
                int assignedRank = i==0 ? rank : (scenarioName=="Пробуждение гробницы" && i<3 ? 4 : 0);
                string chassis=assignedRank==4?"Cryptek":assignedRank==3?"Lord":assignedRank==1?"Immortal":"Warrior";
                NecronMind.SetChassis(starting[i],chassis);
                NecronMind.Assign(starting[i],assignedRank);
                Log.Message($"[CinderForge] Initial Necron roster: index={i} pawn={starting[i].ThingID} " +
                    $"chassis={chassis} rank={assignedRank} backstory={starting[i].story?.Adulthood?.identifier}");
            }
        }
        enabled = starting.Count > 0;
        Log.Message("[CinderForge] Dynasty: new game initialized, initial necrons=" + starting.Count);
    }
    public override void ExposeData()
    {
        Scribe_Values.Look(ref enabled, "cfPawnDynastyEnabled", false);
        Scribe_Values.Look(ref selected, "cfPawnDynastySelected", -1);
        Scribe_Values.Look(ref nextOffer, "cfPawnDynastyNextOffer", 0);
        Scribe_Collections.Look(ref starting, "cfDynastyInitialRoster", LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && starting == null) starting = new List<Pawn>();
    }
    public override void GameComponentTick()
    {
        if (selected >= 0 || Find.TickManager.TicksGame % 250 != 0) return;
        int now = Find.TickManager.TicksGame;
        if (now < nextOffer || Find.CurrentMap == null || !Find.CurrentMap.IsPlayerHome) return;
        if (!enabled || starting == null || !starting.Any(p => IsNecron(p) && !p.Dead && p.Spawned && p.Faction == Faction.OfPlayer)) return;
        // If dismissed, offer again the next day. No selection is made implicitly.
        nextOffer = now + 60000;
        Log.Message("[CinderForge] Dynasty: opening event");
        OfferChoices();
    }
    private void OfferChoices()
    {
        if (selected >= 0) return;
        Find.WindowStack.Add(new DynastyWindow(Choose));
        Log.Message("[CinderForge] Dynasty: custom window added");
    }
    private sealed class DynastyWindow : Window
    {
        private readonly Action<int> choose;
        private bool drawn;
        public DynastyWindow(Action<int> choose)
        {
            this.choose = choose;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
        }
        public override Vector2 InitialSize => new Vector2(900f, 690f);
        public override void DoWindowContents(Rect rect)
        {
            if (!drawn) {
                drawn = true;
                Log.Message("[CinderForge] Dynasty: custom window drawing");
            }
            Widgets.Label(new Rect(0f, 0f, rect.width, 32f), "CF_DynastyTitle".Translate());
            Widgets.Label(new Rect(0f, 36f, rect.width, 64f), "CF_DynastyPrompt".Translate());
            float step = (rect.height - 110f) / 9f;
            for (int i = 0; i < Names.Length; i++) {
                if (Widgets.ButtonText(new Rect(0f, 105f + i * step, rect.width, step - 5f), DynastyName(i) + "\n" + DynastyEffects(i))) {
                    choose(i);
                    Close();
                    return;
                }
            }
            if (Widgets.ButtonText(new Rect(0f, 105f + 7f * step, rect.width, step - 5f), "CF_DynastyRandom".Translate())) {
                choose(Rand.Range(0, Names.Length));
                Close();
                return;
            }
            if (Widgets.ButtonText(new Rect(0f, 105f + 8f * step, rect.width, step - 5f), "CF_DynastyLater".Translate())) {
                Log.Message("[CinderForge] Dynasty: postponed");
                Close();
            }
        }
    }
    private void Choose(int index)
    {
        if (selected >= 0 || index < 0 || index >= Names.Length) return;
        int assigned = 0;
        foreach (var pawn in starting) if (Assign(pawn, index)) assigned++;
        selected = index;
        starting.Clear();
        Log.Message($"[CinderForge] Dynasty selected: {Names[index]}, initial pawns={assigned}");
        Messages.Message("CF_DynastyChosen".Translate(DynastyName(index)), MessageTypeDefOf.TaskCompletion);
    }
}
