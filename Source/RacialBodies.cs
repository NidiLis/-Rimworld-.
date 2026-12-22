using System;
using System.Linq;
using System.Reflection;
using Verse;
using UnityEngine;
namespace CinderForge;
[StaticConstructorOnStartup]
public static class RacialBodies
{
    static Graphic necron, ork, grot;
    public static void Install(object harmony, Type hm, MethodInfo patch)
    {
        try {
            var type = typeof(Pawn).Assembly.GetType("Verse.PawnRenderNode_Body", true);
            var target = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).FirstOrDefault(m => m.Name == "GraphicFor" && m.ReturnType == typeof(Graphic) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(Pawn));
            if (target == null) throw new InvalidOperationException("Body GraphicFor(Pawn) unavailable");
            necron = GraphicDatabase.Get<Graphic_Multi>("Cinder/Bodies/Necron", ShaderDatabase.Cutout, Vector2.one, Color.white);
            ork = GraphicDatabase.Get<Graphic_Multi>("Cinder/Bodies/Ork", ShaderDatabase.Cutout, Vector2.one, Color.white);
            grot = GraphicDatabase.Get<Graphic_Multi>("Cinder/Bodies/Grot", ShaderDatabase.Cutout, Vector2.one, Color.white);
            var args = new object[patch.GetParameters().Length]; args[0] = target;
            args[2] = Activator.CreateInstance(hm, typeof(RacialBodies).GetMethod(nameof(AfterGraphic)));
            patch.Invoke(harmony, args);
            Log.Message("[CinderForge] Experimental racial body graphics active.");
        } catch (Exception e) { Log.Warning("[CinderForge] Racial body graphics inactive: " + e.GetBaseException().Message); }
    }
    public static void AfterGraphic(Pawn __0, ref Graphic __result)
    {
        if (__result == null || __0 == null || (__0.Dead && !NecronShell.Metal(__0) && !Orkoid.Is(__0))) return;
        var graphic = __0.genes?.Xenotype?.defName switch { "CF_Necron" => necron, "CF_Ork" => ork, "CF_Grot" => grot, _ => null };
        if (graphic != null) __result = graphic;
    }
}
