using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Verse;
using RimWorld;

namespace CinderForge;

public static class NecronIdentity
{
    static bool IsNecron(Pawn p) => p?.genes?.Xenotype?.defName == "CF_Necron";
    static readonly HashSet<string> blockedTraits = new(StringComparer.Ordinal) {
        "Undergrounder", "NightOwl", "QuickSleeper", "Ascetic", "DrugDesire", "Gourmand", "Glutton", "Beauty", "Nudist", "BodyPurist", "Transhumanist", "Wimp", "Asexual", "Gay", "Bisexual", "PsychicSensitivity", "Masochist", "Pyromaniac"
    };
    static FieldInfo agePawn;
    public static void Install(object harmony, Type hm, MethodInfo patch)
    {
        try {
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var type = typeof(Pawn_AgeTracker);
            agePawn = type.GetField("pawn", flags);
            var getter = type.GetProperty("AgeBiologicalTicks", flags)?.GetGetMethod(true);
            var setter = type.GetProperty("AgeBiologicalTicks", flags)?.GetSetMethod(true);
            var targets = type.GetMethods(flags).Where(m => m.Name == "AgeTickInterval" || m.Name == "AgeTick").Where(m => m.ReturnType == typeof(void)).ToArray();
            if (agePawn == null || getter == null || setter == null || targets.Length == 0) throw new InvalidOperationException("Age API unavailable");
            foreach (var target in targets) {
                var args = new object[patch.GetParameters().Length]; args[0] = target;
                args[1] = Activator.CreateInstance(hm, typeof(NecronIdentity).GetMethod(nameof(BeforeAge)));
                args[2] = Activator.CreateInstance(hm, typeof(NecronIdentity).GetMethod(nameof(AfterAge)));
                patch.Invoke(harmony, args);
            }
            Log.Message("[CinderForge] Necron age preservation active: " + string.Join(", ", targets.Select(m => m.Name)));
        } catch (Exception e) { Log.Warning("[CinderForge] Necron age preservation inactive: " + e.GetBaseException().Message); }
    }
    public static void BeforeAge(Pawn_AgeTracker __instance, out long __state)
    {
        __state = IsNecron(agePawn?.GetValue(__instance) as Pawn) ? __instance.AgeBiologicalTicks : -1;
    }
    public static void AfterAge(Pawn_AgeTracker __instance, long __state)
    {
        if (__state >= 0 && __instance.AgeBiologicalTicks != __state) typeof(Pawn_AgeTracker).GetProperty("AgeBiologicalTicks")?.SetValue(__instance, __state);
    }
    public static void Normalize(Pawn p)
    {
        if (!IsNecron(p) || p.story == null) return;
        var traits = p.story.traits.allTraits;
        for(int i=traits.Count-1;i>=0;i--)
            if(NecronProtocols.Suppressed(p) || blockedTraits.Contains(traits[i].def.defName)) p.story.traits.RemoveTrait(traits[i]);
        var childhood = DefDatabase<BackstoryDef>.GetNamedSilentFail("CF_NecronAwakening");
        var rank = NecronShell.Metal(p) ? NecronMind.Role(p) : NecronMind.Rank(p);
        var title = rank switch { 4 => "Cryptek", 3 => "Lord", 2 => "Guard", 1 => "Immortal", _ => "Warrior" };
        var adulthood = DefDatabase<BackstoryDef>.GetNamedSilentFail("CF_Dynasty"+title);
        if (childhood != null && (p.story.Childhood != childhood || p.story.Adulthood != adulthood)) {
            p.story.Childhood = childhood;
            if (adulthood != null) p.story.Adulthood = adulthood;
            typeof(Pawn).GetMethod("Notify_DisabledWorkTypesChanged", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(p, null);

        }
    }
}
public class NecronMaintenance : GameComponent
{
    public NecronMaintenance(Game game) { }
    public override void GameComponentTick()
    {
        if (Find.TickManager.TicksGame % 2500 != 0) return;
        foreach (var map in Find.Maps)
            foreach (var pawn in map.mapPawns.AllPawnsSpawned) {
                if (pawn.genes?.Xenotype?.defName != "CF_Necron" || pawn.Dead) continue;
                NecronIdentity.Normalize(pawn);
                NecronPhysiology.Maintain(pawn);
            }
    }
}
