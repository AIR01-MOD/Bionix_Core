using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;

namespace Bionix.Core;

/// <summary>Updates BioniXe recipe ingredients and keeps existing bills in sync.</summary>
public static class BionixRecipes
{
    private static readonly FieldInfo SmallIngredientsCache = typeof(RecipeDef).GetField(
        "premultipliedSmallIngredients", BindingFlags.Instance | BindingFlags.NonPublic);

    public static void Refresh()
    {
        var settings = BionixSettings.Current;
        if (settings == null) return;
        foreach (var recipe in DefDatabase<RecipeDef>.AllDefsListForReading)
        {
            if (recipe.defName == "BionixMakeNichromeRefined")
            {
                Apply(recipe, new[] { ("BionixNichromeRaw", settings.RecipeRefinedRaw),
                    ("Silver", settings.RecipeRefinedSilver) });
                continue;
            }
            if (!recipe.defName.StartsWith("BionixMake", StringComparison.Ordinal)) continue;
            ThingDef product = recipe.products?.FirstOrDefault()?.thingDef;
            if (product?.GetModExtension<BionixPartExtension>() != null)
            {
                // The three-slot frame uses two advanced components; larger frames use three.
                // Keep this cost independent of the vanilla-bionic replacement toggle.
                bool small = BionixMath.DefaultMaximumSlots(product) == 3;
                int divisor = small ? Math.Max(1, settings.RecipeSmallPartDivisor) : 1;
                Apply(recipe, new[]
                {
                    ("ComponentSpacer", small ? 2 : 3),
                    ("Plasteel", Divide(settings.RecipeBionixPlasteel, divisor)),
                    ("BionixNichromeRefined", Divide(settings.RecipeBionixRefined, divisor))
                }, product);
            }
            else if (product?.GetModExtension<BionixModuleExtension>() != null)
                Apply(recipe, new[] { ("BionixNichromeRefined", settings.RecipeModuleRefined),
                    ("Steel", settings.RecipeModuleSteel) }, product);
        }
        if (Find.Maps == null) return;
        foreach (var map in Find.Maps)
            foreach (var table in map.listerThings.AllThings.OfType<Building_BionixWorkbench>())
                AllowBillIngredients(table.BillStack);
        foreach (var map in Find.Maps)
            foreach (var table in map.listerThings.AllThings.OfType<Building_BionixModuleWorkbench>())
                AllowBillIngredients(table.BillStack);
    }

    private static int Divide(int value, int divisor)
        => value <= 0 ? 0 : (int)Math.Ceiling(value / (double)divisor);

    private static void Apply(RecipeDef recipe, IEnumerable<(string name, int count)> costs, ThingDef product = null)
    {
        var resolved = costs.Where(cost => cost.count > 0)
            .Select(cost => (def: DefDatabase<ThingDef>.GetNamedSilentFail(cost.name), cost.count))
            .Where(cost => cost.def != null).ToList();
        recipe.ingredients = new List<IngredientCount>();
        recipe.fixedIngredientFilter = new ThingFilter();
        foreach (var (def, count) in resolved)
        {
            var ingredient = new IngredientCount();
            ingredient.filter.SetAllow(def, true);
            recipe.fixedIngredientFilter.SetAllow(def, true);
            ingredient.SetBaseCount(count);
            ingredient.ResolveReferences();
            recipe.ingredients.Add(ingredient);
        }
        recipe.fixedIngredientFilter.ResolveReferences();
        recipe.defaultIngredientFilter = new ThingFilter();
        recipe.defaultIngredientFilter.CopyAllowancesFrom(recipe.fixedIngredientFilter);
        SmallIngredientsCache?.SetValue(recipe, null);
        if (product != null)
            product.costList = resolved.Select(cost => new ThingDefCountClass(cost.def, cost.count)).ToList();
    }

    public static void AllowBillIngredients(BillStack stack)
    {
        if (stack?.Bills == null) return;
        foreach (var bill in stack.Bills)
        {
            if (bill?.recipe?.defName?.StartsWith("BionixMake", StringComparison.Ordinal) != true
                || bill.ingredientFilter == null) continue;
            foreach (ThingDef ingredient in bill.recipe.fixedIngredientFilter.AllowedThingDefs)
                bill.ingredientFilter.SetAllow(ingredient, true);
        }
    }

    public static int UpgradeCost(int maximum, int mk, string resource, BionixSettings settings = null)
    {
        settings ??= BionixSettings.Current ?? new BionixSettings();
        if (mk < 2 || mk > maximum) return 0;
        int upgrades = maximum - 1;
        int firstPercent = Math.Clamp(settings.UpgradeFirstSetPercent, 0, 100);
        int secondPercent = Math.Clamp(settings.UpgradeSecondSetPercent, 0, 100 - firstPercent);
        int first = firstPercent == 0 ? 0 : Math.Max(1, (int)Math.Floor(upgrades * firstPercent / 100f));
        int second = (int)Math.Ceiling(upgrades * secondPercent / 100f);
        // A short Mk.3 progression cannot fit all three material sets; keep
        // the first and final sets, while still allowing a configured 0% set.
        int reserveFinal = upgrades >= 2 && firstPercent + secondPercent < 100 ? 1 : 0;
        second = Math.Min(second, Math.Max(0, upgrades - first - reserveFinal));
        second = Math.Max(0, second);
        int ordinal = mk - 1;
        if (resource == "BionixNichromeRefined") return (mk + Math.Max(1, settings.UpgradeRefinedEveryMk) - 1)
            / Math.Max(1, settings.UpgradeRefinedEveryMk);
        if (ordinal <= first)
            return resource == "Steel" ? ordinal * settings.UpgradeSteelStep : 0;
        if (ordinal <= first + second)
        {
            int step = ordinal - first;
            if (resource == "ComponentSpacer") return step * settings.UpgradeAdvancedStep;
            if (resource == "Plasteel") return step == 1 ? settings.UpgradePlasteelFirst
                : (step - 1) * settings.UpgradePlasteelStep;
            return 0;
        }
        int finalStep = ordinal - first - second;
        if (resource == "BionixArchotechModulePart") return settings.UpgradeArchotechParts;
        return resource == "Gold" ? finalStep * settings.UpgradeGoldStep : 0;
    }
}
