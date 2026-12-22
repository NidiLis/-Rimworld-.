using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Verse;
using UnityEngine;

namespace CinderForge;

public static class OrkoidRender
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static MemberInfo parent, nodePawn, tree, treePawn, parmsPawn;
    static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, MemberInfo[]> apparelMembers = new();
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> headgearDefs = new();
    static bool apparelFailed;
    static void FitHeadgear(object node, Pawn pawn, ref Vector3 scale)
    {
        if (apparelFailed || pawn == null) return;
        var id = pawn.genes?.Xenotype?.defName;
        if (id != "CF_Ork" && id != "CF_Grot" && id != "CF_Necron") return;
        try {
            var members = apparelMembers.GetOrAdd(node.GetType(), t => new[] { Member(t, "apparel", "Apparel") });
            if (!(Read(members[0], node) is Thing item)) return;
            var def = item.def;
            if (def == null) return;
            bool headgear = headgearDefs.GetOrAdd(def.defName, _ => {
                var props = Read(Member(def.GetType(), "apparel"), def);
                if (props == null) return false;
                var groups = Read(Member(props.GetType(), "bodyPartGroups"), props) as System.Collections.IEnumerable;
                if (groups == null) return false;
                foreach (var group in groups) if (group is Def d && (d.defName == "FullHead" || d.defName == "UpperHead" || d.defName == "Eyes" || d.defName == "Teeth")) return true;
                return false;
            });
            if (!headgear) {
                if (id=="CF_Necron" && def.defName=="CF_NecronSuit")
                    scale = new Vector3(scale.x * 1.18f,scale.y,scale.z);
                return;
            }
            float fit = id == "CF_Ork" ? 1.14f : id == "CF_Grot" ? 1.12f : 1.07f;
            scale = new Vector3(scale.x * fit, scale.y, scale.z * fit);
            lock (reported) if (reported.Add("headgear:" + id + ":" + def.defName)) Log.Message("[CinderForge] Headgear fit " + id + " " + def.defName + " x" + fit);
        } catch (Exception e) { apparelFailed = true; Log.Warning("[CinderForge] Headgear fit inactive: " + e.GetBaseException().Message); }
    }
    static int parmsIndex = -1;
    static readonly HashSet<string> reported = new();
    static bool failed;
    static MemberInfo Member(Type t, params string[] names)
    {
        if (t == null) return null;
        foreach (var n in names) {
            for (var b = t; b != null; b = b.BaseType) { var f = b.GetField(n, Flags | BindingFlags.DeclaredOnly); if (f != null) return f; }
            var p = t.GetProperty(n, Flags); if (p != null && p.GetIndexParameters().Length == 0) return p;
        }
        return null;
    }
    static Type ValueType(MemberInfo m) => m is FieldInfo f ? f.FieldType : (m as PropertyInfo)?.PropertyType;
    static object Read(MemberInfo m, object o) => o == null ? null : m is FieldInfo f ? f.GetValue(o) : (m as PropertyInfo)?.GetValue(o);
    static string Describe(Type t) => t == null ? "none" : string.Join(", ", t.GetMembers(Flags).Where(m => m is FieldInfo || m is PropertyInfo).Select(m => m.Name + ":" + ValueType(m)?.Name));
    public static void Install(object harmony, Type hm, MethodInfo patch)
    {
        try {
            var asm = typeof(Pawn).Assembly;
            var node = asm.GetType("Verse.PawnRenderNode", true);
            var worker = asm.GetType("Verse.PawnRenderNodeWorker", true);
            parent = Member(node, "parent", "Parent");
            nodePawn = Member(node, "pawn", "Pawn");
            tree = Member(node, "tree", "Tree", "renderTree", "RenderTree");
            treePawn = Member(ValueType(tree), "pawn", "Pawn");
            var target = worker.GetMethods(Flags).FirstOrDefault(m => m.Name == "ScaleFor" && m.ReturnType == typeof(Vector3) && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == node);
            if (target == null) throw new InvalidOperationException("ScaleFor signature unavailable");
            var ps = target.GetParameters();
            for (int i = 1; i < ps.Length; i++) {
                var t = ps[i].ParameterType; if (t.IsByRef) t = t.GetElementType();
                var member = Member(t, "pawn", "Pawn");
                if (ValueType(member) == typeof(Pawn)) { parmsPawn = member; parmsIndex = i; break; }
            }
            if (parent == null || (nodePawn == null && treePawn == null && parmsPawn == null)) throw new InvalidOperationException("No safe root/pawn access; see member diagnostics");
            var args = new object[patch.GetParameters().Length]; args[0] = target;
            args[2] = Activator.CreateInstance(hm, typeof(OrkoidRender).GetMethod(nameof(AfterScale)));
            patch.Invoke(harmony, args);
            Log.Message("[CinderForge] Experimental root render scale patch active.");
        } catch (Exception e) { Log.Warning("[CinderForge] Render scale inactive: " + e.GetBaseException().Message); }
    }
    public static void AfterScale(object __0, object[] __args, ref Vector3 __result)
    {
        if (failed || __0 == null) return;
        try {
            
            var pawn = Read(nodePawn, __0) as Pawn ?? Read(treePawn, Read(tree, __0)) as Pawn;
            if (pawn == null && parmsIndex >= 0 && __args != null && parmsIndex < __args.Length) pawn = Read(parmsPawn, __args[parmsIndex]) as Pawn;
            if (Read(parent, __0) != null) { FitHeadgear(__0, pawn, ref __result); return; }
            float factor = OrkoidSize.Factor(pawn);
            var id = pawn?.genes?.Xenotype?.defName;
            if (id != null && id.EndsWith("Primaris", StringComparison.Ordinal)) factor = 1.40f;
            else if (id == "CF_Gold") factor = 1.50f;
            else if (id == "CF_Ogryn") factor = 1.65f;
            else if (factor == 1.40f && id != "CF_Ork") factor = 1.30f;
            if (factor == 1f) return;
            __result = new Vector3(__result.x * factor, __result.y, __result.z * factor);
            lock (reported) if (reported.Add(pawn.genes.Xenotype.defName + ":" + factor)) Log.Message("[CinderForge] Root render scale applied: " + factor);
        } catch (Exception e) { failed = true; Log.Warning("[CinderForge] Render scale disabled after runtime error: " + e.GetBaseException().Message); }
    }
}
