using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CinderForge;

internal static class GrotCombat
{
    static bool IsGrot(Pawn p) => p?.genes?.Xenotype?.defName == "CF_Grot" || p?.def?.defName == "CF_GrotRace";
    internal static void Install(Harmony h)
    {
        int count = 0;
        foreach (var m in typeof(Pawn).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            try {
                if (m.ReturnType == typeof(WorkTags) && (m.Name.Contains("DisabledWorkTags") || m.Name.Contains("CombinedDisabledWorkTags"))) {
                    h.Patch(m, postfix: new HarmonyMethod(typeof(GrotCombat), nameof(FilterTags))); count++;
                } else if (m.Name == "WorkTagIsDisabled" && m.ReturnType == typeof(bool) && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(WorkTags)) {
                    h.Patch(m, postfix: new HarmonyMethod(typeof(GrotCombat), nameof(FilterCheck))); count++;
                }
            } catch (Exception e) { Log.Warning("[CinderForge] Grot combat hook " + m.Name + ": " + e.GetBaseException().Message); }
        }
        Log.Message("[CinderForge] Grot combat hooks: " + count);
    }
    public static void FilterTags(Pawn __instance, ref WorkTags __result)
    {
        if (IsGrot(__instance)) __result &= ~WorkTags.Violent;
    }
    public static void FilterCheck(Pawn __instance, WorkTags __0, ref bool __result)
    {
        if (IsGrot(__instance) && __0 == WorkTags.Violent) __result = false;
    }
}
