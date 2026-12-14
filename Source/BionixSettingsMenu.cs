using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Bionix.Core;

/// <summary>Draws the mod options and applies balance changes.</summary>
public sealed class BionixMod : Mod
{
    private Vector2 settingsScroll;
    private Vector2 moduleDetailScroll;
    private string partSearch = "", moduleSearch = "";
    private int tab;
    private ThingDef selected;
    private string gainBuffer = "", energyBuffer = "", baseEnergyBuffer = "", globalEnergyBuffer = "";
    private string rareChanceBuffer = "", rareDecayBuffer = "";
    private string duplicatePenaltyBuffer = "", nichromeExplosionBuffer = "";
    private string nichromeCapacityBuffer = "", nichromePartBuffer = "", nichromeModuleBuffer = "";
    private string nichromeBerserkBuffer = "", nichromeCrisisBuffer = "", nichromePeakBuffer = "";
    private string nichromeLowBuffer = "", nichromeHighBuffer = "";
    private readonly Dictionary<string, string> statBuffers = new Dictionary<string, string>();
    private readonly Dictionary<string, string> rarityBuffers = new Dictionary<string, string>();
    public BionixMod(ModContentPack content) : base(content)
    {
        BionixSettings.Current = GetSettings<BionixSettings>();
        LongEventHandler.ExecuteWhenFinished(BionixCustomModules.Refresh);
        LongEventHandler.ExecuteWhenFinished(BionixAlienOrigins.Refresh);
        LongEventHandler.ExecuteWhenFinished(BionixRecipes.Refresh);
    }

    public override string SettingsCategory() => "BioniXe_core";

    public override void WriteSettings()
    {
        base.WriteSettings();
        BionixCustomModules.Refresh();
        BionixAlienOrigins.Refresh();
        BionixRecipes.Refresh();
        BionixSettings.BalanceRevision++;
        if (Find.Maps == null) return;
        foreach (var map in Find.Maps)
            foreach (var pawn in map.mapPawns.AllPawnsSpawned)
                if (BionixMath.Installed(pawn).Any()) BionixMath.NotifyChanged(pawn);
    }

    public override void DoSettingsWindowContents(Rect rect)
    {
        var settings = BionixSettings.Current;
        string[] tabs = { "BionixSettingsGeneral".Translate(), "BionixSettingsParts".Translate(),
            "BionixSettingsModules".Translate(), "BionixNichrome".Translate(),
            "BionixSettingsExtensions".Translate() };
        for (int i = 0; i < tabs.Length; i++)
            if (BionixMenuStyle.Button(new Rect(rect.x + i * (rect.width / tabs.Length), rect.y,
                rect.width / tabs.Length - 4, 34), tabs[i], tab == i))
            { tab = i; selected = null; settingsScroll = Vector2.zero; }
        var body = new Rect(rect.x, rect.y + 42, rect.width, rect.height - 42);
        if (tab == 0) DrawGeneral(body, settings);
        else if (tab == 3) DrawNichrome(body, settings);
        else if (tab == 4) DrawExtensions(body);
        else DrawCatalog(body, settings, tab == 2);
    }

    private void DrawExtensions(Rect rect)
    {
        var generated = DefDatabase<ThingDef>.AllDefsListForReading
            .Where(d => d.GetModExtension<BionixAlienOriginExtension>() != null).ToList();
        var mods = new List<(string name, string role)>();
        void Add(string id, string role)
        {
            var mod = ModLister.GetActiveModWithIdentifier(id);
            if (mod != null) mods.Add((mod.Name, role));
        }
        Add("erdelf.humanoidalienraces", "BionixExtensionFramework".Translate());
        Add("automatic.bionicicons", "BionixExtensionIcons".Translate());
        Add("andromeda.nicebilltab", "BionixExtensionBills".Translate());
        Add("brrainz.harmony", "BionixExtensionHarmony".Translate());
        foreach (string name in generated.SelectMany(BionixAlienOrigins.SourceMods).Distinct().OrderBy(n => n))
            mods.Add((name, "BionixExtensionRace".Translate()));
        var view = new Rect(0, 0, rect.width - 18, Math.Max(rect.height, 105 + mods.Count * 48));
        Widgets.BeginScrollView(rect, ref settingsScroll, view);
        BionixMenuStyle.Label(new Rect(0, 0, view.width, 28),
            $"{"BionixExtensionGenerated".Translate()}: {generated.Count(BionixAlienOrigins.IsActive)} / {generated.Count}", BionixMenuStyle.Text);
        if (generated.Count == 0 && ModLister.GetActiveModWithIdentifier("erdelf.humanoidalienraces") != null)
            BionixMenuStyle.Label(new Rect(0, 31, view.width, 46), "BionixExtensionNoParts".Translate(), BionixMenuStyle.Muted);
        for (int i = 0; i < mods.Count; i++)
        {
            var row = new Rect(0, 85 + i * 48, view.width, 43);
            BionixMenuStyle.Box(row, BionixMenuStyle.Card, BionixMenuStyle.Border);
            BionixMenuStyle.Label(new Rect(12, row.y + 3, row.width - 24, 21), mods[i].name, BionixMenuStyle.Text);
            BionixMenuStyle.Label(new Rect(12, row.y + 23, row.width - 24, 18), mods[i].role, BionixMenuStyle.Muted);
        }
        Widgets.EndScrollView();
    }

