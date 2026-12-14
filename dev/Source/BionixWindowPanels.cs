using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Bionix.Core;

/// <summary>Inventory, implant, and module panels for the BioniXe planner.</summary>
public sealed partial class Window_Bionix
{
    private void DrawInventory(Rect rect)
    {
        float tabWidth = IsMedical ? (rect.width - 5f) / 2f : rect.width;
        if (BionixMenuStyle.Button(new Rect(rect.x, rect.y, tabWidth, 30), "BionixInventory".Translate(), !showInstalled))
        { showInstalled = false; itemScroll = Vector2.zero; }
        if (IsMedical && BionixMenuStyle.Button(new Rect(rect.x + tabWidth + 5, rect.y, tabWidth, 30),
            "BionixInstalled".Translate(), showInstalled))
        { showInstalled = true; itemScroll = Vector2.zero; }
        float searchWidth = DebugSettings.ShowDevGizmos ? rect.width - 48f : rect.width;
        itemSearch = Widgets.TextField(new Rect(rect.x, rect.y + 37, searchWidth, 28), itemSearch);
        if (DebugSettings.ShowDevGizmos)
        {
            var toggle = new Rect(rect.xMax - 42, rect.y + 37, 42, 28);
            if (BionixMenuStyle.Button(toggle, "D", showAllBionics)) { showAllBionics = !showAllBionics; itemScroll = Vector2.zero; }
            TooltipHandler.TipRegion(toggle, "BionixDebugCatalog".Translate());
        }
        var area = new Rect(rect.x, rect.y + 72, rect.width, rect.height - 72);
        if (showInstalled && IsMedical)
        {
            var implants = selectedPawn == null ? new List<Hediff>() : BionixMath.Installed(selectedPawn)
                .Where(h => h.LabelCap.ToString().IndexOf(itemSearch, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            Widgets.BeginScrollView(area, ref itemScroll,
                new Rect(0, 0, rect.width - 18, Math.Max(area.height, implants.Count * 82f)));
            int first = Math.Max(0, Mathf.FloorToInt(itemScroll.y / 82f) - 1);
            int last = Math.Min(implants.Count, Mathf.CeilToInt((itemScroll.y + area.height) / 82f) + 1);
            for (int i = first; i < last; i++)
            {
                Hediff implant = implants[i];
                var partDef = implant.def.GetModExtension<BionixPartExtension>()?.itemDef;
                var row = new Rect(0, i * 82f, rect.width - 20, 76);
                DrawBionicCard(row, partDef, null, $"{implant.LabelCap} ({implant.Part?.Label})",
                    implant as IBionixSlots, implant == selectedImplant,
                    implant.LabelCap + "\n" + BionixMath.InstalledDescription(implant));
                if (Widgets.ButtonInvisible(row))
                {
                    selectedImplant = implant;
                    selectedItem = null;
                    selectedPartDef = null;
                    ResetEdits();
                }
            }
            Widgets.EndScrollView();
            return;
        }
        var items = MapBionixItems().Where(t => t.Spawned && !t.IsForbidden(Faction.OfPlayer)
            && t.def.GetModExtension<BionixPartExtension>() != null
            && t.LabelCap.ToString().IndexOf(itemSearch, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        var entries = items.Select(t => (def: t.def, item: t)).ToList();
        if (showAllBionics && DebugSettings.ShowDevGizmos)
        {
            var present = new HashSet<ThingDef>(items.Select(t => t.def));
            entries.AddRange(MatchingBionics().Where(d => !present.Contains(d))
                .Select(d => (def: d, item: (Thing)null)));
        }
        entries = entries.OrderBy(e => e.def.label).ToList();
        Widgets.BeginScrollView(area, ref itemScroll,
            new Rect(0, 0, rect.width - 18, Math.Max(area.height, entries.Count * 82f)));
        int firstEntry = Math.Max(0, Mathf.FloorToInt(itemScroll.y / 82f) - 1);
        int lastEntry = Math.Min(entries.Count, Mathf.CeilToInt((itemScroll.y + area.height) / 82f) + 1);
        for (int i = firstEntry; i < lastEntry; i++)
        {
            var entry = entries[i];
            var row = new Rect(0, i * 82f, rect.width - 20, 76);
            IBionixSlots itemSlots = (IBionixSlots)entry.item?.TryGetComp<CompBionixSlots>() ?? definitionSlots;
            DrawBionicCard(row, entry.def, entry.item, entry.item?.LabelCap.ToString() ?? entry.def.LabelCap.ToString(),
                itemSlots,
                entry.item != null ? entry.item == selectedItem : selectedPartDef == entry.def,
                entry.def.LabelCap.ToString() + "\n" + entry.def.description + "\n"
                    + BionixMath.SlotsDescription(itemSlots, entry.def, includeLocked: false)
                    + "\n" + BionixMath.StatsDescription(entry.def, itemSlots)
                    + (entry.item == null ? "\n" + "BionixDebugPreview".Translate().ToString() : ""));
            if (Widgets.ButtonInvisible(row))
            {
                selectedItem = entry.item;
                selectedPartDef = entry.item == null ? entry.def : null;
                selectedImplant = null;
                ResetEdits();
            }
        }
        Widgets.EndScrollView();
    }

    private static void DrawBionicCard(Rect row, ThingDef def, Thing item, string name, IBionixSlots slots, bool selected, string tooltip)
    {
        BionixMenuStyle.Box(row, selected ? BionixMenuStyle.Hover : BionixMenuStyle.Card,
            selected ? BionixMenuStyle.Gold : BionixMenuStyle.Border);
        var icon = new Rect(row.x + 8, row.y + 8, 60, 60);
        BionixMenuStyle.Box(icon, BionixMenuStyle.Background, BionixMenuStyle.Border);
        if (def != null) Widgets.ThingIcon(icon.ContractedBy(5), item ?? IconSample(def));
        BionixMenuStyle.Label(new Rect(row.x + 77, row.y + 8, row.width - 85, 25), name, BionixMenuStyle.Text);
        TooltipHandler.TipRegion(row, tooltip);
        DrawSlotChips(new Rect(row.x + 77, row.y + 37, row.width - 85, 30), def, slots);
    }

    private static void DrawSlotChips(Rect area, ThingDef def, IBionixSlots slots)
    {
        if (slots == null) return;
        int[] active = BionixMath.ActiveSlotIndices(def, slots).ToArray();
        int count = active.Length;
        for (int position = 0; position < count; position++)
        {
            int index = active[position];
            var module = BionixMath.GetSlot(slots, index);
            float size = Mathf.Min(29f, (area.width - (count - 1) * 5f) / count);
            var chip = new Rect(area.x + position * (size + 5), area.y, size, size);
            BionixMenuStyle.Box(chip, BionixMath.SlotMultiplier(slots, index) > 1f
                    ? Color.Lerp(BionixMenuStyle.Card, BionixMath.SlotColor(slots, index), 0.55f) : BionixMenuStyle.Background,
                BionixMath.SlotColor(slots, index));
            if (module != null) Widgets.ThingIcon(chip.ContractedBy(3), module);
            TooltipHandler.TipRegion(chip, SlotTooltip(def, slots, index, module, false));
        }
    }

    private static string SlotTooltip(Def part, IBionixSlots slots, int index, ThingDef module, bool locked)
    {
        string title = $"{"BionixSlot".Translate()} {index}";
        string quality = BionixMath.SlotMultiplier(slots, index) > 1f
            ? $"\n{"BionixSlotBoost".Translate(BionixMath.SlotMultiplier(slots, index).ToString("0.##"))}" : "";
        if (locked) return $"{title}: {"BionixLockedSlot".Translate()}{quality}";
        if (module == null) return $"{title}: {"BionixEmptySlot".Translate()}{quality}";
        float copies = BionixMath.DuplicateEnergyMultiplier(BionixMath.DuplicateCount(part, slots, module));
        return $"{title}: {module.LabelCap}{quality}\n{BionixMath.ModuleDescription(module, BionixMath.GetSlotLevel(slots, index),
            energyMultiplier: copies, statMultiplier: BionixMath.SlotMultiplier(slots, index))}";
    }

    private void DrawCenter(Rect rect)
    {
        var slots = CurrentSlots;
        ThingDef displayDef = selectedItem?.def ?? selectedPartDef
            ?? selectedImplant?.def.GetModExtension<BionixPartExtension>()?.itemDef;
        if (slots == null || displayDef == null) { Widgets.Label(rect, "BionixSelectImplant".Translate()); return; }
        BionixMenuStyle.Label(new Rect(rect.x, rect.y, rect.width, 30), displayDef.LabelCap,
            BionixMenuStyle.Text, GameFont.Medium);
        var stage = new Rect(rect.x, rect.y + 37, rect.width, 207);
        BionixMenuStyle.Box(stage, BionixMenuStyle.Background, BionixMenuStyle.Border);
        var partIcon = new Rect(stage.center.x - 70, stage.center.y - 70, 140, 140);
        Widgets.ThingIcon(partIcon, selectedItem ?? IconSample(displayDef));

        int maximum = BionixMath.MaximumSlots(displayDef);
        var preview = PreviewConfiguration();
        for (int index = 1; index <= maximum; index++)
        {
            var edit = Edit(index);
            var current = BionixMath.GetSlot(slots, index);
            var proposed = edit.Changed ? edit.Def : current;
            bool active = BionixMath.IsSlotUnlocked(displayDef, slots, index);
            bool pending = !active && PendingUnlock(index);
            bool locked = !active && !pending;
            float angle = -Mathf.PI / 2f + (index - 1) * 2f * Mathf.PI / maximum;
            float x = stage.center.x + Mathf.Cos(angle) * 145f;
            float y = stage.center.y + Mathf.Sin(angle) * 70f;
            var tile = new Rect(x - 25, y - 25, 50, 50);
            Color rarity = BionixMath.SlotColor(slots, index);
            Color fill = Color.Lerp(BionixMenuStyle.Card, rarity, 0.55f);
            // The rarity belongs to the implant, not to the temporary unlock plan.
            // Draw the same rarity tile in every state, then shade locked slots visually.
            BionixMenuStyle.Box(tile, fill,
                pending ? BionixMenuStyle.Gold : locked ? rarity
                    : selectedSlot == index ? BionixMenuStyle.Accent : rarity);
            if (locked)
            {
                Widgets.DrawBoxSolid(tile.ContractedBy(1f), new Color(0.08f, 0.10f, 0.12f, 0.78f));
                BionixMenuStyle.Label(tile, "×", BionixMenuStyle.Muted,
                    GameFont.Medium, TextAnchor.MiddleCenter);
            }
            else if (proposed != null) Widgets.ThingIcon(tile.ContractedBy(5), proposed);
            else BionixMenuStyle.Label(tile, "+", BionixMenuStyle.Muted, GameFont.Medium, TextAnchor.MiddleCenter);
            string slotName = $"{"BionixSlot".Translate()} {index}";
            string heading = locked || proposed == null ? slotName : proposed.LabelCap;
            BionixMenuStyle.Label(new Rect(tile.x - 96, tile.y < stage.y + 28f ? tile.y + 51f : tile.y - 23f, 242, 22), heading,
                BionixMenuStyle.Muted, GameFont.Small, TextAnchor.MiddleCenter);
            var clear = new Rect(tile.xMax - 17, tile.y + 1, 16, 16);
            var rarityButton = new Rect(tile.x + 1, tile.yMax - 17, 16, 16);
            bool showQualityButton = DebugSettings.ShowDevGizmos && !IsMedical && selectedItem != null;
            bool showClearButton = pending || (!locked && proposed != null);
            if ((!showQualityButton || !Mouse.IsOver(rarityButton))
                && (!showClearButton || !Mouse.IsOver(clear)) && Widgets.ButtonInvisible(tile))
            {
                selectedSlot = index;
                if (locked && (!IsMedical || selectedImplant != null))
                    plannedUnlockMask |= BionixMath.SlotBit(index);
            }
            string tip = SlotTooltip(displayDef, preview, index, proposed, locked);
            TooltipHandler.TipRegion(tile, tip);
            if (showClearButton)
            {
                BionixMenuStyle.Box(clear, BionixMenuStyle.Debug, BionixMenuStyle.Debug);
                BionixMenuStyle.Label(clear, "×", BionixMenuStyle.Text, GameFont.Small, TextAnchor.MiddleCenter);
                TooltipHandler.TipRegion(clear, pending ? "BionixCancelUnlock".Translate() : "BionixRemoveModule".Translate());
                if (Widgets.ButtonInvisible(clear))
                {
                    selectedSlot = index;
                    if (proposed != null) ClearSelectedSlot();
                    else if (pending) plannedUnlockMask &= ~BionixMath.SlotBit(index);
                }
            }
            if (showQualityButton)
            {
                float currentBoost = BionixMath.SlotMultiplier(slots, index);
                BionixMenuStyle.Box(rarityButton, BionixMenuStyle.Gold, BionixMenuStyle.Gold);
                BionixMenuStyle.Label(rarityButton, "Q", BionixMenuStyle.Background,
                    GameFont.Small, TextAnchor.MiddleCenter);
                TooltipHandler.TipRegion(rarityButton, "BionixDebugQuality".Translate(currentBoost.ToString("0.##")));
                if (Widgets.ButtonInvisible(rarityButton))
                {
                    float next = currentBoost < 1.25f ? 1.25f : currentBoost < 1.5f ? 1.5f
                        : currentBoost < 2f ? 2f : 1f;
                    slots.Extra.SetSlotRarity(index, null);
                    slots.Extra.SetSlotBoost(index, next);
                    slots.Extra.QualityRolled = true;
                    if (selectedImplant != null) BionixMath.NotifyChanged(selectedPawn);
                }
            }
        }

        if (BionixSettings.Current?.DuplicateModulePenalty != false)
        {
            var repeated = BionixMath.ActiveSlotIndices(displayDef, preview)
                .Select(i => BionixMath.GetSlot(preview, i))
                .Where(module => module != null && BionixMath.CanInstall(displayDef, module)
                    && BionixMath.EnergyUse(module) > 0)
                .GroupBy(module => module).Where(group => group.Count() > 1)
                .Select(group => $"{group.Key.LabelCap}: ×{BionixMath.DuplicateEnergyMultiplier(group.Count()):0.##}").ToList();
            if (repeated.Count > 0)
                BionixMenuStyle.Label(new Rect(stage.x + 5, stage.yMax - 23, stage.width - 10, 20),
                    "BionixDuplicateUseWarning".Translate(string.Join(", ", repeated)), BionixMenuStyle.Gold);
        }

        float infoY = rect.y + 253;
        BionixMenuStyle.Label(new Rect(rect.x, infoY, rect.width, 25), "BionixTotals".Translate(), BionixMenuStyle.Text);
        string summary = BionixMath.StatsDescription(displayDef, preview);
        var statsArea = new Rect(rect.x, infoY + 27, rect.width, 132);
        var lines = summary.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
        float statsHeight = Math.Max(statsArea.height, lines.Length * 32f);
        Widgets.BeginScrollView(statsArea, ref statsScroll, new Rect(0, 0, rect.width - 18, statsHeight));
        for (int i = 0; i < lines.Length; i++)
        {
            var row = new Rect(0, i * 32f, rect.width - 20, 30);
            BionixMenuStyle.Box(row, i % 2 == 0 ? BionixMenuStyle.Card : BionixMenuStyle.Panel, BionixMenuStyle.Border);
            int colon = lines[i].IndexOf(':');
            if (colon < 0) BionixMenuStyle.Label(row.ContractedBy(7), lines[i], BionixMenuStyle.Text);
            else
            {
                BionixMenuStyle.Label(new Rect(8, row.y + 4, row.width * 0.69f - 10, 23),
                    lines[i].Substring(0, colon), BionixMenuStyle.Muted);
                BionixMenuStyle.Label(new Rect(row.width * 0.69f, row.y + 4, row.width * 0.31f - 8, 23),
                    lines[i].Substring(colon + 1).Trim(), BionixMenuStyle.Text);
            }
        }
        Widgets.EndScrollView();
        if (PendingUnlockCount > 0)
        {
            BionixMenuStyle.Label(new Rect(rect.x, infoY + 166, rect.width, 22),
                "BionixUnlockMaterials".Translate(), BionixMenuStyle.Text);
            float halfWidth = (rect.width - 6f) / 2f;
            Window_BionixModuleUpgrade.DrawIngredient(new Rect(rect.x, infoY + 190, halfWidth, 43),
                ThingDefOf.Gold, PendingUnlockCount * BionixMath.UnlockCost(1, false));
            Window_BionixModuleUpgrade.DrawIngredient(new Rect(rect.x + halfWidth + 6f, infoY + 190, halfWidth, 43),
                ThingDefOf.ComponentSpacer, PendingUnlockCount * BionixMath.UnlockCost(1, true));
        }
        DrawInstallSites(new Rect(rect.x, rect.yMax - 149, rect.width, 62), displayDef);
        if (DirectDebug)
        {
            if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 43, rect.width, 34),
                "BionixDebugApply".Translate(), enabled: HasChanges)) ApplyDebug();
            return;
        }
        if (IsMedical)
        {
            if (selectedImplant == null)
            {
                if (selectedPartDef != null)
                    BionixMenuStyle.Label(new Rect(rect.x, rect.yMax - 83, rect.width, 32),
                        "BionixDebugPreview".Translate(), BionixMenuStyle.Muted);
                else if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 83, rect.width, 34), "BionixInstall".Translate())) PlanInstall();
                if (DebugSettings.ShowDevGizmos && (selectedItem != null || selectedPartDef != null)
                    && BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 43, rect.width, 34),
                        "BionixDirectInstall".Translate(), tint: BionixMenuStyle.Debug)) DirectInstall();
            }
            else
            {
                if (DebugSettings.ShowDevGizmos)
                {
                    float half = (rect.width - 6f) / 2f;
                    if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 83, half, 34), "BionixRemove".Translate())) PlanRemove();
                    if (BionixMenuStyle.Button(new Rect(rect.x + half + 6, rect.yMax - 83, half, 34),
                        "BionixValidate".Translate(), enabled: HasChanges)) PlanModuleChange();
                    if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 43, half, 34),
                        "BionixDirectRemove".Translate(), tint: BionixMenuStyle.Debug)) DirectRemove();
                    if (BionixMenuStyle.Button(new Rect(rect.x + half + 6, rect.yMax - 43, half, 34),
                        "BionixDirectModify".Translate(), tint: BionixMenuStyle.Debug, enabled: HasChanges)) ApplyDebug();
                }
                else
                {
                    if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 83, rect.width, 34), "BionixRemove".Translate())) PlanRemove();
                    if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 43, rect.width, 34),
                        "BionixValidate".Translate(), enabled: HasChanges)) PlanModuleChange();
                }
            }
        }
        else
        {
            if (workbench.PendingItem != null)
                BionixMenuStyle.Label(new Rect(rect.x, rect.yMax - 120, rect.width, 30),
                    "BionixTaskPending".Translate(), BionixMenuStyle.Muted);
            if (selectedPartDef != null)
                BionixMenuStyle.Label(new Rect(rect.x, rect.yMax - 83, rect.width, 32),
                    "BionixDebugPreview".Translate(), BionixMenuStyle.Muted);
            else if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 83, rect.width, 34),
                "BionixValidate".Translate(), enabled: HasChanges)) PlanAssembly();
            if (DebugSettings.ShowDevGizmos && (selectedItem != null || selectedPartDef != null)
                && BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 43, rect.width, 34),
                    "BionixDirectCraft".Translate(), tint: BionixMenuStyle.Debug)) DirectCraft();
        }
    }

    private void DrawInstallSites(Rect rect, ThingDef def)
    {
        string suffix = def.defName.Replace("Bionix", "");
        var recipe = DefDatabase<RecipeDef>.GetNamedSilentFail("BionixInstall" + suffix);
        var sites = recipe?.appliedOnFixedBodyParts?.Distinct().ToList();
        if (sites == null || sites.Count == 0) return;
        BionixMenuStyle.Label(new Rect(rect.x, rect.y, rect.width, 22),
            "BionixInstallSites".Translate(), BionixMenuStyle.Muted);
        float width = sites.Sum(part => Mathf.Clamp(Text.CalcSize(part.LabelCap.ToString()).x + 22f, 76f, 180f) + 5f);
        var area = new Rect(rect.x, rect.y + 24, rect.width, 38);
        Widgets.BeginScrollView(area, ref installSitesScroll,
            new Rect(0, 0, Mathf.Max(area.width, width), 30));
        float x = 0;
        foreach (var part in sites)
        {
            float chipWidth = Mathf.Clamp(Text.CalcSize(part.LabelCap.ToString()).x + 22f, 76f, 180f);
            var chip = new Rect(x, 0, chipWidth, 28);
            BionixMenuStyle.Box(chip, BionixMenuStyle.Card, BionixMenuStyle.Border);
            BionixMenuStyle.Label(chip.ContractedBy(5), part.LabelCap.ToString(),
                BionixMenuStyle.Text, GameFont.Small, TextAnchor.MiddleCenter);
            var races = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(race => race.race?.Humanlike == true
                    && race.race.body?.AllParts?.Any(site => site.def == part) == true)
                .Select(race => race.LabelCap.ToString()).Distinct().OrderBy(label => label).ToList();
            string tooltip = part.defName;
            if (races.Count > 0) tooltip += "\n" + "BionixInstallSiteRaces".Translate(string.Join(", ", races));
            TooltipHandler.TipRegion(chip, tooltip);
            x += chipWidth + 5f;
        }
        Widgets.EndScrollView();
    }

    private void DrawModules(Rect rect)
    {
        BionixMenuStyle.Label(new Rect(rect.x, rect.y, rect.width, 24), "BionixModules".Translate(), BionixMenuStyle.Text);
        float searchWidth = DebugSettings.ShowDevGizmos ? rect.width - 48f : rect.width;
        moduleSearch = Widgets.TextField(new Rect(rect.x, rect.y + 27, searchWidth, 27), moduleSearch);
        if (DebugSettings.ShowDevGizmos)
        {
            var toggle = new Rect(rect.xMax - 42, rect.y + 27, 42, 27);
            if (BionixMenuStyle.Button(toggle, "D", showAllModules)) { showAllModules = !showAllModules; moduleScroll = Vector2.zero; }
            TooltipHandler.TipRegion(toggle, "BionixDebugModules".Translate());
        }
        Def selectedDef = (Def)selectedItem?.def ?? selectedPartDef ?? (Def)selectedImplant?.def;
        var previewSlots = CurrentSlots == null ? null : PreviewConfiguration();
        var choices = DirectDebug ? MatchingModules().Where(d => BionixMath.CanInstall(selectedDef, d))
                .Select(d => (def: d, item: (Thing)null)).ToList()
            : MapBionixItems().Where(t => t.Spawned && !t.IsForbidden(Faction.OfPlayer)
                && t.def.GetModExtension<BionixModuleExtension>() != null
                && BionixMath.CanInstall(selectedDef, t.def)
                && t.def.LabelCap.ToString().IndexOf(moduleSearch, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(t => (def: t.def, item: t)).ToList();
        if (!DirectDebug && showAllModules && DebugSettings.ShowDevGizmos)
        {
            var present = new HashSet<ThingDef>(choices.Select(c => c.def));
            choices.AddRange(MatchingModules().Where(d => !present.Contains(d) && BionixMath.CanInstall(selectedDef, d))
                .Select(d => (def: d, item: (Thing)null)));
        }
        choices = choices.OrderBy(c => c.def.label).ToList();
        var groups = choices.GroupBy(c => (c.def, level: c.item?.TryGetComp<CompBionixModuleLevel>()?.Level ?? 1)).ToList();
        var area = new Rect(rect.x, rect.y + 62, rect.width, rect.height - 65);
        Widgets.BeginScrollView(area, ref moduleScroll, new Rect(0, 0, rect.width - 18, Math.Max(area.height, groups.Count * 105f)));
        int firstGroup = Math.Max(0, Mathf.FloorToInt(moduleScroll.y / 105f) - 1);
        int lastGroup = Math.Min(groups.Count, Mathf.CeilToInt((moduleScroll.y + area.height) / 105f) + 1);
        for (int groupIndex = firstGroup; groupIndex < lastGroup; groupIndex++)
        {
            var group = groups[groupIndex];
            var choice = group.First();
            int level = choice.item == null && debugModuleLevels.TryGetValue(choice.def, out int debugLevel)
                ? debugLevel : group.Key.level;
            float y = groupIndex * 105f;
            var row = new Rect(0, y, rect.width - 20, 98);
            bool selected = (ActiveEdit.Changed ? ActiveEdit.Def : CurrentSlots == null ? null
                : BionixMath.GetSlot(CurrentSlots, selectedSlot)) == choice.def;
            int candidateCopies = BionixSettings.Current?.DuplicateModulePenalty == false || previewSlots == null ? 1 : 1 + Enumerable.Range(1, BionixMath.MaximumSlots(selectedDef))
                .Count(i => i != selectedSlot && BionixMath.GetSlot(previewSlots, i) == choice.def);
            float candidateMultiplier = BionixMath.DuplicateEnergyMultiplier(candidateCopies);
            bool hovered = Mouse.IsOver(row);
            BionixMenuStyle.Box(row, selected || hovered ? BionixMenuStyle.Hover : BionixMenuStyle.Card,
                selected || hovered ? BionixMenuStyle.Accent : BionixMenuStyle.Border);
            TooltipHandler.TipRegion(row, BionixMath.ModuleDescription(choice.def, level,
                energyMultiplier: candidateMultiplier,
                statMultiplier: BionixMath.SlotMultiplier(previewSlots, selectedSlot)));
            var icon = new Rect(8, y + 10, 78, 78);
            BionixMenuStyle.Box(icon, BionixMenuStyle.Background, BionixMenuStyle.Border);
            Widgets.ThingIcon(icon.ContractedBy(7), choice.def);
            int quantity = group.Sum(c => c.item?.stackCount ?? 0);
            if (!DirectDebug)
            {
                var quantityRect = new Rect(icon.x + 2, icon.yMax - 23, 30, 21);
                BionixMenuStyle.Box(quantityRect, BionixMenuStyle.Panel, BionixMenuStyle.Border);
                BionixMenuStyle.Label(quantityRect, quantity.ToString(), BionixMenuStyle.Text, GameFont.Small, TextAnchor.MiddleCenter);
            }
            string energy = BionixMath.EfficiencyReduction(choice.def, level) > 0
                ? $"−{BionixMath.EfficiencyReduction(choice.def, level)}%"
                : $"+{BionixMath.EnergyUse(choice.def, level) * candidateMultiplier:0.##}";
            var energyRect = new Rect(icon.xMax - 42, icon.y + 2, 40, 21);
            BionixMenuStyle.Box(energyRect, BionixMenuStyle.Panel, BionixMenuStyle.Border);
            BionixMenuStyle.Label(energyRect, energy, BionixMenuStyle.Gold, GameFont.Small, TextAnchor.MiddleCenter);
            TooltipHandler.TipRegion(energyRect, "BionixModuleEnergy".Translate());

            float textX = 94;
            float textWidth = row.width - textX - 7;
            string mk = choice.def.GetModExtension<BionixModuleExtension>()?.hasMk == true ? $" Mk.{level}" : "";
            BionixMenuStyle.Label(new Rect(textX, y + 7, textWidth, 24), choice.def.LabelCap + mk, BionixMenuStyle.Text);
            var effects = BionixMath.ModuleDescription(choice.def, level, compact: true).Split('\n')
                .Where(line => !line.StartsWith("Compatible parts:")
                    && line.IndexOf("NiXe Energy", StringComparison.OrdinalIgnoreCase) < 0)
                .Take(2).ToList();
            for (int i = 0; i < effects.Count; i++)
            {
                var statRow = new Rect(textX, y + 34 + i * 27, textWidth, 25);
                BionixMenuStyle.Box(statRow, BionixMenuStyle.Panel, BionixMenuStyle.Border);
                BionixMenuStyle.Label(statRow.ContractedBy(4), effects[i], BionixMenuStyle.Muted);
            }
            bool debugMkControl = DebugSettings.ShowDevGizmos && showAllModules
                && choice.def.GetModExtension<BionixModuleExtension>()?.hasMk == true;
            bool onMkControl = debugMkControl && Mouse.IsOver(new Rect(row.xMax - 58, y + 3, 54, 29));
            if (!onMkControl && Widgets.ButtonInvisible(row))
            {
                var used = Enumerable.Range(1, 10).Where(i => i != selectedSlot && Edit(i).Changed)
                    .Select(i => Edit(i).Item).Where(t => t != null).ToHashSet();
                // A grouped row represents several physical items. Pick an unused
                // copy when the other slot already selected the first one.
                var available = group.FirstOrDefault(c => c.item == null || !used.Contains(c.item));
                if (available.def != null) SelectModule(available.def, available.item);
                else Messages.Message("BionixModuleAlreadyUsed".Translate(), MessageTypeDefOf.RejectInput);
            }
            if (debugMkControl)
            {
                // System and unique modules use per-module Mk limits, not the generic kind limit.
                int max = BionixMath.MaxLevel(choice.def);
                var minus = new Rect(row.xMax - 55, y + 6, 22, 23);
                var plus = new Rect(row.xMax - 29, y + 6, 22, 23);
                if (BionixMenuStyle.Button(minus, "−", tint: BionixMenuStyle.Debug)) SetDebugModuleLevel(choice.def, choice.item, Math.Max(1, level - 1));
                if (BionixMenuStyle.Button(plus, "+", tint: BionixMenuStyle.Debug)) SetDebugModuleLevel(choice.def, choice.item, Math.Min(max, level + 1));
            }
        }
        Widgets.EndScrollView();
    }

}
