using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Bionix.Core;

/// <summary>Limits a surgery bill to the exact implant or module chosen in the planner.</summary>
public sealed class Bill_BionixMedical : Bill_Medical
{
    public Thing ChosenIngredient;
    public Thing Module1;
    public Thing Module2;
    public Thing Module3;
    public Thing Module4;
    public Thing Module5;
    public List<Thing> ExtraModules = new List<Thing>();
    public int ExtraChangeMask;
    public bool ChangeSlot1;
    public bool ChangeSlot2;
    public bool ChangeSlot3;
    public bool ChangeSlot4;
    public bool ChangeSlot5;
    public int UnlockTo;
    public int UnlockMask;
    public Thing Module(int index) => index switch
    { 1 => Module1, 2 => Module2, 3 => Module3, 4 => Module4, 5 => Module5, _ => index <= 10 && ExtraModules.Count > index - 6 ? ExtraModules[index - 6] : null };
    public bool Changed(int index) => index switch
    { 1 => ChangeSlot1, 2 => ChangeSlot2, 3 => ChangeSlot3, 4 => ChangeSlot4, 5 => ChangeSlot5, _ => (ExtraChangeMask & BionixMath.SlotBit(index)) != 0 };

    public Bill_BionixMedical() { }
    public Bill_BionixMedical(RecipeDef recipe, Thing chosen) : base(recipe, null) => ChosenIngredient = chosen;
    public Bill_BionixMedical(RecipeDef recipe, Thing chosen, bool change1, Thing module1, bool change2, Thing module2,
        bool change3 = false, Thing module3 = null, bool change4 = false, Thing module4 = null,
        bool change5 = false, Thing module5 = null, int unlockMask = 0, List<Thing> extraModules = null, int extraChangeMask = 0)
        : this(recipe, change1, module1, change2, module2, change3, module3, change4, module4,
            change5, module5, unlockMask, extraModules, extraChangeMask) => ChosenIngredient = chosen;
    public Bill_BionixMedical(RecipeDef recipe, bool change1, Thing module1, bool change2, Thing module2,
        bool change3 = false, Thing module3 = null, bool change4 = false, Thing module4 = null,
        bool change5 = false, Thing module5 = null, int unlockMask = 0, List<Thing> extraModules = null, int extraChangeMask = 0)
        : base(recipe, new[] { module1, module2, module3, module4, module5 }.Concat(extraModules ?? new List<Thing>()).Where(t => t != null).ToList())
    {
        ChangeSlot1 = change1;
        ChangeSlot2 = change2;
        Module1 = module1;
        Module2 = module2;
        ChangeSlot3 = change3; Module3 = module3;
        ChangeSlot4 = change4; Module4 = module4;
        ChangeSlot5 = change5; Module5 = module5;
        UnlockMask = unlockMask;
        ExtraModules = extraModules ?? new List<Thing>(); ExtraChangeMask = extraChangeMask;
    }

    public override bool IsFixedOrAllowedIngredient(Thing thing)
    {
        if (thing.def.GetModExtension<BionixModuleExtension>() != null)
            return Enumerable.Range(1, 10).Any(i => Module(i) == thing);
        if (ChosenIngredient != null && thing.def.GetModExtension<BionixPartExtension>() != null)
            return thing == ChosenIngredient && base.IsFixedOrAllowedIngredient(thing);
        return base.IsFixedOrAllowedIngredient(thing);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref ChosenIngredient, "bionixChosenIngredient");
        Scribe_References.Look(ref Module1, "bionixModule1");
        Scribe_References.Look(ref Module2, "bionixModule2");
        Scribe_References.Look(ref Module3, "bionixModule3");
        Scribe_References.Look(ref Module4, "bionixModule4");
        Scribe_References.Look(ref Module5, "bionixModule5");
        Scribe_Collections.Look(ref ExtraModules, "bionixExtraModules", LookMode.Reference);
        Scribe_Values.Look(ref ExtraChangeMask, "bionixExtraChangeMask");
        ExtraModules ??= new List<Thing>();
        Scribe_Values.Look(ref ChangeSlot1, "bionixChangeSlot1");
        Scribe_Values.Look(ref ChangeSlot2, "bionixChangeSlot2");
        Scribe_Values.Look(ref ChangeSlot3, "bionixChangeSlot3");
        Scribe_Values.Look(ref ChangeSlot4, "bionixChangeSlot4");
        Scribe_Values.Look(ref ChangeSlot5, "bionixChangeSlot5");
        Scribe_Values.Look(ref UnlockTo, "bionixUnlockTo");
        Scribe_Values.Look(ref UnlockMask, "bionixUnlockMask");
        if (Scribe.mode == LoadSaveMode.PostLoadInit && UnlockMask == 0 && UnlockTo > 0)
            UnlockMask = BionixMath.SlotBit(UnlockTo);
    }
}