    private void DrawGeneral(Rect rect, BionixSettings settings)
    {
        var view = new Rect(0, 0, rect.width - 18, Math.Max(rect.height, 440 + settings.Rarities.Count * 64));
        Widgets.BeginScrollView(rect, ref settingsScroll, view);
        BionixMenuStyle.Box(new Rect(0, 0, view.width, 58), BionixMenuStyle.Card, BionixMenuStyle.Border);
        Widgets.CheckboxLabeled(new Rect(12, 4, view.width - 180, 30), "BionixReplaceVanilla".Translate(), ref settings.ReplaceVanilla);
        TooltipHandler.TipRegion(new Rect(12, 4, view.width - 180, 30), "BionixReplaceVanillaTip".Translate());
        if (BionixMenuStyle.Button(new Rect(view.width - 155, 0, 155, 30), "BionixSettingsResetGeneral".Translate()))
        {
            settings.ReplaceVanilla = false;
            settings.DuplicateModulePenalty = true;
            settings.DuplicatePenaltyPerCopy = 100;
            settings.RareSlotChance = 35;
            settings.RareSlotDecayPercent = 25;
            settings.SlotQuality125Chance = 12;
            settings.SlotQuality150Chance = 8;
            settings.SlotQuality200Chance = 3;
            settings.Rarities = BionixSettings.DefaultRarities();
            rareChanceBuffer = rareDecayBuffer = duplicatePenaltyBuffer = "";
            rarityBuffers.Clear();
            settingsScroll = Vector2.zero;
        }
        BionixMenuStyle.Label(new Rect(12, 34, view.width - 24, 21), "BionixReplaceRestart".Translate(), BionixMenuStyle.Muted);
        Widgets.CheckboxLabeled(new Rect(0, 63, 330, 30), "BionixDuplicatePenalty".Translate(), ref settings.DuplicateModulePenalty);
        bool originalEnabled = GUI.enabled;
        Color originalColor = GUI.color;
        GUI.enabled = originalEnabled && settings.DuplicateModulePenalty;
        if (!GUI.enabled) GUI.color = new Color(originalColor.r, originalColor.g, originalColor.b, originalColor.a * 0.45f);
        Widgets.Label(new Rect(435, 63, 310, 30), "BionixDuplicatePenaltyRate".Translate());
        if (duplicatePenaltyBuffer.Length == 0) duplicatePenaltyBuffer = settings.DuplicatePenaltyPerCopy.ToString();
        Widgets.TextFieldNumeric(new Rect(745, 63, 75, 30), ref settings.DuplicatePenaltyPerCopy, ref duplicatePenaltyBuffer, 0, 500);
        GUI.enabled = originalEnabled;
        GUI.color = originalColor;
        Widgets.Label(new Rect(0, 100, 330, 30), "BionixRareSlotChance".Translate());
        if (rareChanceBuffer.Length == 0) rareChanceBuffer = settings.RareSlotChance.ToString();
        Widgets.TextFieldNumeric(new Rect(340, 100, 75, 30), ref settings.RareSlotChance, ref rareChanceBuffer, 0, 100);
        Widgets.Label(new Rect(435, 100, 310, 30), "BionixRareSlotDecay".Translate());
        if (rareDecayBuffer.Length == 0) rareDecayBuffer = settings.RareSlotDecayPercent.ToString();
        Widgets.TextFieldNumeric(new Rect(745, 100, 75, 30), ref settings.RareSlotDecayPercent, ref rareDecayBuffer, 0, 100);
        Widgets.Label(new Rect(0, 143, view.width, 28), "BionixRarityWeights".Translate());
        for (int i = 0; i < settings.Rarities.Count; i++)
        {
            var rarity = settings.Rarities[i];
            float y = 175 + i * 64;
            BionixMenuStyle.Box(new Rect(0, y, view.width, 59), BionixMenuStyle.Card, BionixMenuStyle.Border);
            Widgets.DrawBoxSolid(new Rect(8, y + 10, 28, 38), rarity.Color);
            rarity.Name = Widgets.TextField(new Rect(43, y + 10, 135, 32), rarity.Name ?? "");
            string colorKey = rarity.Id + ".color";
            if (!rarityBuffers.TryGetValue(colorKey, out string colorBuffer)) colorBuffer = rarity.ColorHex ?? "#FFFFFF";
            colorBuffer = Widgets.TextField(new Rect(184, y + 10, 90, 32), colorBuffer);
            rarityBuffers[colorKey] = colorBuffer;
            if (ColorUtility.TryParseHtmlString(colorBuffer, out _)) rarity.ColorHex = colorBuffer;
            Widgets.Label(new Rect(284, y + 15, 65, 26), "BionixRarityProc".Translate());
            string key = rarity.Id + ".weight";
            if (!rarityBuffers.TryGetValue(key, out string weightBuffer)) weightBuffer = rarity.Weight.ToString();
            int weight = rarity.Weight;
            Widgets.TextFieldNumeric(new Rect(350, y + 10, 60, 32), ref weight, ref weightBuffer, 0, 100);
            rarityBuffers[key] = weightBuffer;
            if (weight != rarity.Weight)
            {
                settings.SetRarityWeight(i, weight);
                foreach (var other in settings.Rarities.Where(r => r != rarity)) rarityBuffers[other.Id + ".weight"] = other.Weight.ToString();
            }
            Widgets.Label(new Rect(420, y + 15, 95, 26), "BionixRarityPerformance".Translate());
            key = rarity.Id + ".performance";
            if (!rarityBuffers.TryGetValue(key, out string performanceBuffer)) performanceBuffer = rarity.Performance.ToString();
            Widgets.TextFieldNumeric(new Rect(520, y + 10, 65, 32), ref rarity.Performance, ref performanceBuffer, 0, 500);
            rarityBuffers[key] = performanceBuffer;
            if (settings.Rarities.Count > 1 && BionixMenuStyle.Button(new Rect(view.width - 36, y + 13, 27, 28), "−"))
            {
                int removedWeight = rarity.Weight;
                settings.Rarities.RemoveAt(i);
                settings.Rarities[0].Weight += removedWeight;
                rarityBuffers.Clear();
                break;
            }
        }
        float bottom = 181 + settings.Rarities.Count * 64;
        Widgets.Label(new Rect(0, bottom, 220, 30), $"{"BionixRarityTotal".Translate()}: {settings.Rarities.Sum(r => r.Weight)}%");
        if (BionixMenuStyle.Button(new Rect(230, bottom, 145, 30), "BionixRarityAdd".Translate()))
        {
            var rarity = new BionixRarity(Guid.NewGuid().ToString("N"), "New rarity", "#62C9C0", 0, 75);
            settings.Rarities.Add(rarity);
            settings.SetRarityWeight(settings.Rarities.Count - 1, 10);
            rarityBuffers.Clear();
        }
        // The exporter writes a separate save; the original save is never edited.
        float uninstallY = bottom + 52;
        BionixMenuStyle.Box(new Rect(0, uninstallY, view.width, 72), BionixMenuStyle.Card, BionixMenuStyle.Border);
        if (BionixMenuStyle.Button(new Rect(10, uninstallY + 9, 235, 32),
                "BionixUninstallButton".Translate(), tint: BionixMenuStyle.Debug))
            Find.WindowStack.Add(new Window_BionixSaveUninstaller());
        BionixMenuStyle.Label(new Rect(255, uninstallY + 10, view.width - 265, 50),
            "BionixUninstallShortDescription".Translate(), BionixMenuStyle.Muted);
        Widgets.EndScrollView();
    }

