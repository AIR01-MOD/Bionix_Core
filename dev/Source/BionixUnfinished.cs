using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace Bionix.Core;

/// <summary>Visible, saved work in progress that returns every input when cancelled.</summary>
public sealed class Thing_BionixUnfinished : UnfinishedThing
{
    public Thing Item;
    public Thing Module1;
    public Thing Module2;
    public Thing Module3;
    public Thing Module4;
    public Thing Module5;
    public List<Thing> ExtraModules = new List<Thing>();
    public Thing Workbench;
    public bool IsUpgrade;
    public int TargetLevel;

    private ThingDef ProductDef => Item?.def ?? Recipe?.ProducedThingDef;
    public override Graphic Graphic => !IsUpgrade && ProductDef?.GetModExtension<BionixPartExtension>() != null
        ? ProductDef.graphic : base.Graphic;
    public override string LabelNoCount => IsUpgrade || ProductDef?.GetModExtension<BionixModuleExtension>() != null
        ? "Unfinished BioniXe module" : "Unfinished BioniXe implant";

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref Item, "bionixItem");
        Scribe_References.Look(ref Module1, "bionixModule1");
        Scribe_References.Look(ref Module2, "bionixModule2");
        Scribe_References.Look(ref Module3, "bionixModule3");
        Scribe_References.Look(ref Module4, "bionixModule4");
        Scribe_References.Look(ref Module5, "bionixModule5");
        Scribe_Collections.Look(ref ExtraModules, "bionixExtraModules", LookMode.Reference);
        ExtraModules ??= new List<Thing>();
        Scribe_References.Look(ref Workbench, "bionixWorkbench");
        Scribe_Values.Look(ref IsUpgrade, "bionixIsUpgrade");
        Scribe_Values.Look(ref TargetLevel, "bionixTargetLevel");
    }

    public void Hold(Thing thing)
    {
        if (thing == null || ingredients.Contains(thing)) return;
        if (thing.Spawned) thing.DeSpawn();
        ingredients.Add(thing);
    }

    public void MoveOntoWorkbench()
    {
        if (!Spawned || Workbench?.Map == null || Position == Workbench.Position) return;
        var map = Workbench.Map;
        var cell = Workbench.Position;
        DeSpawn();
        GenSpawn.Spawn(this, cell, map);
    }

    public void Release(Thing thing)
    {
        if (thing == null || !ingredients.Contains(thing)) return;
        var map = Spawned ? Map : Workbench?.Map;
        var cell = Spawned ? Position : Workbench?.Position ?? IntVec3.Invalid;
        if (map == null || !cell.IsValid) return;
        if (GenPlace.TryPlaceThing(thing, cell, map, ThingPlaceMode.Near)) ingredients.Remove(thing);
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        if (mode == DestroyMode.Cancel)
        {
            foreach (var ingredient in new List<Thing>(ingredients)) Release(ingredient);
            if (ingredients.Count > 0) return;
            if (Workbench is Building_BionixWorkbench bench)
            {
                bench.PendingUnfinished = null;
                bench.ClearQueue();
            }
            if (Workbench is Building_BionixModuleWorkbench moduleBench)
                moduleBench.PendingUnfinished = null;
            base.Destroy(DestroyMode.Vanish);
            return;
        }
        base.Destroy(mode);
    }
}

internal static class BionixUnfinishedBillMigration
{
    // Bills saved before these recipes used unfinished things have the old
    // Bill_Production type. The vanilla recipe job casts them to this type.
    public static void Upgrade(BillStack stack)
    {
        if (stack == null) return;
        for (int i = 0; i < stack.Bills.Count; i++)
        {
            if (stack.Bills[i] is not Bill_Production oldBill || oldBill is Bill_ProductionWithUft
                || !oldBill.recipe.UsesUnfinishedThing) continue;
            var replacement = new Bill_ProductionWithUft(oldBill.recipe, oldBill.precept);
            for (System.Type type = typeof(Bill_Production); type != null && type != typeof(object); type = type.BaseType)
                foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public
                    | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    field.SetValue(replacement, field.GetValue(oldBill));
            replacement.billStack = stack;
            stack.Bills[i] = replacement;
        }
    }
}