/// <summary>One medical bill applies both planned slot changes atomically.</summary>
public sealed class Recipe_ConfigureBionix : Recipe_Surgery
{
    public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        => BionixMath.Installed(pawn).Select(h => h.Part).Where(p => p != null);

    public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
    {
        var hediff = BionixMath.Installed(pawn).FirstOrDefault(h => h.Part == part);
        if (bill is not Bill_BionixMedical plan || hediff is not IBionixSlots slots
            || Enumerable.Range(1, 10).Any(i => !BionixMath.CanInstall(hediff?.def, plan.Module(i)?.def))
            || BionixMath.HasDuplicateUniqueModule(hediff.def,
                Enumerable.Range(1, BionixMath.MaximumSlots(hediff.def))
                    .Select(i => plan.Changed(i) ? plan.Module(i)?.def : BionixMath.GetSlot(slots, i)))
            || Enumerable.Range(1, 10).Any(i => (plan.UnlockMask & BionixMath.SlotBit(i)) != 0
                && (i > BionixMath.MaximumSlots(hediff.def)
                    || BionixMath.IsSlotUnlocked(hediff.def, slots, i)))
            || (billDoer != null && CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)))
        { BionixSurgeryUtil.Refund(ingredients, billDoer ?? pawn, bill); return; }
        var location = billDoer ?? pawn;
        foreach (int i in Enumerable.Range(1, 10).Where(i => (plan.UnlockMask & BionixMath.SlotBit(i)) != 0))
            BionixMath.UnlockSlot(hediff.def, slots, i);
        for (int i = 1; i <= 10; i++)
        {
            if (!plan.Changed(i)) continue;
            BionixSurgeryUtil.ReturnModule(BionixMath.GetSlot(slots, i), location, BionixMath.GetSlotLevel(slots, i));
            BionixMath.SetSlot(slots, i, plan.Module(i)?.def);
            BionixMath.SetSlotLevel(slots, i, plan.Module(i)?.TryGetComp<CompBionixModuleLevel>()?.Level ?? 1);
        }
        BionixMath.NotifyChanged(pawn);
    }
}

/// <summary>Copies installed modules from the consumed item after a successful surgery.</summary>
public sealed class Recipe_InstallBionixLimb : Recipe_InstallArtificialBodyPart
{
    public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
    {
        var source = ingredients.FirstOrDefault(t => t.def == recipe.addsHediff.GetModExtension<BionixPartExtension>()?.itemDef)?.TryGetComp<CompBionixSlots>();
        if (source == null) { BionixSurgeryUtil.Refund(ingredients, billDoer ?? pawn, bill); return; }
        var first = source.Slot1;
        var second = source.Slot2;
        int firstLevel = source.Slot1Level, secondLevel = source.Slot2Level;
        var extra = source.Extra.Copy();
        var existing = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == recipe.addsHediff && h.Part == part);
        base.ApplyOnPawn(pawn, part, billDoer, ingredients, bill);
        var installed = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == recipe.addsHediff && h.Part == part);
        if (installed != existing && installed is IBionixSlots target)
        {
            target.Slot1 = first;
            target.Slot2 = second;
            target.Slot1Level = firstLevel;
            target.Slot2Level = secondLevel;
            target.Extra = extra;
            BionixSurgeryUtil.ApplyPlannedSlots(target, bill, billDoer ?? pawn);
            BionixMath.NotifyChanged(pawn);
        }
        else BionixSurgeryUtil.Refund(ingredients, billDoer ?? pawn, bill);
    }
}

