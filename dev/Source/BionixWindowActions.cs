using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Bionix.Core;

/// <summary>Validates and applies assembly, surgery, and debug plans.</summary>
public sealed partial class Window_Bionix
{
    private void SetDebugModuleLevel(ThingDef def, Thing item, int level)
    {
        if (item?.TryGetComp<CompBionixModuleLevel>() is { } mk) mk.Level = level;
        else debugModuleLevels[def] = level;
        if (ActiveEdit.Changed && ActiveEdit.Def == def && ActiveEdit.Item == item) ActiveEdit.Level = level;
    }

    private void ClearSelectedSlot()
    {
        if (CurrentSlots == null) return;
        if (BionixMath.GetSlot(CurrentSlots, selectedSlot) == null) ActiveEdit.Reset();
        else
        {
            ActiveEdit.Changed = true;
            ActiveEdit.Def = null;
            ActiveEdit.Item = null;
            ActiveEdit.Level = 1;
        }
    }

    private void SelectModule(ThingDef def, Thing item)
    {
        Def part = (Def)selectedItem?.def ?? selectedPartDef ?? (Def)selectedImplant?.def;
        if (!BionixMath.IsSlotUnlocked(part, CurrentSlots, selectedSlot) && !PendingUnlock(selectedSlot))
        { RejectPlan(); return; }
        if (!BionixMath.CanInstall((Def)selectedItem?.def ?? selectedPartDef ?? (Def)selectedImplant?.def, def)) { RejectPlan(); return; }
        int level = item?.TryGetComp<CompBionixModuleLevel>()?.Level
            ?? (debugModuleLevels.TryGetValue(def, out int debugLevel) ? debugLevel : 1);
        if (CurrentSlots != null && BionixMath.GetSlot(CurrentSlots, selectedSlot) == def
            && BionixMath.GetSlotLevel(CurrentSlots, selectedSlot) == level)
        { ActiveEdit.Reset(); return; }
        if (item != null && Enumerable.Range(1, 10).Any(i => i != selectedSlot && Edit(i).Changed && Edit(i).Item == item))
        { Messages.Message("BionixModuleAlreadyUsed".Translate(), MessageTypeDefOf.RejectInput); return; }
        ActiveEdit.Changed = true;
        ActiveEdit.Def = def;
        ActiveEdit.Item = item;
        ActiveEdit.Level = level;
        if (BionixMath.HasDuplicateUniqueModule(part, PreviewConfiguration()))
        {
            ActiveEdit.Reset();
            Messages.Message("BionixModuleOnlyOne".Translate(), MessageTypeDefOf.RejectInput);
        }
    }

    private void ResetEdits() { foreach (int i in Enumerable.Range(1, 10)) Edit(i).Reset(); plannedUnlockMask = 0; selectedSlot = 1; statsScroll = Vector2.zero; }

    private bool ValidatePlan(bool allowDebugItems = false)
    {
        var slots = CurrentSlots;
        if (slots == null || !HasChanges) return false;
        Def part = (Def)selectedItem?.def ?? selectedPartDef ?? (Def)selectedImplant?.def;
        if (Enumerable.Range(BionixMath.MaximumSlots(part) + 1, 10 - BionixMath.MaximumSlots(part))
            .Any(PendingUnlock)) return false;
        for (int i = 1; i <= 10; i++)
        {
            var edit = Edit(i);
            if (!edit.Changed) continue;
            if ((!BionixMath.IsSlotUnlocked(part, slots, i) && !PendingUnlock(i))
                || !BionixMath.CanInstall(part, edit.Def)
                || (!DirectDebug && !allowDebugItems && edit.Def != null && edit.Item == null)
                || (edit.Item != null && !edit.Item.Spawned)) return false;
            if (edit.Item != null && Enumerable.Range(1, i - 1).Any(j => Edit(j).Changed && Edit(j).Item == edit.Item)) return false;
        }
        return !BionixMath.HasDuplicateUniqueModule(part, PreviewConfiguration());
    }

    private void PlanAssembly()
    {
        if (selectedItem?.Spawned != true || workbench.PendingItem != null || !ValidatePlan())
        { RejectPlan(); return; }
        workbench.Queue(selectedItem, firstEdit.Changed, firstEdit.Item, secondEdit.Changed, secondEdit.Item,
            thirdEdit.Changed, thirdEdit.Item, fourthEdit.Changed, fourthEdit.Item,
            fifthEdit.Changed, fifthEdit.Item, plannedUnlockMask, ExtraItems(), ExtraChangeMask());
        Queued();
    }

