using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Verse;

namespace CinderForge;

public static class NecronPhysiology
{
    // Explicit allowlist of biological conditions to suppress; injuries and implants remain intact.
    static readonly HashSet<string> Biological = new(StringComparer.Ordinal) {
        "VacuumExposure", "VacuumBurn", "ToxicBuildup", "Infection", "Immunodeficiency", "Flu", "Plague", "Malaria", "SleepingSickness", "GutWorms", "MuscleParasites",
        "FibrousMechanites", "SensoryMechanites", "WoundInfection", "FoodPoisoning",
        "Asthma", "HeartArteryBlockage", "BadBack", "Frail", "Cataract", "Dementia",
        "Alzheimers", "Carcinoma", "HeartAttack", "BloodLoss", "Hypoxia", "Malnutrition", "PregnantHuman", "Pregnant", "Pregnancy", "PregnancyHuman", "Labor", "LaborPushing", "PostpartumExhaustion"
    };
    static FieldInfo pawnField;
    static int repairReports;
    static bool IsNecron(Pawn p) => p?.genes?.Xenotype?.defName == "CF_Necron";
    static void Hook(object harmony, Type hm, MethodInfo patch, MethodInfo target, string callback, bool prefix)
    {
        var args = new object[patch.GetParameters().Length];
        args[0] = target;
        args[prefix ? 1 : 2] = Activator.CreateInstance(hm, typeof(NecronPhysiology).GetMethod(callback));
        patch.Invoke(harmony, args);
    }
    public static void Install(object harmony, Type hm, MethodInfo patch)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        try {
            var tracker = typeof(Pawn_HealthTracker);
            pawnField = tracker.GetField("pawn", flags);
            var targets = tracker.GetMethods(flags).Where(m => m.Name == "AddHediff" && m.ReturnType == typeof(void) && m.GetParameters().Length > 0 && typeof(Hediff).IsAssignableFrom(m.GetParameters()[0].ParameterType)).ToArray();
            if (pawnField == null || targets.Length == 0) throw new InvalidOperationException("Health API unavailable");
            foreach (var target in targets) Hook(harmony, hm, patch, target, nameof(BeforeAddHediff), true);
            Log.Message("[CinderForge] Necron biological condition filter active.");
        } catch (Exception e) { Log.Warning("[CinderForge] Necron condition filter inactive: " + e.GetBaseException().Message); }
        try {
            var target = typeof(HediffSet).GetProperty("BleedRateTotal", flags)?.GetGetMethod(true);
            if (target == null || target.ReturnType != typeof(float)) throw new InvalidOperationException("Bleeding API unavailable");
            Hook(harmony, hm, patch, target, nameof(AfterBleedRate), false);
            Log.Message("[CinderForge] Necron bleeding filter active.");
        } catch (Exception e) { Log.Warning("[CinderForge] Necron bleeding filter inactive: " + e.GetBaseException().Message); }
        try {
            var target = typeof(HediffSet).GetProperty("PainTotal", flags)?.GetGetMethod(true);
            if (target == null || target.ReturnType != typeof(float)) throw new InvalidOperationException("Pain API unavailable");
            Hook(harmony, hm, patch, target, nameof(AfterBleedRate), false);
            Log.Message("[CinderForge] Necron pain filter active.");
        } catch (Exception e) { Log.Warning("[CinderForge] Necron pain filter inactive: " + e.GetBaseException().Message); }
        try {
            var utility = typeof(Pawn).Assembly.GetType("RimWorld.PregnancyUtility");
            var targets = utility?.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Where(m => new[] { "PregnancyChanceForPawn", "PregnancyChanceImplantEmbryo", "PregnancyChanceForPartnersWithoutPregnancyApproach", "PregnancyChanceForPartners", "PregnancyChanceForWoman" }.Contains(m.Name) && m.ReturnType == typeof(float) && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(Pawn)).ToArray();
            if (targets == null || targets.Length == 0) {
                var candidates = utility?.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .Where(m => m.Name.IndexOf("fertil", StringComparison.OrdinalIgnoreCase) >= 0 || m.Name.IndexOf("chance", StringComparison.OrdinalIgnoreCase) >= 0)
                    .Select(m => m.ToString()) ?? Enumerable.Empty<string>();
                Log.Message("[CinderForge] Fertility API candidates: " + string.Join("; ", candidates));
                throw new InvalidOperationException("Fertility API unavailable; pregnancy condition filter remains active");
            }
            foreach (var target in targets) Hook(harmony, hm, patch, target, nameof(AfterFertility), false);
            Log.Message("[CinderForge] Necron fertility filter active: " + string.Join(", ", targets.Select(m => m.Name)));
        } catch (Exception e) { Log.Warning("[CinderForge] Necron fertility filter inactive: " + e.GetBaseException().Message); }
    }
    static bool IsBlocked(string name) => Biological.Contains(name) || name.EndsWith("Addiction", StringComparison.Ordinal) || name.EndsWith("Tolerance", StringComparison.Ordinal) || name.EndsWith("Withdrawal", StringComparison.Ordinal) || name.EndsWith("Dependency", StringComparison.Ordinal) || name.StartsWith("Pregnant", StringComparison.Ordinal) || name.StartsWith("Pregnancy", StringComparison.Ordinal);
    public static void AfterFertility(object[] __args, ref float __result)
    {
        if (__args.OfType<Pawn>().Any(IsNecron)) __result = 0f;
    }
    public static void Maintain(Pawn pawn)
    {
        if (!IsNecron(pawn) || pawn.health == null) return;

        foreach (var h in pawn.health.hediffSet.hediffs.Where(h => IsBlocked(h.def.defName)).ToArray())
            pawn.health.RemoveHediff(h);
        // Small, non-permanent injuries only; no limb regrowth or scar removal.

        var injury = pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>()
            .FirstOrDefault(h => !h.IsPermanent() && h.Severity > 0f && h.Severity < 5f);
        if (injury != null) {
            float before = injury.Severity;
            injury.Heal(0.30f * NecronProtocols.Repair(pawn));
            if (repairReports++ < 12) { Log.Message("[CinderForge] Necrodermis repair: " + before + " -> " + injury.Severity); }
        }
    }
    public static bool BeforeAddHediff(object __instance, Hediff __0)
        => !IsNecron(pawnField.GetValue(__instance) as Pawn) || __0?.def == null || !IsBlocked(__0.def.defName);
    public static void AfterBleedRate(HediffSet __instance, ref float __result)
    {
        if (IsNecron(__instance.pawn)) __result = 0f;
    }
}