    private void DrawNichrome(Rect rect, BionixSettings settings)
    {
        var view = new Rect(0, 0, rect.width - 18, Math.Max(rect.height, 560));
        Widgets.BeginScrollView(rect, ref settingsScroll, view);
        Widgets.CheckboxLabeled(new Rect(8, 0, 380, 30), "BionixNichromeEnabled".Translate(), ref settings.NichromeEnabled);
        if (BionixMenuStyle.Button(new Rect(view.width - 155, 0, 155, 30), "BionixSettingsResetNichrome".Translate()))
        {
            settings.NichromeEnabled = true;
            settings.NichromeCapacity = 100;
            settings.NichromeLowMargin = 30;
            settings.NichromeHighMargin = 70;
            settings.NichromePerPartPerDay = 2;
            settings.NichromePerModulePerDay = 1;
            settings.NichromeBerserkChance = 10;
            settings.NichromeCrisisDurationHours = 12;
            settings.NichromeCrisisPeakBonus = 200;
            settings.NichromeCrisisEnabled = true;
            settings.NichromeCrisisExplodes = true;
            settings.NichromeCrisisExplosionChance = 50;
            settings.NichromeCrisisDropsBionix = true;
            nichromeCapacityBuffer = nichromePartBuffer = nichromeModuleBuffer = "";
            nichromeBerserkBuffer = nichromeLowBuffer = nichromeHighBuffer = nichromeCrisisBuffer = nichromePeakBuffer = nichromeExplosionBuffer = "";
        }
        bool originalEnabled = GUI.enabled;
        Color originalColor = GUI.color;
        GUI.enabled = originalEnabled && settings.NichromeEnabled;
        if (!GUI.enabled) GUI.color = new Color(originalColor.r, originalColor.g, originalColor.b, originalColor.a * 0.45f);
        float right = Math.Max(410, view.width / 2);
        float rightField = Math.Min(view.width - 105, right + 290);
        BionixMenuStyle.Box(new Rect(0, 38, view.width, 160), BionixMenuStyle.Card, BionixMenuStyle.Border);
        BionixMenuStyle.Label(new Rect(12, 45, view.width - 24, 28), "BionixNichromeConsumptionGroup".Translate(), BionixMenuStyle.Text);
        Widgets.Label(new Rect(12, 82, 280, 28), "BionixNichromeCapacity".Translate());
        if (nichromeCapacityBuffer.Length == 0) nichromeCapacityBuffer = settings.NichromeCapacity.ToString();
        Widgets.TextFieldNumeric(new Rect(300, 82, 90, 28), ref settings.NichromeCapacity, ref nichromeCapacityBuffer, 1, 10000);
        Widgets.Label(new Rect(12, 119, 280, 28), "BionixNichromePartCost".Translate());
        if (nichromePartBuffer.Length == 0) nichromePartBuffer = settings.NichromePerPartPerDay.ToString();
        Widgets.TextFieldNumeric(new Rect(300, 119, 90, 28), ref settings.NichromePerPartPerDay, ref nichromePartBuffer, 0, 1000);
        Widgets.Label(new Rect(12, 156, 280, 28), "BionixNichromeModuleCost".Translate());
        if (nichromeModuleBuffer.Length == 0) nichromeModuleBuffer = settings.NichromePerModulePerDay.ToString();
        Widgets.TextFieldNumeric(new Rect(300, 156, 90, 28), ref settings.NichromePerModulePerDay, ref nichromeModuleBuffer, 0, 1000);

        BionixMenuStyle.Box(new Rect(0, 208, view.width, 90), BionixMenuStyle.Card, BionixMenuStyle.Border);
        BionixMenuStyle.Label(new Rect(12, 215, view.width - 24, 28), "BionixNichromeMarginsGroup".Translate(), BionixMenuStyle.Text);
        Widgets.Label(new Rect(12, 252, 280, 28), "BionixNichromeLowMargin".Translate());
        if (nichromeLowBuffer.Length == 0) nichromeLowBuffer = settings.NichromeLowMargin.ToString();
        Widgets.TextFieldNumeric(new Rect(300, 252, 90, 28), ref settings.NichromeLowMargin, ref nichromeLowBuffer, 0, 99);
        Widgets.Label(new Rect(right, 252, 280, 28), "BionixNichromeHighMargin".Translate());
        if (nichromeHighBuffer.Length == 0) nichromeHighBuffer = settings.NichromeHighMargin.ToString();
        Widgets.TextFieldNumeric(new Rect(rightField, 252, 90, 28), ref settings.NichromeHighMargin, ref nichromeHighBuffer, settings.NichromeLowMargin + 1, 100);
        settings.NichromeLowMargin = Math.Min(settings.NichromeLowMargin, settings.NichromeHighMargin - 1);

        BionixMenuStyle.Box(new Rect(0, 308, view.width, 236), BionixMenuStyle.Card, BionixMenuStyle.Border);
        BionixMenuStyle.Label(new Rect(12, 315, view.width - 24, 28), "BionixNichromePsychoGroup".Translate(), BionixMenuStyle.Text);
        Widgets.CheckboxLabeled(new Rect(12, 349, 420, 28), "BionixNichromeCrisisEnabled".Translate(), ref settings.NichromeCrisisEnabled);
        bool nichromeEnabled = GUI.enabled;
        Color nichromeColor = GUI.color;
        GUI.enabled = nichromeEnabled && settings.NichromeCrisisEnabled;
        if (!GUI.enabled) GUI.color = new Color(nichromeColor.r, nichromeColor.g, nichromeColor.b, nichromeColor.a * 0.45f);
        Widgets.Label(new Rect(12, 385, 280, 28), "BionixNichromeBerserk".Translate());
        if (nichromeBerserkBuffer.Length == 0) nichromeBerserkBuffer = settings.NichromeBerserkChance.ToString();
        Widgets.TextFieldNumeric(new Rect(300, 385, 90, 28), ref settings.NichromeBerserkChance, ref nichromeBerserkBuffer, 0, 100);
        Widgets.Label(new Rect(right, 385, 280, 28), "BionixNichromeCrisisHours".Translate());
        if (nichromeCrisisBuffer.Length == 0) nichromeCrisisBuffer = settings.NichromeCrisisDurationHours.ToString();
        Widgets.TextFieldNumeric(new Rect(rightField, 385, 90, 28), ref settings.NichromeCrisisDurationHours,
            ref nichromeCrisisBuffer, 1, 72);
        Widgets.Label(new Rect(12, 422, 280, 28), "BionixNichromeCrisisPeak".Translate());
        if (nichromePeakBuffer.Length == 0) nichromePeakBuffer = settings.NichromeCrisisPeakBonus.ToString();
        Widgets.TextFieldNumeric(new Rect(300, 422, 90, 28), ref settings.NichromeCrisisPeakBonus,
            ref nichromePeakBuffer, 0, 500);
        Widgets.CheckboxLabeled(new Rect(12, 459, 420, 28), "BionixNichromeCrisisExplodes".Translate(), ref settings.NichromeCrisisExplodes);
        bool crisisEnabled = GUI.enabled;
        Color crisisColor = GUI.color;
        GUI.enabled = crisisEnabled && settings.NichromeCrisisExplodes;
        if (!GUI.enabled) GUI.color = new Color(crisisColor.r, crisisColor.g, crisisColor.b, crisisColor.a * 0.45f);
        Widgets.Label(new Rect(right, 459, 280, 28), "BionixNichromeExplosionChance".Translate());
        if (nichromeExplosionBuffer.Length == 0) nichromeExplosionBuffer = settings.NichromeCrisisExplosionChance.ToString();
        Widgets.TextFieldNumeric(new Rect(rightField, 459, 90, 28), ref settings.NichromeCrisisExplosionChance,
            ref nichromeExplosionBuffer, 0, 100);
        Widgets.CheckboxLabeled(new Rect(12, 498, view.width - 24, 28), "BionixNichromeCrisisDrops".Translate(), ref settings.NichromeCrisisDropsBionix);
        GUI.enabled = originalEnabled;
        GUI.color = originalColor;
        Widgets.EndScrollView();
    }

