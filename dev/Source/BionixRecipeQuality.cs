using System;
using System.Linq;
using System.Reflection;
using Verse;

namespace Bionix.Core;

/// <summary>Assigns crafted-slot quality while the recipe still knows its worker.</summary>
[StaticConstructorOnStartup]
internal static class BionixRecipeQuality
{
    static BionixRecipeQuality()
    {
        try
        {
            var harmonyAssembly = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "0Harmony");
            var harmonyType = harmonyAssembly?.GetType("HarmonyLib.Harmony");
            var harmonyMethodType = harmonyAssembly?.GetType("HarmonyLib.HarmonyMethod");
            var patch = harmonyType?.GetMethods().FirstOrDefault(m => m.Name == "Patch" && m.GetParameters().Length == 5);
            var original = typeof(GenRecipe).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "PostProcessProduct" && m.GetParameters().Length == 6);
            if (patch == null || original == null || harmonyMethodType == null)
            {
                Log.Warning("BioniXe: crafting quality hook unavailable; base slot chances remain active.");
                return;
            }
            object harmony = Activator.CreateInstance(harmonyType, "bionix.core.craftquality");
            object postfix = Activator.CreateInstance(harmonyMethodType,
                typeof(BionixRecipeQuality).GetMethod(nameof(AfterProduct), BindingFlags.NonPublic | BindingFlags.Static));
            patch.Invoke(harmony, new[] { original, null, postfix, null, null });
        }
        catch (Exception ex)
        {
            Log.Warning("BioniXe: crafting quality hook failed: " + ex.Message);
        }
    }

    private static void AfterProduct(Thing __result, Pawn worker)
    {
        if (__result?.def.GetModExtension<BionixPartExtension>() == null) return;
        if (__result.TryGetComp<CompBionixSlots>() is { } slots)
        {
            // The product may already have spawned and received the fallback roll.
            slots.Extra.QualityRolled = false;
            BionixMath.RollSlotQuality(slots, __result.def, worker);
        }
    }
}
