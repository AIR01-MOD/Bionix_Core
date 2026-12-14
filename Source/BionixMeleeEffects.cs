using System;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;

namespace Bionix.Core;

[StaticConstructorOnStartup]
internal static class BionixMeleeEffects
{
    static BionixMeleeEffects()
    {
        try
        {
            var harmonyAssembly = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "0Harmony");
            var harmonyType = harmonyAssembly?.GetType("HarmonyLib.Harmony");
            var methodType = harmonyAssembly?.GetType("HarmonyLib.HarmonyMethod");
            var patch = harmonyType?.GetMethods().FirstOrDefault(m => m.Name == "Patch"
                && m.GetParameters().Length == 5);
            var original = typeof(VerbProperties).GetMethod("AdjustedArmorPenetration",
                new[] { typeof(Tool), typeof(Pawn), typeof(Thing), typeof(HediffComp_VerbGiver) });
            if (patch == null || original == null || methodType == null)
            {
                Log.Warning("BioniXe: melee penetration hook unavailable.");
                return;
            }
            object harmony = Activator.CreateInstance(harmonyType, "bionix.core.meleepenetration");
            object postfix = Activator.CreateInstance(methodType,
                typeof(BionixMeleeEffects).GetMethod(nameof(AfterArmorPenetration), BindingFlags.NonPublic | BindingFlags.Static));
            patch.Invoke(harmony, new[] { original, null, postfix, null, null });
        }
        catch (Exception ex)
        {
            Log.Warning("BioniXe: melee penetration hook failed: " + ex.Message);
        }
    }

    private static void AfterArmorPenetration(ref float __result, Pawn attacker)
    {
        if (attacker != null) __result *= BionixMath.MeleePenetrationMultiplier(attacker);
    }
}