    private void DrawCatalog(Rect rect, BionixSettings settings, bool modules)
    {
        string search = modules ? moduleSearch : partSearch;
        var defs = DefDatabase<ThingDef>.AllDefsListForReading
            .Where(d => modules ? d.GetModExtension<BionixModuleExtension>() != null : d.GetModExtension<BionixPartExtension>() != null)
            .Where(d => !modules || BionixCustomModules.IsActive(d))
            .Where(d => modules || BionixAlienOrigins.IsActive(d))
            .Where(d => d.LabelCap.ToString().IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
            .OrderBy(d => modules ? d.label : d.defName == "BionixCore" ? "" : d.label).ToList();
        if (BionixMenuStyle.Button(new Rect(rect.x, rect.y, modules ? 155 : 190, 30), modules ? "BionixSettingsResetAllModules".Translate() : "BionixSettingsResetParts".Translate()))
        {
            if (modules) ResetAllModules(settings);
            else { settings.PartMaxSlots.Clear(); settings.PartInitialSlots.Clear(); settings.PartBaseEnergy.Clear(); settings.GlobalBaseEnergy = -1; }
        }
        if (modules && BionixMenuStyle.Button(new Rect(rect.x + 163, rect.y, 155, 30), "BionixCustomAdd".Translate()))
        {
            selected = BionixCustomModules.Create();
            if (selected == null) Messages.Message("BionixCustomLimit".Translate(), MessageTypeDefOf.RejectInput);
            gainBuffer = energyBuffer = "";
            statBuffers.Clear();
        }
        if (!modules)
        {
            Widgets.Label(new Rect(rect.x + 205, rect.y + 3, 210, 26), "BionixSettingsBaseEnergy".Translate());
            int global = settings.GlobalBaseEnergy >= 0 ? settings.GlobalBaseEnergy : 100;
            if (globalEnergyBuffer.Length == 0) globalEnergyBuffer = global.ToString();
            Widgets.TextFieldNumeric(new Rect(rect.x + 420, rect.y, 80, 30), ref global, ref globalEnergyBuffer, 0, 5000);
            if (BionixMenuStyle.Button(new Rect(rect.x + 510, rect.y, 75, 30), "BionixSettingsApply".Translate())) { settings.GlobalBaseEnergy = global; settings.PartBaseEnergy.Clear(); }
            if (BionixMenuStyle.Button(new Rect(rect.x + 590, rect.y, 75, 30), "BionixSettingsReset".Translate())) { settings.GlobalBaseEnergy = -1; globalEnergyBuffer = ""; }
            bool unified = settings.UnifyAlienParts;
            Widgets.CheckboxLabeled(new Rect(rect.x, rect.y + 43, 330, 30), "BionixUnifyAlienParts".Translate(), ref settings.UnifyAlienParts);
            if (unified != settings.UnifyAlienParts)
            {
                BionixAlienOrigins.Refresh();
                selected = null;
                settingsScroll = Vector2.zero;
            }
            BionixMenuStyle.Label(new Rect(rect.x + 12, rect.y + 76, rect.width - 25, 38),
                "BionixUnifyAlienPartsDesc".Translate(), BionixMenuStyle.Muted);
        }
        float searchY = modules ? 41 : 116;
        float listY = modules ? 79 : 154;
        var searchRect = new Rect(rect.x, rect.y + searchY, rect.width * 0.43f - 18, 30);
        string entered = Widgets.TextField(searchRect, search);
        if (entered.Length == 0) BionixMenuStyle.Label(searchRect.ContractedBy(5), "BionixSettingsSearch".Translate(), BionixMenuStyle.Muted);
        if (entered != search) settingsScroll = Vector2.zero;
        if (modules) moduleSearch = entered; else partSearch = entered;
        var listRect = new Rect(rect.x, rect.y + listY, rect.width * 0.43f, rect.height - listY);
        float rowHeight = modules ? 48 : 58;
        var view = new Rect(0, 0, listRect.width - 18, defs.Count * rowHeight + 4);
        Widgets.BeginScrollView(listRect, ref settingsScroll, view);
        for (int i = 0; i < defs.Count; i++)
        {
            var def = defs[i];
            var row = new Rect(0, i * rowHeight, view.width, rowHeight - 4);
            bool enabled = !modules || settings.EnabledFor(def.defName);
            BionixMenuStyle.Box(row, !enabled ? new Color(0.11f, 0.12f, 0.13f)
                : selected == def ? BionixMenuStyle.Hover : BionixMenuStyle.Card, BionixMenuStyle.Border);
            Color previousColor = GUI.color;
            if (!enabled) GUI.color = new Color(0.54f, 0.57f, 0.60f);
            Widgets.ThingIcon(new Rect(5, row.y + 6, 36, 36), def);
            GUI.color = previousColor;
            BionixMenuStyle.Label(new Rect(47, row.y + (modules ? 7 : 3), row.width - (!enabled ? 170 : 80), 27), def.defName == "BionixCore" ? "Energy core" : def.LabelCap.ToString(), enabled ? BionixMenuStyle.Text : BionixMenuStyle.Muted);
            if (modules && !enabled)
                BionixMenuStyle.Label(new Rect(row.xMax - 122, row.y + 13, 76, 22), "BionixDisabled".Translate(), BionixMenuStyle.Muted);
            if (!modules && def.GetModExtension<BionixAlienOriginExtension>() != null)
                BionixMenuStyle.Label(new Rect(47, row.y + 29, row.width - 52, 20),
                    "add : " + string.Join(", ", BionixAlienOrigins.SourceMods(def)), BionixMenuStyle.Muted);
            if (Widgets.ButtonInvisible(new Rect(row.x, row.y, row.width - 36, row.height))) { selected = def; gainBuffer = energyBuffer = baseEnergyBuffer = ""; statBuffers.Clear(); moduleDetailScroll = Vector2.zero; }
            if (modules)
            {
                if (BionixMenuStyle.Button(new Rect(row.xMax - 35, row.y + 7, 28, 29), enabled ? "×" : "+", tint: enabled ? BionixMenuStyle.Debug : BionixMenuStyle.Accent))
                    settings.ModuleEnabled[def.defName] = !enabled;
            }
        }
        Widgets.EndScrollView();
        if (selected == null || !defs.Contains(selected)) return;
        var detail = new Rect(listRect.xMax + 14, listRect.y, rect.xMax - listRect.xMax - 14, listRect.height);
        if (modules)
        {
            var ext = selected.GetModExtension<BionixModuleExtension>();
            int fields = ext.kind == "Work" ? BionixMath.WorkStats(selected).Count()
                + (ext.capacity?.Split(',').Length ?? 0) + (ext.painReductionPercent != 0 ? 1 : 0)
                + (ext.armorPercent != 0 ? 1 : 0) + 1 : 1;
            string parts = DisplayAllowedParts(selected, settings);
            int tags = parts.Split(',').Count(p => p.Length > 0);
            float height = Math.Max(detail.height, 395 + Math.Max(0, fields - 1) * 36 + tags * 34);
            var detailView = new Rect(0, 0, detail.width - 18, height);
            Widgets.BeginScrollView(detail, ref moduleDetailScroll, detailView);
            DrawModuleDetail(detailView, settings, selected);
            Widgets.EndScrollView();
        }
        else DrawPartDetail(detail, settings, selected);
    }

    private static string DisplayAllowedParts(ThingDef module, BionixSettings settings)
    {
        var ext = module.GetModExtension<BionixModuleExtension>();
        if (settings.ModuleAllowedParts.TryGetValue(module.defName, out string configured)) return configured;
        if (ext.allowedParts != null) return ext.allowedParts;
        if (ext.coreOnly) return "BionixCore";
        return string.Join(",", DefDatabase<ThingDef>.AllDefsListForReading
            .Where(d => d.GetModExtension<BionixPartExtension>() is { baseConsumption: > 0, allowGenericModules: true })
            .Select(d => d.defName));
    }

    private void DrawModuleDetail(Rect rect, BionixSettings settings, ThingDef def)
    {
        var ext = def.GetModExtension<BionixModuleExtension>();
        if (BionixCustomModules.IsCustom(def))
        {
            string name = settings.CustomModuleNames.TryGetValue(def.defName, out string configured) ? configured : def.label;
            name = Widgets.TextField(new Rect(rect.x, rect.y, rect.width, 30), name);
            if (!string.IsNullOrWhiteSpace(name) && name != configured)
            { settings.CustomModuleNames[def.defName] = name; BionixCustomModules.Refresh(); }
        }
        else Widgets.Label(new Rect(rect.x, rect.y, rect.width, 30), def.LabelCap);
        int fieldCount = 0;
        if (ext.kind == "Work")
        {
            foreach (var stat in BionixMath.WorkStats(def).ToList())
            {
                DrawStatField(rect, settings, def.defName, stat.stat.LabelCap.ToString(), stat.stat.defName, stat.value, ref fieldCount);
                if (ext.workStats?.Any(s => s.stat == stat.stat) != true
                    && BionixMenuStyle.Button(new Rect(rect.x + 368, rect.y + 40 + (fieldCount - 1) * 36, 28, 28), "−"))
                { settings.ModuleStatPercent.Remove(def.defName + "." + stat.stat.defName); statBuffers.Remove(def.defName + "." + stat.stat.defName); }
            }
            if (ext.capacity != null)
                foreach (string cap in ext.capacity.Split(','))
                    DrawStatField(rect, settings, def.defName,
                        DefDatabase<PawnCapacityDef>.GetNamedSilentFail(cap)?.LabelCap.ToString() ?? cap,
                        "Capacity." + cap, ext.capacityPercent, ref fieldCount);
            if (ext.painReductionPercent != 0) DrawStatField(rect, settings, def.defName, "Pain reduction", "Pain", ext.painReductionPercent, ref fieldCount);
            if (ext.armorPercent != 0) DrawStatField(rect, settings, def.defName, "Armor", "Armor", ext.armorPercent, ref fieldCount);
            if (BionixMenuStyle.Button(new Rect(rect.x, rect.y + 40 + fieldCount * 36, 130, 28), "BionixCustomAddStat".Translate()))
                Find.WindowStack.Add(new Window_BionixStatPicker(def));
            fieldCount++;
        }
        else
        {
            int amount = ext.kind switch
            {
                "Efficiency" => settings.EfficiencyPerLevel,
                "Performance" => settings.PerformancePerLevel,
                "Battery" => settings.BatteryPerLevel,
                "System" => Mathf.RoundToInt(settings.StatPercentFor(def.defName, "System", ext.systemPercentPerMk)),
                _ => settings.GainFor(def.defName)
            };
            Widgets.Label(new Rect(rect.x, rect.y + 40, 260, 28), ext.kind == "System"
                ? BionixMath.SystemEffectLabel(ext.systemEffect)
                : ext.kind == "Battery" ? "BionixSettingsBatteryPerMk".Translate().ToString()
                    : "BionixSettingsBonusPerMk".Translate().ToString());
            if (gainBuffer.Length == 0) gainBuffer = amount.ToString();
            Widgets.TextFieldNumeric(new Rect(rect.x + 270, rect.y + 40, 90, 28), ref amount, ref gainBuffer, 0, 500);
            if (ext.kind == "Efficiency") settings.EfficiencyPerLevel = amount;
            else if (ext.kind == "Performance") settings.PerformancePerLevel = amount;
            else if (ext.kind == "Battery") settings.BatteryPerLevel = amount;
            else if (ext.kind == "System") settings.ModuleStatPercent[def.defName + ".System"] = amount;
            else settings.SpecialGainPercent[def.defName] = amount;
            fieldCount = 1;
        }
        float shift = Math.Max(0, fieldCount - 1) * 36;
        int energy = settings.EnergyFor(def.defName, ext.energyCost != 0 ? ext.energyCost : ext.energyPercent);
        Widgets.Label(new Rect(rect.x, rect.y + 80 + shift, 260, 28), "BionixSettingsEnergyPerMk".Translate());
        if (ext.kind == "Battery")
        {
            Widgets.Label(new Rect(rect.x + 270, rect.y + 80 + shift, 90, 28), "0");
            settings.WorkEnergyPercent.Remove(def.defName);
        }
        else
        {
            if (energyBuffer.Length == 0) energyBuffer = energy.ToString();
            Widgets.TextFieldNumeric(new Rect(rect.x + 270, rect.y + 80 + shift, 90, 28), ref energy, ref energyBuffer, 1, 500);
            settings.WorkEnergyPercent[def.defName] = energy;
        }
        int max = BionixMath.MaxLevel(def);
        Widgets.Label(new Rect(rect.x, rect.y + 125 + shift, rect.width, 28), $"{"BionixSettingsMaxMk".Translate()}: {max}");
        max = Mathf.RoundToInt(Widgets.HorizontalSlider(new Rect(rect.x, rect.y + 155 + shift, rect.width - 10, 20), max, 3, ext.kind == "Performance" ? 4 : 10));
        if (ext.kind is "Work" or "System") settings.SpecialMaxLevel[def.defName] = max;
        else if (ext.kind == "Battery") settings.BatteryMaxLevel = max;
        else if (ext.kind == "Efficiency") settings.EfficiencyMaxLevel = max;
        else if (ext.kind == "Performance") settings.PerformanceMaxLevel = max;
        bool unique = settings.UniqueFor(def.defName, ext.uniquePerBionix || ext.systemEffect == "GlobalEnergy");
        Widgets.CheckboxLabeled(new Rect(rect.x, rect.y + 188 + shift, rect.width, 30),
            "BionixModuleUniquePerPart".Translate(), ref unique);
        settings.ModuleUniquePerBionix[def.defName] = unique;
        BionixMenuStyle.Label(new Rect(rect.x + 25, rect.y + 217 + shift, rect.width - 30, 42),
            "BionixModuleUniquePerPartDesc".Translate(), BionixMenuStyle.Muted);
        Widgets.Label(new Rect(rect.x, rect.y + 260 + shift, rect.width, 28), "BionixSettingsCompatibleParts".Translate());
        var allowed = DisplayAllowedParts(def, settings);
        int tag = 0;
        foreach (string part in allowed.Split(',').Where(s => s.Length > 0).ToArray())
        {
            var partDef = DefDatabase<ThingDef>.GetNamedSilentFail(part);
            float y = rect.y + 295 + shift + tag * 34;
            BionixMenuStyle.Label(new Rect(rect.x, y, rect.width - 40, 30), partDef?.LabelCap.ToString() ?? part, BionixMenuStyle.Text);
            if (BionixMenuStyle.Button(new Rect(rect.xMax - 34, y, 30, 28), "−"))
                settings.ModuleAllowedParts[def.defName] = string.Join(",", allowed.Split(',').Where(s => s != part));
            tag++;
        }
        if (BionixMenuStyle.Button(new Rect(rect.x, rect.y + 295 + shift + tag * 34, 36, 28), "+"))
        {
            var options = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.GetModExtension<BionixPartExtension>() != null && !allowed.Split(',').Contains(d.defName))
                .OrderBy(d => d.label).Select(d => new FloatMenuOption(d.LabelCap.ToString(), () =>
                    settings.ModuleAllowedParts[def.defName] = string.IsNullOrEmpty(allowed) ? d.defName : allowed + "," + d.defName)).ToList();
            Find.WindowStack.Add(new FloatMenu(options));
        }
        if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 38, 140, 32), "BionixSettingsResetModule".Translate()))
            ResetModule(settings, def, ext);
        if (BionixCustomModules.IsCustom(def)
            && BionixMenuStyle.Button(new Rect(rect.x + 150, rect.yMax - 38, 165, 32),
                "BionixCustomDelete".Translate(), tint: BionixMenuStyle.Debug))
        {
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "BionixCustomDeleteConfirm".Translate(def.LabelCap), () =>
                {
                    ResetModule(settings, def, ext);
                    settings.CustomModuleNames.Remove(def.defName);
                    BionixCustomModules.Refresh();
                    selected = null;
                    moduleDetailScroll = Vector2.zero;
                }));
        }
    }

    private void ResetAllModules(BionixSettings settings)
    {
        settings.SpecialGainPercent.Clear();
        settings.SpecialMaxLevel.Clear();
        settings.WorkEnergyPercent.Clear();
        settings.ModuleAllowedParts.Clear();
        foreach (string key in settings.CustomModuleNames.Keys)
            settings.ModuleAllowedParts[key] = "BionixArm,BionixHand";
        settings.ModuleEnabled.Clear();
        settings.ModuleUniquePerBionix.Clear();
        settings.ModuleStatPercent.Clear();
        settings.EfficiencyPerLevel = 10;
        settings.EfficiencyMaxLevel = 5;
        settings.PerformancePerLevel = 10;
        settings.PerformanceMaxLevel = 4;
        settings.BatteryPerLevel = 50;
        settings.BatteryMaxLevel = 10;
        statBuffers.Clear();
        gainBuffer = energyBuffer = "";
    }

    private void ResetModule(BionixSettings settings, ThingDef def, BionixModuleExtension ext)
    {
        settings.SpecialGainPercent.Remove(def.defName);
        settings.SpecialMaxLevel.Remove(def.defName);
        settings.WorkEnergyPercent.Remove(def.defName);
        settings.ModuleAllowedParts.Remove(def.defName);
        if (BionixCustomModules.IsCustom(def)) settings.ModuleAllowedParts[def.defName] = "BionixArm,BionixHand";
        settings.ModuleEnabled.Remove(def.defName);
        settings.ModuleUniquePerBionix.Remove(def.defName);
        foreach (string key in settings.ModuleStatPercent.Keys.Where(k => k.StartsWith(def.defName + ".")).ToList())
            settings.ModuleStatPercent.Remove(key);
        switch (ext.kind)
        {
            case "Efficiency": settings.EfficiencyPerLevel = 10; settings.EfficiencyMaxLevel = 5; break;
            case "Performance": settings.PerformancePerLevel = 10; settings.PerformanceMaxLevel = 4; break;
            case "Battery": settings.BatteryPerLevel = 50; settings.BatteryMaxLevel = 10; break;
        }
        statBuffers.Clear();
        gainBuffer = energyBuffer = "";
    }

    private void DrawStatField(Rect rect, BionixSettings settings, string module, string label, string stat, float fallback, ref int index)
    {
        string key = module + "." + stat;
        float value = stat.StartsWith("Capacity.")
            ? settings.CapacityPercentFor(module, stat.Substring(9), fallback * settings.GainFor(module) / 100f)
            : settings.StatPercentFor(module, stat, fallback * settings.GainFor(module) / 100f);
        if (!statBuffers.TryGetValue(key, out string buffer) || buffer.Length == 0) buffer = value.ToString("0.##");
        Widgets.Label(new Rect(rect.x, rect.y + 40 + index * 36, 260, 28), label + " " + "BionixSettingsPerMk".Translate());
        buffer = Widgets.TextField(new Rect(rect.x + 270, rect.y + 40 + index * 36, 90, 28), buffer);
        statBuffers[key] = buffer;
        if (float.TryParse(buffer, out float parsed)) settings.ModuleStatPercent[key] = Math.Clamp(parsed, -500f, 500f);
        index++;
    }

    private void DrawPartDetail(Rect rect, BionixSettings settings, ThingDef def)
    {
        var key = def.defName;
        var ext = def.GetModExtension<BionixPartExtension>();
        Widgets.Label(new Rect(rect.x, rect.y, rect.width, 30), key == "BionixCore" ? "Energy core" : def.LabelCap.ToString());
        int max = settings.MaxSlotsFor(key, BionixMath.DefaultMaximumSlots(def));
        Widgets.Label(new Rect(rect.x, rect.y + 45, rect.width, 28), $"{"BionixSettingsMaxSockets".Translate()}: {max}");
        max = Mathf.RoundToInt(Widgets.HorizontalSlider(new Rect(rect.x, rect.y + 75, rect.width - 10, 20), max, 1, 10));
        settings.PartMaxSlots[key] = max;
        int initial = settings.InitialSlotsFor(key, BionixMath.DefaultInitialSlots(def));
        initial = Math.Min(initial, max);
        Widgets.Label(new Rect(rect.x, rect.y + 115, rect.width, 28), $"{"BionixSettingsInitialSockets".Translate()}: {initial}");
        settings.PartInitialSlots[key] = Mathf.RoundToInt(Widgets.HorizontalSlider(new Rect(rect.x, rect.y + 145, rect.width - 10, 20), initial, 1, max));
        int energy = settings.BaseEnergyFor(key, ext.baseConsumption);
        Widgets.Label(new Rect(rect.x, rect.y + 190, 250, 28), "BionixSettingsBaseEnergy".Translate());
        if (baseEnergyBuffer.Length == 0) baseEnergyBuffer = energy.ToString();
        Widgets.TextFieldNumeric(new Rect(rect.x + 260, rect.y + 190, 90, 28), ref energy, ref baseEnergyBuffer, 0, 5000);
        if (BionixMenuStyle.Button(new Rect(rect.x + 360, rect.y + 190, 75, 28), "BionixSettingsApply".Translate())) settings.PartBaseEnergy[key] = energy;
        if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 38, 140, 32), "BionixSettingsResetPart".Translate()))
        { settings.PartMaxSlots.Remove(key); settings.PartInitialSlots.Remove(key); settings.PartBaseEnergy.Remove(key); baseEnergyBuffer = ""; }
    }

}