public sealed class Recipe_InstallBionixCore : Recipe_InstallImplant
{
    public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
    {
        var source = ingredients.FirstOrDefault(t => t.def == recipe.addsHediff.GetModExtension<BionixPartExtension>()?.itemDef)?.TryGetComp<CompBionixSlots>();
        if (source == null) { BionixSurgeryUtil.Refund(ingredients, billDoer ?? pawn, bill); return; }
        var first = source.Slot1;
        var second = source.Slot2;
        int firstLevel = source.Slot1Level, secondLevel = source.Slot2Level;
        var extra = source.Extra.Copy();
        var existing = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == recipe.addsHediff && h.Part == part);
        base.ApplyOnPawn(pawn, part, billDoer, ingredients, bill);
        var installed = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == recipe.addsHediff && h.Part == part);
        if (installed != existing && installed is IBionixSlots target)
        {
            target.Slot1 = first;
            target.Slot2 = second;
            target.Slot1Level = firstLevel;
            target.Slot2Level = secondLevel;
            target.Extra = extra;
            BionixSurgeryUtil.ApplyPlannedSlots(target, bill, billDoer ?? pawn);
            BionixMath.NotifyChanged(pawn);
        }
        else BionixSurgeryUtil.Refund(ingredients, billDoer ?? pawn, bill);
    }
}

/// <summary>Medical operation with a selected module as its unique ingredient.</summary>
public sealed class Recipe_ChangeBionixSlot : Recipe_Surgery
{
    private int Slot => recipe.defName.EndsWith("1") ? 1 : 2;

    public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        => BionixMath.Installed(pawn).Select(h => h.Part).Where(p => p != null && pawn.health.hediffSet.GetNotMissingParts().Contains(p));

    public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
    {
        var module = ingredients.FirstOrDefault(t => t.def.GetModExtension<BionixModuleExtension>() != null);
        var hediff = BionixMath.Installed(pawn).FirstOrDefault(h => h.Part == part);
        if (module == null || hediff is not IBionixSlots slots || (billDoer != null && CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)))
        { BionixSurgeryUtil.Refund(ingredients, billDoer ?? pawn, bill); return; }
        BionixSurgeryUtil.ReturnModule(BionixMath.GetSlot(slots, Slot), billDoer ?? pawn, BionixMath.GetSlotLevel(slots, Slot));
        BionixMath.SetSlot(slots, Slot, module.def);
        BionixMath.SetSlotLevel(slots, Slot, module.TryGetComp<CompBionixModuleLevel>()?.Level ?? 1);
        BionixMath.NotifyChanged(pawn);
    }
}

public sealed class Recipe_ClearBionixSlot : Recipe_Surgery
{
    private int Slot => recipe.defName.EndsWith("1") ? 1 : 2;

    public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        => BionixMath.Installed(pawn).Where(h => BionixMath.GetSlot((IBionixSlots)h, Slot) != null).Select(h => h.Part);

    public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
    {
        var hediff = BionixMath.Installed(pawn).FirstOrDefault(h => h.Part == part);
        if (hediff is not IBionixSlots slots || (billDoer != null && CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)))
        { BionixSurgeryUtil.Refund(ingredients, billDoer ?? pawn, bill); return; }
        BionixSurgeryUtil.ReturnModule(BionixMath.GetSlot(slots, Slot), billDoer ?? pawn, BionixMath.GetSlotLevel(slots, Slot));
        BionixMath.SetSlot(slots, Slot, null);
        BionixMath.SetSlotLevel(slots, Slot, 1);
        BionixMath.NotifyChanged(pawn);
    }
}

public sealed class Recipe_RemoveBionix : Recipe_Surgery
{
    public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        => BionixMath.Installed(pawn).Select(h => h.Part).Where(p => p != null);

