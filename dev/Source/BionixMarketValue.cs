using System;
using System.Linq;
using RimWorld;
using Verse;

namespace Bionix.Core;

/// <summary>Prices the crafted item and its installed modules without changing pawn or ingredient values.</summary>
public sealed class StatPart_BionixMarketValue : StatPart
{
    private const float ModuleBaseValue = 120f;

    public override void TransformValue(StatRequest req, ref float val)
    {
        if (req.Def is not ThingDef def) return;
        if (def.GetModExtension<BionixModuleExtension>() != null)
        {
            int level = (req.Thing as ThingWithComps)?.TryGetComp<CompBionixModuleLevel>()?.Level ?? 1;
            val = ModuleValue(def, level);
        }
        else if (def.GetModExtension<BionixPartExtension>() != null)
        {
            var slots = (req.Thing as ThingWithComps)?.TryGetComp<CompBionixSlots>();
            val = PartBaseValue(def) + InstalledModuleValue(slots);
        }
    }

    public override string ExplanationPart(StatRequest req)
    {
        if (req.Def is not ThingDef def) return null;
        if (def.GetModExtension<BionixModuleExtension>() != null)
        {
            int level = (req.Thing as ThingWithComps)?.TryGetComp<CompBionixModuleLevel>()?.Level ?? 1;
            return $"{"BionixMarketModuleBase".Translate()}: {ModuleBaseValue:0.##} $\n"
                + $"{"BionixMarketUpgrades".Translate()}: {UpgradeValue(def, level):0.##} $";
        }
        if (def.GetModExtension<BionixPartExtension>() == null) return null;
        var slots = (req.Thing as ThingWithComps)?.TryGetComp<CompBionixSlots>();
        return $"{"BionixMarketPartBase".Translate()}: {PartBaseValue(def):0.##} $\n"
            + $"{"BionixMarketModules".Translate()}: {InstalledModuleValue(slots):0.##} $";
    }

    private static float PartBaseValue(ThingDef def)
        => BionixMath.DefaultMaximumSlots(def) <= 3 ? 500f : 800f;

    private static float InstalledModuleValue(CompBionixSlots slots)
    {
        if (slots == null) return 0f;
        float total = 0f;
        for (int i = 1; i <= 10; i++)
        {
            ThingDef module = BionixMath.GetSlot(slots, i);
            if (module != null)
                total += ModuleValue(module, BionixMath.GetSlotLevel(slots, i));
        }
        return total;
    }

    private static float ModuleValue(ThingDef module, int level)
        => ModuleBaseValue + UpgradeValue(module, level);

    private static float UpgradeValue(ThingDef module, int level)
    {
        if (level <= 1) return 0f;
        int maximum = Math.Max(level, BionixMath.MaxLevel(module));
        float value = 0f;
        foreach (string resource in Building_BionixModuleWorkbench.UpgradeResources)
        {
            ThingDef ingredient = DefDatabase<ThingDef>.GetNamedSilentFail(resource);
            if (ingredient == null) continue;
            int count = Enumerable.Range(2, level - 1).Sum(mk => BionixRecipes.UpgradeCost(maximum, mk, resource));
            value += count * ingredient.BaseMarketValue;
        }
        return value;
    }
}