    private void PlanInstall()
    {
        if (selectedPawn == null || selectedItem?.Spawned != true) { RejectPlan(); return; }
        if (HasChanges && !ValidatePlan()) { RejectPlan(); return; }
        var item = selectedItem;
        string suffix = item.def.defName.Replace("Bionix", "");
        var recipe = DefDatabase<RecipeDef>.GetNamedSilentFail("BionixInstall" + suffix);
        if (recipe == null) return;
        var options = recipe.Worker.GetPartsToApplyOn(selectedPawn, recipe).Select(part =>
            new FloatMenuOption(part.Label, () =>
            {
                var bill = new Bill_BionixMedical(recipe, item, firstEdit.Changed, firstEdit.Item, secondEdit.Changed, secondEdit.Item,
                    thirdEdit.Changed, thirdEdit.Item, fourthEdit.Changed, fourthEdit.Item,
                    fifthEdit.Changed, fifthEdit.Item, plannedUnlockMask, ExtraItems(), ExtraChangeMask());
                QueueSurgery(bill, part);
            })).ToList();
        if (options.Count == 0) { Messages.Message("BionixNoPart".Translate(), MessageTypeDefOf.RejectInput); return; }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private PreviewSlots PreviewConfiguration()
    {
        var slots = CurrentSlots;
        var preview = new PreviewSlots
        {
            Slot1 = firstEdit.Changed ? firstEdit.Def : slots?.Slot1,
            Slot2 = secondEdit.Changed ? secondEdit.Def : slots?.Slot2,
            Slot1Level = firstEdit.Changed ? firstEdit.Level : slots?.Slot1Level ?? 1,
            Slot2Level = secondEdit.Changed ? secondEdit.Level : slots?.Slot2Level ?? 1,
            Extra = slots?.Extra.Copy() ?? new BionixSlotState()
        };
        for (int i = 3; i <= 10; i++)
            if (Edit(i).Changed) { BionixMath.SetSlot(preview, i, Edit(i).Def); BionixMath.SetSlotLevel(preview, i, Edit(i).Level); }
            else if (slots != null) { BionixMath.SetSlot(preview, i, BionixMath.GetSlot(slots, i)); BionixMath.SetSlotLevel(preview, i, BionixMath.GetSlotLevel(slots, i)); }
        if (plannedUnlockMask != 0) preview.Extra.UnlockedMask = BionixMath.UnlockedMask(
            (Def)selectedItem?.def ?? selectedPartDef ?? (Def)selectedImplant?.def, slots)
            | plannedUnlockMask;
        return preview;
    }

    private static void CopySlots(IBionixSlots source, IBionixSlots target)
    {
        BionixMath.CopySlots(source, target);
    }

    private void DirectCraft()
    {
        ThingDef def = selectedItem?.def ?? selectedPartDef;
        if (!DebugSettings.ShowDevGizmos || workbench?.Map == null || def == null) { RejectPlan(); return; }
        var preview = PreviewConfiguration();
        if (selectedItem == null) BionixMath.RollSlotQuality(preview, def);
        if (BionixMath.HasDuplicateUniqueModule(def, preview)
            || Enumerable.Range(1, 10).Any(i => !BionixMath.CanInstall(def, BionixMath.GetSlot(preview, i)))) { RejectPlan(); return; }
        var created = ThingMaker.MakeThing(def);
        if (created.TryGetComp<CompBionixSlots>() is { } slots) CopySlots(preview, slots);
        if (!GenPlace.TryPlaceThing(created, workbench.Position, workbench.Map, ThingPlaceMode.Near))
        { RejectPlan(); return; }
        Messages.Message("BionixDirectCraftDone".Translate(), MessageTypeDefOf.TaskCompletion);
        Close();
    }

    private void DirectInstall()
    {
        ThingDef def = selectedItem?.def ?? selectedPartDef;
        Pawn pawn = selectedPawn;
        if (!DebugSettings.ShowDevGizmos || pawn == null || def == null) { RejectPlan(); return; }
        var recipe = DefDatabase<RecipeDef>.GetNamedSilentFail("BionixInstall" + def.defName.Replace("Bionix", ""));
        if (recipe?.addsHediff == null) { RejectPlan(); return; }
        var preview = PreviewConfiguration();
        if (selectedItem == null) BionixMath.RollSlotQuality(preview, def);
        if (BionixMath.HasDuplicateUniqueModule(def, preview)
            || Enumerable.Range(1, 10).Any(i => !BionixMath.CanInstall(def, BionixMath.GetSlot(preview, i)))) { RejectPlan(); return; }
        var options = recipe.Worker.GetPartsToApplyOn(pawn, recipe).Select(part =>
            new FloatMenuOption(part.Label, () =>
            {
                if (pawn.health.hediffSet.hediffs.Any(h => h.def == recipe.addsHediff && h.Part == part))
                { RejectPlan(); return; }
                pawn.health.AddHediff(recipe.addsHediff, part);
                var installed = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == recipe.addsHediff && h.Part == part);
                if (installed is not IBionixSlots slots) { RejectPlan(); return; }
                CopySlots(preview, slots);
                BionixMath.NotifyChanged(pawn);
                Messages.Message("BionixDirectInstallDone".Translate(), MessageTypeDefOf.TaskCompletion);
                Close();
            })).ToList();
        if (options.Count == 0) { Messages.Message("BionixNoPart".Translate(), MessageTypeDefOf.RejectInput); return; }
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private void DebugFillPawn()
    {
        Pawn pawn = selectedPawn;
        if (!DebugSettings.ShowDevGizmos || operationTable == null || pawn?.Spawned != true) return;

        var candidates = DefDatabase<ThingDef>.AllDefsListForReading
            .Where(def => def.GetModExtension<BionixPartExtension>() != null && BionixAlienOrigins.IsActive(def))
            .Select(def => (item: def, recipe: DefDatabase<RecipeDef>.GetNamedSilentFail(
                "BionixInstall" + def.defName.Substring("Bionix".Length))))
            .Where(pair => pair.recipe?.addsHediff != null && pair.recipe.Worker != null)
            .Select(pair => (pair.item, pair.recipe,
                depth: pair.recipe.Worker.GetPartsToApplyOn(pawn, pair.recipe)
                    .Select(BodyPartDepth).DefaultIfEmpty(int.MaxValue).Min()))
            .OrderBy(pair => pair.depth).ThenBy(pair => pair.item.defName).ToList();

        int installedCount = 0;
        foreach (var candidate in candidates)
        {
            foreach (BodyPartRecord site in candidate.recipe.Worker.GetPartsToApplyOn(pawn, candidate.recipe).ToList())
            {
                if (BionixMath.Installed(pawn).Any(existing => existing.Part == site)) continue;
                pawn.health.AddHediff(candidate.recipe.addsHediff, site);
                if (BionixMath.Installed(pawn).Any(installed => installed.Part == site
                    && installed.def == candidate.recipe.addsHediff)) installedCount++;
            }
        }

        var hosts = BionixMath.Installed(pawn).OfType<IBionixSlots>()
            .SelectMany(slots => Enumerable.Range(1, BionixMath.MaximumSlots(((Hediff)slots).def))
                .Select(index => (hediff: (Hediff)slots, slots, index))).ToList();
        foreach (var host in hosts) BionixMath.UnlockSlot(host.hediff.def, host.slots, host.index);
        var modules = DefDatabase<ThingDef>.AllDefsListForReading
            .Where(def => def.GetModExtension<BionixModuleExtension>() != null && BionixCustomModules.IsActive(def)
                && BionixSettings.Current?.EnabledFor(def.defName) != false
                && hosts.Any(host => BionixMath.CanInstall(host.hediff.def, def)))
            .OrderBy(def => hosts.Count(host => BionixMath.CanInstall(host.hediff.def, def)))
            .ThenBy(def => def.defName).ToList();
        var usedModules = new HashSet<ThingDef>(hosts.Select(host => BionixMath.GetSlot(host.slots, host.index))
            .Where(module => module != null));
        foreach (ThingDef module in modules.Where(module => !usedModules.Contains(module)))
        {
            var available = hosts.FirstOrDefault(host => BionixMath.GetSlot(host.slots, host.index) == null
                && BionixMath.CanInstall(host.hediff.def, module));
            if (available.slots == null) continue;
            BionixMath.SetSlot(available.slots, available.index, module);
            BionixMath.SetSlotLevel(available.slots, available.index, BionixMath.MaxLevel(module));
            usedModules.Add(module);
        }
        foreach (var host in hosts.Where(host => BionixMath.GetSlot(host.slots, host.index) == null))
        {
            ThingDef module = modules.Where(def => BionixMath.CanInstall(host.hediff.def, def))
                .OrderBy(def => hosts.Count(other => BionixMath.GetSlot(other.slots, other.index) == def))
                .ThenBy(def => def.defName).FirstOrDefault();
            if (module == null) continue;
            BionixMath.SetSlot(host.slots, host.index, module);
            BionixMath.SetSlotLevel(host.slots, host.index, BionixMath.MaxLevel(module));
            usedModules.Add(module);
        }
        BionixMath.NotifyChanged(pawn);
        Messages.Message("BionixDebugFillPawnDone".Translate(installedCount,
            usedModules.Count(module => modules.Contains(module)), modules.Count), pawn,
            MessageTypeDefOf.TaskCompletion);
        selectedImplant = null;
        selectedItem = null;
        selectedPartDef = null;
        ResetEdits();
        showInstalled = true;
    }

    private static int BodyPartDepth(BodyPartRecord part)
    {
        int depth = 0;
        for (BodyPartRecord current = part?.parent; current != null; current = current.parent) depth++;
        return depth;
    }

    private void PlanRemove()
    {
        if (selectedImplant == null || selectedPawn == null) return;
        QueueSurgery(new Bill_BionixMedical(DefDatabase<RecipeDef>.GetNamed("BionixRemove"), (Thing)null), selectedImplant.Part);
    }

    private void DirectRemove()
    {
        if (!DebugSettings.ShowDevGizmos || selectedPawn?.Map == null || selectedImplant is not IBionixSlots slots)
        { RejectPlan(); return; }
        ThingDef itemDef = selectedImplant.def.GetModExtension<BionixPartExtension>()?.itemDef;
        if (itemDef == null) { RejectPlan(); return; }
        var item = ThingMaker.MakeThing(itemDef);
        if (item.TryGetComp<CompBionixSlots>() is { } itemSlots) CopySlots(slots, itemSlots);
        if (!GenPlace.TryPlaceThing(item, selectedPawn.Position, selectedPawn.Map, ThingPlaceMode.Near))
        { RejectPlan(); return; }
        selectedPawn.health.RemoveHediff(selectedImplant);
        BionixMath.NotifyChanged(selectedPawn);
        Messages.Message("BionixDirectRemoveDone".Translate(), MessageTypeDefOf.TaskCompletion);
        Close();
    }

    private void PlanModuleChange()
    {
        if (selectedImplant == null || selectedPawn == null || !ValidatePlan()) { RejectPlan(); return; }
        var recipe = DefDatabase<RecipeDef>.GetNamed(plannedUnlockMask != 0
            ? "BionixUnlockSlots" + PendingUnlockCount : "BionixConfigureSlots");
        var bill = new Bill_BionixMedical(recipe, firstEdit.Changed, firstEdit.Item, secondEdit.Changed, secondEdit.Item,
            thirdEdit.Changed, thirdEdit.Item, fourthEdit.Changed, fourthEdit.Item,
            fifthEdit.Changed, fifthEdit.Item, plannedUnlockMask, ExtraItems(), ExtraChangeMask());
        QueueSurgery(bill, selectedImplant.Part);
    }

    private void QueueSurgery(Bill_BionixMedical bill, BodyPartRecord part)
    {
        selectedPawn.BillStack.AddBill(bill);
        bill.Part = part;
        Queued();
    }

    private void ApplyDebug()
    {
        if (!DebugSettings.ShowDevGizmos || !ValidatePlan(allowDebugItems: true)) { RejectPlan(); return; }
        var slots = CurrentSlots;
        foreach (int i in Enumerable.Range(1, 10).Where(PendingUnlock))
            BionixMath.UnlockSlot((Def)selectedItem?.def ?? selectedPartDef ?? (Def)selectedImplant?.def, slots, i);
        for (int i = 1; i <= 10; i++)
            if (Edit(i).Changed) { BionixMath.SetSlot(slots, i, Edit(i).Def); BionixMath.SetSlotLevel(slots, i, Edit(i).Level); }
        if (selectedImplant != null) BionixMath.NotifyChanged(selectedPawn);
        Messages.Message("BionixDebugApplied".Translate(), MessageTypeDefOf.TaskCompletion);
        Close();
    }

    private void RejectPlan() => Messages.Message("BionixInvalidTask".Translate(), MessageTypeDefOf.RejectInput);
    private void Queued() { Messages.Message("BionixTaskQueued".Translate(), MessageTypeDefOf.TaskCompletion); Close(); }
}
