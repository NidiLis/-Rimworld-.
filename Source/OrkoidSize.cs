using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Verse;

namespace CinderForge;

// Optional Harmony integration; no compile-time dependency on another mod.
[StaticConstructorOnStartup]
public static class OrkoidSize
{
    static OrkoidSize()
    {
        Log.Message("[CinderForge] BUILD 0.2.21d | " + typeof(OrkoidSize).Assembly.Location);
        try
        {
            var harmony = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("HarmonyLib.Harmony")).FirstOrDefault(t => t != null);
            if (harmony == null) { Log.Warning("[CinderForge] Orkoid size inactive: enable Harmony mod."); return; }
            var hm = harmony.Assembly.GetType("HarmonyLib.HarmonyMethod", true);
            var instance = Activator.CreateInstance(harmony, "rim.cinderforge.orkoidsize");
            var patch = harmony.GetMethods().First(m => m.Name == "Patch" && m.GetParameters().Length >= 3 && m.GetParameters()[2].Name == "postfix");
            var target = typeof(Pawn).GetProperty("BodySize")?.GetGetMethod();
            if (target == null || target.ReturnType != typeof(float)) { Log.Warning("[CinderForge] BodySize getter unavailable."); return; }
            var args = new object[patch.GetParameters().Length];
            args[0] = target;
            args[2] = Activator.CreateInstance(hm, typeof(OrkoidSize).GetMethod(nameof(AfterBodySize)));
            patch.Invoke(instance, args);
            Log.Message("[CinderForge] Orkoid BodySize patch active.");
            OrkoidRender.Install(instance, hm, patch);
            NecronNeeds.Install(instance, hm, patch);
            NecronPhysiology.Install(instance, hm, patch);
            NecronIdentity.Install(instance, hm, patch);
            NecronShell.Install(instance, hm, patch);
            RacialBodies.Install(instance, hm, patch);
            NecronDynasty.Install((HarmonyLib.Harmony)instance);
            NecronReanimation.Install((HarmonyLib.Harmony)instance);
            NecronMind.Install((HarmonyLib.Harmony)instance);
            GrotCombat.Install((HarmonyLib.Harmony)instance);
            Orkoid.Install((HarmonyLib.Harmony)instance);
        }
        catch (Exception e) { Log.Warning("[CinderForge] Orkoid size inactive: " + e.GetBaseException().Message); }
    }

    private static readonly HashSet<string> reported = new();

    public static float Factor(Pawn pawn)
    {
        var id = pawn?.genes?.Xenotype?.defName;
        if (id == null) return 1f;
        if (id.EndsWith("Primaris", StringComparison.Ordinal)) return 1.55f;
        return id switch {
            "CF_Grot" => 0.60f,
            "CF_Ork" => Orkoid.OrkSize(pawn),
            "CF_Marine" or "CF_Angels" or "CF_Wolves" or "CF_Fists" or "CF_Salamanders" or "CF_Raven" or "CF_Iron" or "CF_Scars" or "CF_First" or "CF_Grey" or "CF_Chaos" or "CF_Khorne" or "CF_Nurgle" or "CF_Tzeentch" or "CF_Slaanesh" or "CF_Rubric" or "CF_Word" or "CF_Night" or "CF_Warrior" or "CF_Alpha" => 1.40f,
            "CF_Gold" => 1.65f,
            "CF_Ogryn" => 1.80f,
            "CF_Tau" or "CF_TauEarth" or "CF_TauWater" or "CF_TauEthereal" => 0.95f,
            "CF_TauAir" => 1.20f,
            "CF_Eldar" or "CF_Dark" or "CF_Masque" or "CF_Exodite" or "CF_Ynnari" => 1.15f,
            "CF_Necron" => 1.25f,
            _ => 1f
        };
    }

    public static void AfterBodySize(Pawn __instance, ref float __result)
    {
        var id = __instance.genes?.Xenotype?.defName;
        float factor = Factor(__instance);
        if (factor == 1f) return;
        float original = __result;
        __result *= factor;
        lock (reported) if (reported.Add(id + ":" + __instance.kindDef?.defName + ":" + factor)) Log.Message($"[CinderForge] BodySize {id} ({__instance.kindDef?.defName}): {original:F3} -> {__result:F3} (x{factor:F2})");
    }
}
