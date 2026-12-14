using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;

namespace Bionix.Core;

/// <summary>Stable definitions keep custom modules and their Mk levels safe in saved games.</summary>
public static class BionixCustomModules
{
    public const int Limit = 32;
    private static readonly FieldInfo RecipeCache = typeof(ThingDef).GetField("allRecipesCached", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo LabelCache = typeof(Def).GetField("cachedLabelCap", BindingFlags.Instance | BindingFlags.NonPublic);

    public static bool IsCustom(ThingDef def) => def?.defName?.StartsWith("BionixCustomModule", StringComparison.Ordinal) == true;
    public static bool IsActive(ThingDef def) => !IsCustom(def) || BionixSettings.Current?.CustomModuleNames.ContainsKey(def.defName) == true;

    public static ThingDef Create()
    {
        var settings = BionixSettings.Current;
        if (settings == null) return null;
        for (int i = 1; i <= Limit; i++)
        {
            string name = $"BionixCustomModule{i:00}";
            if (settings.CustomModuleNames.ContainsKey(name)) continue;
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(name);
            if (def == null) return null;
            settings.CustomModuleNames[name] = $"Custom module {i}";
            settings.ModuleAllowedParts[name] = "BionixArm,BionixHand";
            Refresh();
            return def;
        }
        return null;
    }

    public static void Refresh()
    {
        var settings = BionixSettings.Current;
        var bench = DefDatabase<ThingDef>.GetNamedSilentFail("BionixModuleWorkbench");
        if (settings == null || bench == null) return;
        bench.recipes ??= new List<RecipeDef>();
        for (int i = 1; i <= Limit; i++)
        {
            string name = $"BionixCustomModule{i:00}";
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(name);
            RecipeDef recipe = DefDatabase<RecipeDef>.GetNamedSilentFail($"BionixMakeCustomModule{i:00}");
            if (def == null || recipe == null) continue;
            bool active = settings.CustomModuleNames.TryGetValue(name, out string label);
            if (active)
            {
                def.label = string.IsNullOrWhiteSpace(label) ? $"Custom module {i}" : label.Trim();
                recipe.label = "make " + def.label;
                LabelCache?.SetValue(def, null);
                LabelCache?.SetValue(recipe, null);
                if (!bench.recipes.Contains(recipe)) bench.recipes.Add(recipe);
                // ThingDef.AllRecipes concatenates bench.recipes and recipe.recipeUsers.
                // Registering both lists shows the same bill twice.
                recipe.recipeUsers?.RemoveAll(user => user == bench);
            }
            else
            {
                bench.recipes.Remove(recipe);
                recipe.recipeUsers?.Remove(bench);
            }
        }
        RecipeCache?.SetValue(bench, null);
    }
}
