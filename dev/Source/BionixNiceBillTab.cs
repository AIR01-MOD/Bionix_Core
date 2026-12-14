using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace Bionix.Core;

/// <summary>Optional bridge to Nice Bill Tab's own recipe stat cache.</summary>
[StaticConstructorOnStartup]
internal static class BionixNiceBillTab
{
    private static Type recordType;
    private static FieldInfo statsField;
    private static Texture2D statBadge;

    static BionixNiceBillTab()
    {
        if (!ModsConfig.IsActive("Andromeda.NiceBillTab")) return;
        try
        {
            var niceAssembly = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "NiceBillTab");
            var harmonyAssembly = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "0Harmony");
            var cacheType = niceAssembly?.GetType("NiceBillTab.StatCache");
            recordType = niceAssembly?.GetType("NiceBillTab.StatRecordText");
            statBadge = ContentFinder<Texture2D>.Get("Bionix/StatBadge", false);
            statsField = cacheType?.GetField("AllStats", BindingFlags.Public | BindingFlags.Instance);
            var original = cacheType?.GetMethod("CacheForInternal", BindingFlags.Public | BindingFlags.Static);
            var harmonyType = harmonyAssembly?.GetType("HarmonyLib.Harmony");
            var harmonyMethodType = harmonyAssembly?.GetType("HarmonyLib.HarmonyMethod");
            var patch = harmonyType?.GetMethods().FirstOrDefault(m => m.Name == "Patch" && m.GetParameters().Length == 5);
            if (recordType == null || statsField == null || original == null || patch == null || harmonyMethodType == null)
            {
                Log.Warning("Bionix: Nice Bill Tab integration unavailable for this version.");
                return;
            }
            object harmony = Activator.CreateInstance(harmonyType, "bionix.core.nicebilltab");
            object postfix = Activator.CreateInstance(harmonyMethodType,
                typeof(BionixNiceBillTab).GetMethod(nameof(AddBionixStats), BindingFlags.NonPublic | BindingFlags.Static));
            patch.Invoke(harmony, new[] { original, null, postfix, null, null });
        }
        catch (Exception ex)
        {
            Log.Warning("Bionix: Nice Bill Tab integration could not start: " + ex.Message);
        }
    }

    private static void AddBionixStats(ThingDef item, object __result)
    {
        if (item == null || __result == null) return;
        bool module = item.GetModExtension<BionixModuleExtension>() != null;
        bool part = item.GetModExtension<BionixPartExtension>() != null;
        if (!module && !part) return;
        try
        {
            if (statsField.GetValue(__result) is not IList stats) return;
            var entries = module ? BionixMath.ModuleStatEntries(item, 1)
                : BionixMath.PartStatEntries(item, new CompBionixSlots());
            foreach (var entry in entries) AddRow(stats, entry.LabelCap, entry.ValueString);
        }
        catch (Exception ex)
        {
            Log.Warning("Bionix: Nice Bill Tab stats unavailable for " + item.defName + ": " + ex.Message);
        }
    }

    private static void AddRow(IList stats, string label, string value)
    {
        // Nice Bill Tab's StatRecordText draws a flexible row; no dependency is
        // retained in Bionix's assembly when the optional mod is absent.
        object record = Activator.CreateInstance(recordType, label, float.NaN, value,
            (new Color(0.35f, 0.83f, 0.88f), statBadge), "", null);
        stats.Add(record);
    }
}
