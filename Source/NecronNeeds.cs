using System;
using System.Linq;
using System.Reflection;
using Verse;
using RimWorld;

namespace CinderForge;

public static class NecronNeeds
{
    static FieldInfo pawnField;
    static readonly System.Collections.Generic.HashSet<string> reported = new();
    public static void Install(object harmony, Type hm, MethodInfo patch)
    {
        try {
            var tracker = typeof(Pawn).Assembly.GetType("RimWorld.Pawn_NeedsTracker", true);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            pawnField = tracker.GetField("pawn", flags);
            var target = tracker.GetMethods(flags).FirstOrDefault(m => m.Name == "ShouldHaveNeed" && m.ReturnType == typeof(bool) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(NeedDef));
            if (pawnField == null || target == null) throw new InvalidOperationException("Need tracker API unavailable");
            var args = new object[patch.GetParameters().Length];
            args[0] = target;
            args[2] = Activator.CreateInstance(hm, typeof(NecronNeeds).GetMethod(nameof(AfterShouldHaveNeed)));
            patch.Invoke(harmony, args);
            Log.Message("[CinderForge] Experimental Necron food/rest filter active.");
        } catch (Exception e) { Log.Warning("[CinderForge] Necron needs inactive: " + e.GetBaseException().Message); }
    }
    public static void AfterShouldHaveNeed(object __instance, NeedDef __0, ref bool __result)
    {
        if (__0 == null) return;
        var pawn = pawnField.GetValue(__instance) as Pawn;
        if (__0.defName=="CF_ConsciousnessStability") {
            __result=NecronShell.Metal(pawn) && __result;
            return;
        }
        if (!__result) return;
        if (__0.defName=="Joy" && NecronShell.Metal(pawn)) { __result=false; return; }
        var name = __0.defName ?? "";
        var kind = __0.needClass?.Name ?? "";
        bool chemical = name.IndexOf("Chemical", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("DrugDesire", StringComparison.OrdinalIgnoreCase) >= 0
            || kind.IndexOf("Chemical", StringComparison.OrdinalIgnoreCase) >= 0
            || kind.IndexOf("DrugDesire", StringComparison.OrdinalIgnoreCase) >= 0;
        // Keep mood and non-vanilla needs; suppress known human environmental needs.
        bool environmental = new[] { "Indoors", "Outdoors", "RoomSize", "Beauty", "Comfort", "Food", "Rest" }.Contains(name)
            || kind == "Need_Indoors" || kind == "Need_Outdoors";
        if (!chemical && !environmental) return;
        if (pawn?.genes?.Xenotype?.defName == "CF_Necron") {
            __result = false;
            if (reported.Add(name)) Log.Message("[CinderForge] Necron need blocked: " + name + " / " + kind);
        }
    }
}
