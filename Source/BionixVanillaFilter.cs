using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Bionix.Core;

/// <summary>
/// Disables acquisition of official bionic and stronger parts when requested.
/// Defs remain registered so old saves and external references remain loadable.
/// </summary>
[StaticConstructorOnStartup]
internal static class BionixVanillaFilter
{
    static BionixVanillaFilter()
    {
        if (BionixSettings.Current?.ReplaceVanilla != true) return;
        var specialNames = DefDatabase<ThingDef>.AllDefsListForReading
            .Select(d => d.GetModExtension<BionixModuleExtension>()?.sourceHediff?.defName)
            .Where(n => n != null).ToHashSet();
        var vanilla = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => IsOfficialBionic(d, specialNames)).ToHashSet();
        var surgery = DefDatabase<RecipeDef>.AllDefsListForReading.Where(r => r.addsHediff != null
            && (vanilla.Any(v => v.defName == r.addsHediff.defName)
                || r.ingredients?.Any(i => i.filter?.AllowedThingDefs?.Any(vanilla.Contains) == true) == true)).ToHashSet();
        var production = DefDatabase<RecipeDef>.AllDefsListForReading.Where(r => r.products != null
            && r.products.Any(p => vanilla.Contains(p.thingDef))).ToHashSet();
        foreach (var recipe in surgery) recipe.appliedOnFixedBodyParts?.Clear();
        foreach (var recipe in production) recipe.recipeUsers?.Clear();
        foreach (var user in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            user.recipes?.RemoveAll(r => surgery.Contains(r) || production.Contains(r));
            user.AllRecipes?.RemoveAll(r => surgery.Contains(r) || production.Contains(r));
        }
        foreach (var item in vanilla)
        {
            item.recipeMaker = null;
            item.tradeTags?.Clear();
            item.thingSetMakerTags?.Clear();
        }
        Log.Message($"Bionix: filtered {vanilla.Count} official advanced implants and their recipes.");
    }

    private static bool IsOfficialBionic(ThingDef def, HashSet<string> specialNames)
    {
        if (def?.GetModExtension<BionixPartExtension>() != null || def?.GetModExtension<BionixModuleExtension>() != null)
            return false;
        string package = def?.modContentPack?.PackageId;
        if (package == null || !package.StartsWith("ludeon.rimworld", StringComparison.OrdinalIgnoreCase)) return false;
        if (def.techLevel < TechLevel.Spacer) return false; // keep industrial prosthetics
        return specialNames.Contains(def.defName) || def.thingCategories?.Any(c =>
            c.defName == "BodyPartsBionic" || c.defName == "BodyPartsArchotech") == true;
    }
}
