using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Verse;

namespace Bionix.Core;

public sealed class BionixAlienOriginExtension : DefModExtension
{
    public string variant;
    public List<string> sourceItems = new List<string>();
}

public static class BionixAlienOrigins
{
    private static readonly FieldInfo RecipeCache = typeof(ThingDef).GetField("allRecipesCached", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly Dictionary<string, string> GeneratedVariants = new Dictionary<string, string>();

    public static void BeginGeneration() => GeneratedVariants.Clear();
    public static void Register(string name, string variant) => GeneratedVariants[name] = variant;

    public static bool IsActive(ThingDef def)
    {
        if (def == null) return false;
        string variant = GeneratedVariants.TryGetValue(def.defName, out string registered)
            ? registered : def.GetModExtension<BionixAlienOriginExtension>()?.variant;
        if (variant == null || variant == "both") return true;
        bool unified = BionixSettings.Current?.UnifyAlienParts ?? true;
        if (variant == "unified") return unified;
        if (variant == "individual") return !unified;
        return true;
    }

    public static IEnumerable<string> SourceMods(ThingDef def)
    {
        var origin = def?.GetModExtension<BionixAlienOriginExtension>();
        return origin?.sourceItems?.Select(name => DefDatabase<ThingDef>.GetNamedSilentFail(name)?.modContentPack?.Name)
            .Where(name => !string.IsNullOrEmpty(name)).Distinct().OrderBy(name => name)
            ?? Enumerable.Empty<string>();
    }

    public static void Refresh()
    {
        var bench = DefDatabase<ThingDef>.GetNamedSilentFail("BionixWorkbench");
        if (bench == null) return;
        bench.recipes ??= new List<RecipeDef>();
        foreach (var recipe in DefDatabase<RecipeDef>.AllDefsListForReading.Where(r =>
            r.defName.StartsWith("BionixMakeAlien", StringComparison.Ordinal)))
        {
            var item = recipe.products?.FirstOrDefault()?.thingDef;
            bench.recipes.RemoveAll(r => r == recipe);
            recipe.recipeUsers?.RemoveAll(user => user == bench);
            if (IsActive(item)) bench.recipes.Add(recipe);
        }
        RecipeCache?.SetValue(bench, null);
        int defined = DefDatabase<ThingDef>.AllDefsListForReading.Count(d => d.GetModExtension<BionixAlienOriginExtension>() != null);
        Log.Message($"BioniXe HAR: {defined} alien BioniXe defs loaded, {DefDatabase<ThingDef>.AllDefsListForReading.Count(d => d.GetModExtension<BionixAlienOriginExtension>() != null && IsActive(d))} active (unified={BionixSettings.Current?.UnifyAlienParts ?? true}).");
    }
}
