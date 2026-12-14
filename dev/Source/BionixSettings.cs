using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Bionix.Core;

public sealed class BionixRarity : IExposable
{
    public string Id;
    public string Name;
    public string ColorHex;
    public int Weight;
    public int Performance;

    public BionixRarity() { }
    public BionixRarity(string id, string name, string color, int weight, int performance)
    { Id = id; Name = name; ColorHex = color; Weight = weight; Performance = performance; }
    public void ExposeData()
    {
        Scribe_Values.Look(ref Id, "id");
        Scribe_Values.Look(ref Name, "name");
        Scribe_Values.Look(ref ColorHex, "color", "#FFFFFF");
        Scribe_Values.Look(ref Weight, "weight");
        Scribe_Values.Look(ref Performance, "performance");
        if (Scribe.mode == LoadSaveMode.PostLoadInit && string.IsNullOrEmpty(Id)) Id = Guid.NewGuid().ToString("N");
        Weight = Math.Clamp(Weight, 0, 100);
        Performance = Math.Clamp(Performance, 0, 500);
    }
    public Color Color => ColorUtility.TryParseHtmlString(ColorHex, out Color color) ? color : Color.white;
}

/// <summary>Balance values are saved with the mod, independently of a colony save.</summary>
public sealed class BionixSettings : ModSettings
{
    public static BionixSettings Current;
    public static int BalanceRevision;
    public bool ReplaceVanilla;
    public bool UnifyAlienParts = true;
    public bool DuplicateModulePenalty = true;
    public int DuplicatePenaltyPerCopy = 100;
    public bool NichromeEnabled = true;
    public int NichromeCapacity = 100;
    public int NichromeLowMargin = 30;
    public int NichromeHighMargin = 70;
    public int NichromePerPartPerDay = 2;
    public int NichromePerModulePerDay = 1;
    public int NichromeBerserkChance = 10;
    public int NichromeCrisisDurationHours = 12;
    public int NichromeCrisisPeakBonus = 200;
    public bool NichromeCrisisEnabled = true;
    public bool NichromeCrisisExplodes = true;
    public int NichromeCrisisExplosionChance = 50;
    public bool NichromeCrisisDropsBionix = true;
    public int EfficiencyPerLevel = 10;
    public int PerformancePerLevel = 10;
    public int BatteryPerLevel = 50;
    public int EfficiencyMaxLevel = 5;
    public int PerformanceMaxLevel = 4;
    public int BatteryMaxLevel = 10;
    public int RecipeRefinedRaw = 12;
    public int RecipeRefinedSilver = 1;
    public int RecipeBionixPlasteel = 10;
    public int RecipeBionixRefined = 2;
    public int RecipeSmallPartDivisor = 2;
    public int RecipeModuleRefined = 1;
    public int RecipeModuleSteel = 10;
    public int UpgradeFirstSetPercent = 40;
    public int UpgradeSecondSetPercent = 40;
    public int UpgradeRefinedEveryMk = 2;
    public int UpgradeSteelStep = 20;
    public int UpgradeAdvancedStep = 1;
    public int UpgradePlasteelFirst = 10;
    public int UpgradePlasteelStep = 20;
    public int UpgradeArchotechParts = 1;
    public int UpgradeGoldStep = 20;
    public int SlotQuality125Chance = 12;
    public int SlotQuality150Chance = 8;
    public int SlotQuality200Chance = 3;
    public int RareSlotChance = 35;
    public int RareSlotDecayPercent = 25;
    public List<BionixRarity> Rarities = DefaultRarities();
    public static List<BionixRarity> DefaultRarities() => new List<BionixRarity>
    {
        new BionixRarity("uncommon", "Uncommon", "#47A6DE", 52, 25),
        new BionixRarity("rare", "Rare", "#AD61D1", 35, 50),
        new BionixRarity("legendary", "Legendary", "#F0A139", 13, 100)
    };
    private int qualityChanceVersion = 1;
    private int balanceVersion = 2;
    private int recipeVersion = 1;
    private bool lifeModuleMigrated;
    public Dictionary<string, int> SpecialGainPercent = new Dictionary<string, int>();
    public Dictionary<string, int> SpecialMaxLevel = new Dictionary<string, int>();
    public Dictionary<string, int> WorkEnergyPercent = new Dictionary<string, int>();
    public Dictionary<string, int> PartMaxSlots = new Dictionary<string, int>();
    public Dictionary<string, int> PartInitialSlots = new Dictionary<string, int>();
    public Dictionary<string, int> PartBaseEnergy = new Dictionary<string, int>();
    public Dictionary<string, string> ModuleAllowedParts = new Dictionary<string, string>();
    public Dictionary<string, bool> ModuleEnabled = new Dictionary<string, bool>();
    public Dictionary<string, bool> ModuleUniquePerBionix = new Dictionary<string, bool>();
    public Dictionary<string, float> ModuleStatPercent = new Dictionary<string, float>();
    public Dictionary<string, string> CustomModuleNames = new Dictionary<string, string>();
    public int GlobalBaseEnergy = -1;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref ReplaceVanilla, "replaceVanilla");
        Scribe_Values.Look(ref UnifyAlienParts, "unifyAlienParts", true);
        Scribe_Values.Look(ref DuplicateModulePenalty, "duplicateModulePenalty", true);
        Scribe_Values.Look(ref DuplicatePenaltyPerCopy, "duplicatePenaltyPerCopy", 100);
        Scribe_Values.Look(ref NichromeEnabled, "nichromeEnabled", true);
        Scribe_Values.Look(ref NichromeCapacity, "nichromeCapacity", 100);
        Scribe_Values.Look(ref NichromeLowMargin, "nichromeLowMargin", 30);
        Scribe_Values.Look(ref NichromeHighMargin, "nichromeHighMargin", 70);
        Scribe_Values.Look(ref NichromePerPartPerDay, "nichromePerPartPerDay", 2);
        Scribe_Values.Look(ref NichromePerModulePerDay, "nichromePerModulePerDay", 1);
        Scribe_Values.Look(ref NichromeBerserkChance, "nichromeBerserkChance", 10);
        Scribe_Values.Look(ref NichromeCrisisDurationHours, "nichromeCrisisDurationHours", 12);
        Scribe_Values.Look(ref NichromeCrisisPeakBonus, "nichromeCrisisPeakBonus", 200);
        Scribe_Values.Look(ref NichromeCrisisEnabled, "nichromeCrisisEnabled", true);
        Scribe_Values.Look(ref NichromeCrisisExplodes, "nichromeCrisisExplodes", true);
        Scribe_Values.Look(ref NichromeCrisisExplosionChance, "nichromeCrisisExplosionChance", 50);
        Scribe_Values.Look(ref NichromeCrisisDropsBionix, "nichromeCrisisDropsBionix", true);
        Scribe_Values.Look(ref EfficiencyPerLevel, "efficiencyPerLevel", 10);
        Scribe_Values.Look(ref PerformancePerLevel, "performancePerLevel", 10);
        Scribe_Values.Look(ref BatteryPerLevel, "batteryPerLevel", 50);
        Scribe_Values.Look(ref EfficiencyMaxLevel, "efficiencyMaxLevel", 5);
        Scribe_Values.Look(ref PerformanceMaxLevel, "performanceMaxLevel", 4);
        Scribe_Values.Look(ref BatteryMaxLevel, "batteryMaxLevel", 10);
        Scribe_Values.Look(ref RecipeRefinedRaw, "recipeRefinedRaw", 12);
        Scribe_Values.Look(ref RecipeRefinedSilver, "recipeRefinedSilver", 1);
        Scribe_Values.Look(ref RecipeBionixPlasteel, "recipeBionixPlasteel", 10);
        Scribe_Values.Look(ref RecipeBionixRefined, "recipeBionixRefined", 2);
        Scribe_Values.Look(ref RecipeSmallPartDivisor, "recipeSmallPartDivisor", 2);
        Scribe_Values.Look(ref RecipeModuleRefined, "recipeModuleRefined", 1);
        Scribe_Values.Look(ref RecipeModuleSteel, "recipeModuleSteel", 10);
        Scribe_Values.Look(ref UpgradeFirstSetPercent, "upgradeFirstSetPercent", 40);
        Scribe_Values.Look(ref UpgradeSecondSetPercent, "upgradeSecondSetPercent", 40);
        Scribe_Values.Look(ref UpgradeRefinedEveryMk, "upgradeRefinedEveryMk", 2);
        Scribe_Values.Look(ref UpgradeSteelStep, "upgradeSteelStep", 20);
        Scribe_Values.Look(ref UpgradeAdvancedStep, "upgradeAdvancedStep", 1);
        Scribe_Values.Look(ref UpgradePlasteelFirst, "upgradePlasteelFirst", 10);
        Scribe_Values.Look(ref UpgradePlasteelStep, "upgradePlasteelStep", 20);
        Scribe_Values.Look(ref UpgradeArchotechParts, "upgradeArchotechParts", 1);
        Scribe_Values.Look(ref UpgradeGoldStep, "upgradeGoldStep", 20);
        Scribe_Values.Look(ref SlotQuality125Chance, "slotQuality125Chance", 12);
        Scribe_Values.Look(ref SlotQuality150Chance, "slotQuality150Chance", 8);
        Scribe_Values.Look(ref SlotQuality200Chance, "slotQuality200Chance", 3);
        Scribe_Values.Look(ref RareSlotChance, "rareSlotChance", 35);
        Scribe_Values.Look(ref RareSlotDecayPercent, "rareSlotDecayPercent", 25);
        Scribe_Collections.Look(ref Rarities, "rarities", LookMode.Deep);
        Scribe_Values.Look(ref qualityChanceVersion, "qualityChanceVersion", 0);
        Scribe_Values.Look(ref balanceVersion, "balanceVersion", 0);
        Scribe_Values.Look(ref recipeVersion, "recipeVersion", 0);
        Scribe_Values.Look(ref lifeModuleMigrated, "lifeModuleMigrated");
        Scribe_Collections.Look(ref SpecialGainPercent, "specialGainPercent", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref SpecialMaxLevel, "specialMaxLevel", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref WorkEnergyPercent, "workEnergyPercent", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref PartMaxSlots, "partMaxSlots", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref PartInitialSlots, "partInitialSlots", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref PartBaseEnergy, "partBaseEnergy", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref ModuleAllowedParts, "moduleAllowedParts", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref ModuleEnabled, "moduleEnabled", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref ModuleUniquePerBionix, "moduleUniquePerBionix", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref ModuleStatPercent, "moduleStatPercent", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref CustomModuleNames, "customModuleNames", LookMode.Value, LookMode.Value);
        Scribe_Values.Look(ref GlobalBaseEnergy, "globalBaseEnergy", -1);
        SpecialGainPercent ??= new Dictionary<string, int>();
        SpecialMaxLevel ??= new Dictionary<string, int>();
        WorkEnergyPercent ??= new Dictionary<string, int>();
        PartMaxSlots ??= new Dictionary<string, int>();
        PartInitialSlots ??= new Dictionary<string, int>();
        PartBaseEnergy ??= new Dictionary<string, int>();
        ModuleAllowedParts ??= new Dictionary<string, string>();
        ModuleEnabled ??= new Dictionary<string, bool>();
        ModuleUniquePerBionix ??= new Dictionary<string, bool>();
        ModuleStatPercent ??= new Dictionary<string, float>();
        if (Scribe.mode == LoadSaveMode.PostLoadInit && !lifeModuleMigrated)
        {
            ModuleStatPercent.Remove("BionixModuleStamina.MoveSpeed");
            ModuleStatPercent.Remove("BionixModuleStamina.WorkSpeedGlobal");
            lifeModuleMigrated = true;
        }
        CustomModuleNames ??= new Dictionary<string, string>();
        Rarities ??= DefaultRarities();
        if (Rarities.Count == 0) Rarities = DefaultRarities();
        if (Scribe.mode == LoadSaveMode.PostLoadInit && Rarities.Sum(r => r.Weight) != 100)
            SetRarityWeight(0, Rarities[0].Weight);
        RareSlotChance = Math.Clamp(RareSlotChance, 0, 100);
        NichromeCapacity = Math.Clamp(NichromeCapacity, 1, 10000);
        NichromeLowMargin = Math.Clamp(NichromeLowMargin, 0, 99);
        NichromeHighMargin = Math.Clamp(NichromeHighMargin, NichromeLowMargin + 1, 100);
        NichromePerPartPerDay = Math.Clamp(NichromePerPartPerDay, 0, 1000);
        NichromePerModulePerDay = Math.Clamp(NichromePerModulePerDay, 0, 1000);
        NichromeBerserkChance = Math.Clamp(NichromeBerserkChance, 0, 100);
        NichromeCrisisDurationHours = Math.Clamp(NichromeCrisisDurationHours, 1, 72);
        NichromeCrisisPeakBonus = Math.Clamp(NichromeCrisisPeakBonus, 0, 500);
        NichromeCrisisExplosionChance = Math.Clamp(NichromeCrisisExplosionChance, 0, 100);
        DuplicatePenaltyPerCopy = Math.Clamp(DuplicatePenaltyPerCopy, 0, 500);
        RareSlotDecayPercent = Math.Clamp(RareSlotDecayPercent, 0, 100);
        EfficiencyPerLevel = Math.Max(0, EfficiencyPerLevel);
        PerformancePerLevel = Math.Max(0, PerformancePerLevel);
        BatteryPerLevel = Math.Max(0, BatteryPerLevel);
        EfficiencyMaxLevel = Math.Clamp(EfficiencyMaxLevel, 3, 10);
        PerformanceMaxLevel = Math.Clamp(PerformanceMaxLevel, 3, 4);
        BatteryMaxLevel = Math.Clamp(BatteryMaxLevel, 3, 10);
        RecipeRefinedRaw = Math.Clamp(RecipeRefinedRaw, 0, 1000);
        RecipeRefinedSilver = Math.Clamp(RecipeRefinedSilver, 0, 1000);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && recipeVersion == 0)
        {
            if (RecipeRefinedSilver == 5) RecipeRefinedSilver = 1;
            recipeVersion = 1;
        }
        RecipeBionixPlasteel = Math.Clamp(RecipeBionixPlasteel, 0, 1000);
        RecipeBionixRefined = Math.Clamp(RecipeBionixRefined, 0, 1000);
        RecipeSmallPartDivisor = Math.Clamp(RecipeSmallPartDivisor, 1, 10);
        RecipeModuleRefined = Math.Clamp(RecipeModuleRefined, 0, 1000);
        RecipeModuleSteel = Math.Clamp(RecipeModuleSteel, 0, 1000);
        UpgradeFirstSetPercent = Math.Clamp(UpgradeFirstSetPercent, 0, 100);
        UpgradeSecondSetPercent = Math.Clamp(UpgradeSecondSetPercent, 0, 100 - UpgradeFirstSetPercent);
        UpgradeRefinedEveryMk = Math.Clamp(UpgradeRefinedEveryMk, 1, 10);
        UpgradeSteelStep = Math.Clamp(UpgradeSteelStep, 0, 1000);
        UpgradeAdvancedStep = Math.Clamp(UpgradeAdvancedStep, 0, 1000);
        UpgradePlasteelFirst = Math.Clamp(UpgradePlasteelFirst, 0, 1000);
        UpgradePlasteelStep = Math.Clamp(UpgradePlasteelStep, 0, 1000);
        UpgradeArchotechParts = Math.Clamp(UpgradeArchotechParts, 0, 1000);
        UpgradeGoldStep = Math.Clamp(UpgradeGoldStep, 0, 1000);
        SlotQuality125Chance = Math.Clamp(SlotQuality125Chance, 0, 100);
        SlotQuality150Chance = Math.Clamp(SlotQuality150Chance, 0, 100);
        SlotQuality200Chance = Math.Clamp(SlotQuality200Chance, 0, 100);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && qualityChanceVersion == 0)
        {
            if (SlotQuality125Chance == 8 && SlotQuality150Chance == 4 && SlotQuality200Chance == 1)
            { SlotQuality125Chance = 12; SlotQuality150Chance = 8; SlotQuality200Chance = 3; }
            qualityChanceVersion = 1;
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit && balanceVersion == 0)
        {
            if (EfficiencyMaxLevel == 3) EfficiencyMaxLevel = 5;
            if (PerformanceMaxLevel == 3) PerformanceMaxLevel = 4;
            if (BatteryMaxLevel == 3) BatteryMaxLevel = 10;
            if (BatteryPerLevel == 100) BatteryPerLevel = 50;
            foreach (string key in SpecialMaxLevel.Keys.ToList())
                if (SpecialMaxLevel[key] == 3) SpecialMaxLevel[key] = 5;
            balanceVersion = 1;
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit && balanceVersion < 2)
        {
            MigrateStatDefault("BionixModuleDrill.MiningSpeed", 30, 20);
            MigrateStatDefault("BionixModuleField.PlantWorkSpeed", 30, 20);
            MigrateStatDefault("BionixModuleBuild.ConstructionSpeed", 30, 20);
            MigrateStatDefault("BionixModuleLearner.GlobalLearningFactor", 20, 10);
            MigrateStatDefault("BionixModuleAntiPain.Pain", 20, 10);
            MigrateStatDefault("BionixModuleAiming.AimingDelayFactor", -10, -3);
            MigrateStatDefault("BionixModuleAssembler.BionixCraftSpeed", 25, 10);
            MigrateStatDefault("BionixModuleCalibration.BionixQuality", 25, 10);
            balanceVersion = 2;
        }
    }

    private void MigrateStatDefault(string key, float oldValue, float newValue)
    {
        if (ModuleStatPercent.TryGetValue(key, out float value) && Math.Abs(value - oldValue) < 0.001f)
            ModuleStatPercent[key] = newValue;
    }

    public int MaxFor(string kind) => kind switch
    {
        "Efficiency" => EfficiencyMaxLevel,
        "Performance" => PerformanceMaxLevel,
        "Battery" => BatteryMaxLevel,
        _ => 1
    };

    public int GainFor(string source) => SpecialGainPercent.TryGetValue(source, out int value) ? Math.Clamp(value, 0, 500) : 100;
    public int MaxForSpecial(string source) => SpecialMaxLevel.TryGetValue(source, out int value) ? Math.Clamp(value, 3, 10) : 5;
    public int EnergyFor(string module, int fallback) => WorkEnergyPercent.TryGetValue(module, out int value) && value > 0
        ? Math.Clamp(value, 1, 500) : Math.Clamp(fallback, 1, 500);
    public int MaxSlotsFor(string part, int fallback) => PartMaxSlots.TryGetValue(part, out int value) ? Math.Clamp(value, 1, 10) : fallback;
    public int InitialSlotsFor(string part, int fallback) => Math.Clamp(PartInitialSlots.TryGetValue(part, out int value) ? value : fallback, 1, MaxSlotsFor(part, 5));
    public int BaseEnergyFor(string part, int fallback) => PartBaseEnergy.TryGetValue(part, out int value) ? Math.Clamp(value, 0, 5000) : GlobalBaseEnergy >= 0 ? GlobalBaseEnergy : fallback;
    public string AllowedPartsFor(string module, string fallback) => ModuleAllowedParts.TryGetValue(module, out string value) ? value : fallback;
    public bool EnabledFor(string module) => !ModuleEnabled.TryGetValue(module, out bool enabled) || enabled;
    public bool UniqueFor(string module, bool fallback) => ModuleUniquePerBionix.TryGetValue(module, out bool unique) ? unique : fallback;
    public float StatPercentFor(string module, string stat, float fallback)
        => ModuleStatPercent.TryGetValue(module + "." + stat, out float value) ? Math.Clamp(value, -500f, 500f) : fallback;
    public float CapacityPercentFor(string module, string capacity, float fallback)
        => StatPercentFor(module, "Capacity." + capacity, StatPercentFor(module, "Capacity", fallback));
    public BionixRarity RarityFor(string id) => Rarities?.FirstOrDefault(r => r.Id == id);
    public void SetRarityWeight(int index, int weight)
    {
        if (index < 0 || index >= Rarities.Count) return;
        if (Rarities.Count == 1) { Rarities[0].Weight = 100; return; }
        weight = Math.Clamp(weight, 0, 100);
        int remaining = 100 - weight;
        int others = Rarities.Where((_, i) => i != index).Sum(r => r.Weight);
        Rarities[index].Weight = weight;
        int used = 0;
        for (int i = 0; i < Rarities.Count; i++)
        {
            if (i == index) continue;
            int amount = i == Rarities.Count - 1 || (index == Rarities.Count - 1 && i == Rarities.Count - 2)
                ? remaining - used : others == 0 ? 0 : (int)Math.Round(remaining * Rarities[i].Weight / (float)others);
            amount = Math.Clamp(amount, 0, remaining - used);
            Rarities[i].Weight = amount;
            used += amount;
        }
    }
}