    public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
    {
        var hediff = BionixMath.Installed(pawn).FirstOrDefault(h => h.Part == part);
        if (hediff is not IBionixSlots slots || (billDoer != null && CheckSurgeryFail(billDoer, pawn, ingredients, part, bill)))
        { BionixSurgeryUtil.Refund(ingredients, billDoer ?? pawn, bill); return; }
        var itemDef = hediff.def.GetModExtension<BionixPartExtension>()?.itemDef;
        if (itemDef == null) { BionixSurgeryUtil.Refund(ingredients, billDoer ?? pawn, bill); return; }
        var item = ThingMaker.MakeThing(itemDef);
        var itemSlots = item.TryGetComp<CompBionixSlots>();
        if (itemSlots != null) BionixMath.CopySlots(slots, itemSlots);
        var surgeon = billDoer ?? pawn;
        if (surgeon.Map != null) GenPlace.TryPlaceThing(item, surgeon.Position, surgeon.Map, ThingPlaceMode.Near);
        if (hediff is Hediff_BionixCore) pawn.health.RemoveHediff(hediff);
        else pawn.TakeDamage(new DamageInfo(DamageDefOf.SurgicalCut, 99999f, 999f, -1f, null, part));
        BionixMath.NotifyChanged(pawn);
    }
}

internal static class BionixSurgeryUtil
{
    public static void ApplyPlannedSlots(IBionixSlots slots, Bill bill, Pawn location)
    {
        if (bill is not Bill_BionixMedical plan) return;
        for (int i = 1; i <= 10; i++)
        {
            if (!plan.Changed(i)) continue;
            ReturnModule(BionixMath.GetSlot(slots, i), location, BionixMath.GetSlotLevel(slots, i));
            BionixMath.SetSlot(slots, i, plan.Module(i)?.def);
            BionixMath.SetSlotLevel(slots, i, plan.Module(i)?.TryGetComp<CompBionixModuleLevel>()?.Level ?? 1);
        }
    }

    /// <summary>
    /// RimWorld consumes recipe ingredients before ApplyOnPawn. Recreate those
    /// consumed objects on failure, including the anesthetic consumed at work start.
    /// </summary>
    public static void Refund(List<Thing> ingredients, Pawn location, Bill bill)
    {
        if (location?.Map == null) return;
        foreach (var ingredient in ingredients)
        {
            if (ingredient == null || !ingredient.Destroyed) continue;
            var restored = ThingMaker.MakeThing(ingredient.def, ingredient.Stuff);
            restored.stackCount = Math.Max(1, ingredient.stackCount);
            if (ingredient.TryGetComp<CompBionixSlots>() is { } source && restored.TryGetComp<CompBionixSlots>() is { } target)
                BionixMath.CopySlots(source, target);
            if (ingredient.TryGetComp<CompBionixModuleLevel>() is { } sourceMk && restored.TryGetComp<CompBionixModuleLevel>() is { } targetMk)
                targetMk.Level = sourceMk.Level;
            if (ingredient.def.useHitPoints) restored.HitPoints = ingredient.HitPoints;
            GenPlace.TryPlaceThing(restored, location.Position, location.Map, ThingPlaceMode.Near);
        }
        if (bill is not Bill_Medical medical) return;
        foreach (var used in medical.consumedMedicine)
        {
            if (used.Value <= 0) continue;
            var restored = ThingMaker.MakeThing(used.Key);
            restored.stackCount = used.Value;
            GenPlace.TryPlaceThing(restored, location.Position, location.Map, ThingPlaceMode.Near);
        }
    }

    public static void ReturnModule(ThingDef module, Pawn location, int level = 1)
    {
        if (module != null && location.Map != null)
        {
            var item = ThingMaker.MakeThing(module);
            if (item.TryGetComp<CompBionixModuleLevel>() is { } mk) mk.Level = level;
            GenPlace.TryPlaceThing(item, location.Position, location.Map, ThingPlaceMode.Near);
        }
    }
}
