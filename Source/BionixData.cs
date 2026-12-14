using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Bionix.Core;

public static class BionixMath
{
    private sealed class PawnTotals
    {
        public int Revision;
        public int HealthCount = -1;
        public int BalanceRevision = -1;
        public int LastComputedTick = -2500;
        public int Used;
        public int Maximum;
        public int Parts;
        public int Modules;
        public Hediff_BionixCore Core;
        public int LastSyncRevision = -1;
        public int LastSyncTick = -2500;
        public int LastSyncHealthCount = -1;
        public int LastSyncDriverTick = -1;
    }

    private static readonly ConditionalWeakTable<Pawn, PawnTotals> Totals = new ConditionalWeakTable<Pawn, PawnTotals>();

    private static PawnTotals State(Pawn pawn) => Totals.GetOrCreateValue(pawn);

    public static bool BeginSyncTick(Pawn pawn)
    {
        var state = State(pawn);
        int now = Find.TickManager?.TicksGame ?? 0;
        if (state.LastSyncDriverTick == now) return false;
        state.LastSyncDriverTick = now;
        return true;
    }

    public static int PawnRevision(Pawn pawn) => pawn == null ? -1 : State(pawn).Revision;

    private static PawnTotals Snapshot(Pawn pawn)
    {
        var state = State(pawn);
        int count = pawn.health?.hediffSet?.hediffs.Count ?? 0;
        int now = Find.TickManager?.TicksGame ?? 0;
        if (state.HealthCount == count && state.BalanceRevision == BionixSettings.BalanceRevision
            && now - state.LastComputedTick < 2500) return state;
        state.HealthCount = count;
        state.BalanceRevision = BionixSettings.BalanceRevision;
        state.LastComputedTick = now;
        state.Used = state.Maximum = state.Parts = state.Modules = 0;
        state.Core = null;
        if (pawn.health?.hediffSet?.hediffs == null) return state;
        foreach (var hediff in pawn.health.hediffSet.hediffs)
        {
            if (hediff is not IBionixSlots slots) continue;
            state.Parts++;
            state.Used += UsageFor(hediff.def, slots);
            state.Maximum += CapacityFor(hediff.def, slots);
            if (hediff is Hediff_BionixCore core && hediff.def.defName == "BionixCore") state.Core = core;
            int mask = UnlockedMask(hediff.def, slots);
            for (int i = 1; i <= MaximumSlots(hediff.def); i++)
                if ((mask & SlotBit(i)) != 0 && GetSlot(slots, i) != null) state.Modules++;
        }
        state.Used = (int)Math.Round(state.Used * Math.Max(0f,
            1f - SystemModulePercent(state.Core, "GlobalEnergy") / 100f));
        return state;
    }

    public static Hediff_BionixCore Core(Pawn pawn) => pawn == null ? null : Snapshot(pawn).Core;
    public static (int parts, int modules) ImplantCounts(Pawn pawn)
    {
        if (pawn == null) return (0, 0);
        var state = Snapshot(pawn);
        return (state.Parts, state.Modules);
    }

    public static float SystemModulePercent(Pawn pawn, string effect)
        => SystemModulePercent(Core(pawn), effect);

    private static float SystemModulePercent(Hediff_BionixCore core, string effect)
        => core == null ? 0f : SystemModulePercent(core.def, core, effect);

    public static float SystemModulePercent(Def part, IBionixSlots slots, string effect)
    {
        if (part?.defName != "BionixCore" || slots == null) return 0f;
        float total = 0f;
        foreach (int index in ActiveSlotIndices(part, slots))
        {
            ThingDef module = GetSlot(slots, index);
            var ext = module?.GetModExtension<BionixModuleExtension>();
            if (ext?.kind != "System" || ext.systemEffect != effect || !CanInstall(part, module)) continue;
            float perMk = BionixSettings.Current?.StatPercentFor(module.defName, "System", ext.systemPercentPerMk)
                ?? ext.systemPercentPerMk;
            total += perMk * EffectiveLevel(module, GetSlotLevel(slots, index)) * SlotMultiplier(slots, index);
        }
        return Math.Clamp(total, 0f, effect is "Margin" or "PsychoRisk" ? 100f : 90f);
    }

    public static bool HasDuplicateUniqueModule(Def part, IBionixSlots slots)
    {
        if (slots == null) return false;
        return HasDuplicateUniqueModule(part, ActiveSlotIndices(part, slots).Select(i => GetSlot(slots, i)));
    }

    public static bool HasDuplicateUniqueModule(Def part, IEnumerable<ThingDef> modules)
    {
        var seen = new HashSet<ThingDef>();
        foreach (ThingDef module in modules)
        {
            var ext = module?.GetModExtension<BionixModuleExtension>();
            if (ext == null) continue;
            bool unique = BionixSettings.Current?.UniqueFor(module.defName,
                ext.uniquePerBionix || ext.systemEffect == "GlobalEnergy")
                ?? (ext.uniquePerBionix || ext.systemEffect == "GlobalEnergy");
            if (!unique) continue;
            if (!seen.Add(module)) return true;
        }
        return false;
    }

    public static int DefaultMaximumSlots(Def part) => part?.GetModExtension<BionixPartExtension>()?.defaultMaxSlots is > 0 and var configured
        ? configured : part?.defName is "BionixHand" or "BionixFoot" or "BionixEar"
        or "BionixEye" or "BionixJaw" or "BionixNose" or "BionixTongue" ? 3 : 5;
    public static int DefaultInitialSlots(Def part) => part?.GetModExtension<BionixPartExtension>()?.defaultInitialSlots is > 0 and var configured
        ? configured : DefaultMaximumSlots(part) == 3 ? 1 : 2;
    public static int MaximumSlots(Def part) => BionixSettings.Current?.MaxSlotsFor(part?.GetModExtension<BionixPartExtension>()?.itemDef?.defName ?? part?.defName ?? "", DefaultMaximumSlots(part)) ?? DefaultMaximumSlots(part);
    public static int InitialSlots(Def part) => BionixSettings.Current?.InitialSlotsFor(part?.GetModExtension<BionixPartExtension>()?.itemDef?.defName ?? part?.defName ?? "", DefaultInitialSlots(part)) ?? DefaultInitialSlots(part);
    public static int SlotBit(int index) => 1 << (index - 1);
    public static int UnlockCost(int index, bool components) => components ? 2 : 10;
    public static int UnlockedMask(Def part, IBionixSlots slots)
    {
        int initial = (1 << InitialSlots(part)) - 1;
        if (slots == null) return initial;
        int mask = initial | slots.Extra.UnlockedMask;
        if (slots.Extra.UnlockedMask == 0 && slots.Extra.Unlocked > 0)
            mask |= (1 << Math.Clamp(InitialSlots(part) + slots.Extra.Unlocked, 1, MaximumSlots(part))) - 1;
        for (int i = 1; i <= MaximumSlots(part); i++)
            if (GetSlot(slots, i) != null) mask |= SlotBit(i);
        return mask & ((1 << MaximumSlots(part)) - 1);
    }
    public static bool IsSlotUnlocked(Def part, IBionixSlots slots, int index)
        => index >= 1 && index <= MaximumSlots(part) && (UnlockedMask(part, slots) & SlotBit(index)) != 0;
    public static IEnumerable<int> ActiveSlotIndices(Def part, IBionixSlots slots)
    {
        int mask = UnlockedMask(part, slots);
        // This runs in stat and energy calculations; avoid a Range/Where allocation per call.
        int maximum = MaximumSlots(part);
        for (int i = 1; i <= maximum; i++)
            if ((mask & SlotBit(i)) != 0) yield return i;
    }
    public static void UnlockSlot(Def part, IBionixSlots slots, int index)
        => slots.Extra.UnlockedMask = UnlockedMask(part, slots) | SlotBit(index);
    public static void LockSlot(Def part, IBionixSlots slots, int index)
    {
        if (index <= InitialSlots(part) || GetSlot(slots, index) != null) return;
        slots.Extra.UnlockedMask = UnlockedMask(part, slots) & ~SlotBit(index);
    }
    public static int UnlockedSlots(Def part, IBionixSlots slots)
        => ActiveSlotIndices(part, slots).Count();
    public static float SlotMultiplier(IBionixSlots slots, int index)
    {
        if (slots == null) return 1f;
        var rarity = BionixSettings.Current?.RarityFor(slots.Extra.SlotRarity(index));
        return rarity != null ? 1f + rarity.Performance / 100f : Math.Max(1f, slots.Extra.SlotBoost(index));
    }
    public static Color SlotColor(IBionixSlots slots, int index)
    {
        var rarity = BionixSettings.Current?.RarityFor(slots?.Extra.SlotRarity(index));
        if (rarity != null) return rarity.Color;
        float boost = SlotMultiplier(slots, index);
        return boost >= 2f ? new Color(0.94f, 0.63f, 0.22f)
            : boost >= 1.5f ? new Color(0.68f, 0.38f, 0.82f)
            : boost > 1f ? new Color(0.28f, 0.65f, 0.87f)
            : new Color(0.27f, 0.35f, 0.39f);
    }
    public static void RollSlotQuality(IBionixSlots slots, Def part, Pawn crafter = null)
    {
        if (slots.Extra.QualityRolled) return;
        slots.Extra.QualityRolled = true;
        var settings = BionixSettings.Current;
        var qualityDef = DefDatabase<StatDef>.GetNamedSilentFail("BionixQuality");
        float quality = crafter != null && qualityDef != null ? crafter.GetStatValue(qualityDef) : 1f;
        int maximum = MaximumSlots(part);
        var available = Enumerable.Range(1, maximum).ToList();
        for (int i = 1; i <= maximum; i++)
        {
            slots.Extra.SetSlotBoost(i, 1f);
            slots.Extra.SetSlotRarity(i, null);
        }
        float chance = Math.Clamp((settings?.RareSlotChance ?? 35) * Math.Max(0f, quality), 0f, 100f);
        for (int attempt = 0; attempt < maximum && available.Count > 0; attempt++)
        {
            if (Rand.Value * 100f >= chance) continue;
            int choice = Rand.Range(0, available.Count);
            int slot = available[choice];
            available.RemoveAt(choice);
            float rarityRoll = Rand.Value * 100f;
            float cumulative = 0f;
            BionixRarity selected = settings?.Rarities?.LastOrDefault();
            foreach (var rarity in settings?.Rarities ?? BionixSettings.DefaultRarities())
            {
                cumulative += rarity.Weight;
                if (rarityRoll < cumulative) { selected = rarity; break; }
            }
            if (selected != null)
            {
                slots.Extra.SetSlotRarity(slot, selected.Id);
                slots.Extra.SetSlotBoost(slot, 1f + selected.Performance / 100f);
            }
            chance *= 1f - (settings?.RareSlotDecayPercent ?? 25) / 100f;
        }
    }

    public static IEnumerable<Hediff> Installed(Pawn pawn)
        => pawn?.health?.hediffSet?.hediffs.Where(h => h is IBionixSlots) ?? Enumerable.Empty<Hediff>();

    public static int Maximum(Pawn pawn) => pawn == null ? 0 : Snapshot(pawn).Maximum;

    public static int Used(Pawn pawn) => pawn == null ? 0 : Snapshot(pawn).Used;

    public static int CapacityFor(Def partDef, IBionixSlots slots)
    {
        int capacity = partDef.GetModExtension<BionixPartExtension>()?.baseCapacity ?? 0;
        int mask = UnlockedMask(partDef, slots);
        for (int i = 1; i <= MaximumSlots(partDef); i++)
        {
            if ((mask & SlotBit(i)) == 0) continue;
            ThingDef module = GetSlot(slots, i);
            if (module != null && CanInstall(partDef, module))
                capacity += (int)Math.Round(BonusCapacity(module, GetSlotLevel(slots, i)) * SlotMultiplier(slots, i));
        }
        return capacity;
    }

    public static float DuplicateEnergyMultiplier(int copies)
        => BionixSettings.Current?.DuplicateModulePenalty == false ? 1f
            : 1f + Math.Max(0, copies - 1) * (BionixSettings.Current?.DuplicatePenaltyPerCopy ?? 100) / 100f;

    public static int UsageFor(Def partDef, IBionixSlots slots)
    {
        int baseUse = BaseEnergy(partDef);
        int maximum = MaximumSlots(partDef);
        int mask = UnlockedMask(partDef, slots);
        float reductionPercent = 0f;
        float moduleUse = 0f;
        for (int i = 1; i <= maximum; i++)
        {
            if ((mask & SlotBit(i)) == 0) continue;
            ThingDef module = GetSlot(slots, i);
            if (module == null || !CanInstall(partDef, module)) continue;
            reductionPercent += EfficiencyReduction(module, GetSlotLevel(slots, i)) * SlotMultiplier(slots, i);
            bool counted = false;
            for (int previous = 1; previous < i; previous++)
                if ((mask & SlotBit(previous)) != 0 && GetSlot(slots, previous) == module)
                { counted = true; break; }
            if (counted) continue;
            int copies = 0;
            int groupUse = 0;
            for (int next = i; next <= maximum; next++)
                if ((mask & SlotBit(next)) != 0 && GetSlot(slots, next) == module)
                { copies++; groupUse += EnergyUse(module, GetSlotLevel(slots, next)); }
            moduleUse += groupUse * DuplicateEnergyMultiplier(copies);
        }
        return (int)Math.Round((baseUse + moduleUse) * Math.Max(0f, 1f - reductionPercent / 100f));
    }

    public static int DuplicateCount(Def partDef, IBionixSlots slots, ThingDef module)
        => module == null || BionixSettings.Current?.DuplicateModulePenalty == false ? 1
            : ActiveSlotIndices(partDef, slots).Count(i => GetSlot(slots, i) == module && CanInstall(partDef, module));

    public static int BaseEnergy(Def part)
    {
        var ext = part?.GetModExtension<BionixPartExtension>();
        return BionixSettings.Current?.BaseEnergyFor(ext?.itemDef?.defName ?? part?.defName ?? "", ext?.baseConsumption ?? 0) ?? ext?.baseConsumption ?? 0;
    }

    public static bool Overloaded(Pawn pawn) => Used(pawn) > Maximum(pawn);

    public static bool EnergyDebuff(Pawn pawn)
        => BionixSettings.Current?.NichromeEnabled != false && Overloaded(pawn) && BionixNichrome.Core(pawn) == null;

    public static float LimbEfficiency(Hediff_BionixLimb limb)
    {
        return EfficiencyFor(limb, limb.def, EnergyDebuff(limb.pawn));
    }

    public static float EfficiencyFor(IBionixSlots slots, Def part, bool overloaded)
        => (overloaded ? 0.6f : 1f + 0.01f * ActiveSlotIndices(part, slots).Sum(i =>
            CanInstall(part, GetSlot(slots, i)) ? EfficiencyBonus(GetSlot(slots, i), GetSlotLevel(slots, i)) * SlotMultiplier(slots, i) : 0f))
            * (slots is Hediff hediff ? BionixNichrome.PerformanceFactor(hediff.pawn) : 1f);

    public static int EffectiveLevel(ThingDef def, int level)
    {
        return Math.Clamp(level, 1, MaxLevel(def));
    }
    public static int MaxLevel(ThingDef def)
    {
        var ext = def?.GetModExtension<BionixModuleExtension>();
        return ext?.kind is "Work" or "System" ? BionixSettings.Current?.MaxForSpecial(def.defName) ?? 5
            : ext?.kind == "Performance" ? BionixSettings.Current?.PerformanceMaxLevel ?? 4
            : BionixSettings.Current?.MaxFor(ext?.kind) ?? 5;
    }
    public static int BonusCapacity(ThingDef def, int level = 1) => IsKind(def, "Battery") ?
        (BionixSettings.Current?.BatteryPerLevel ?? 50) * EffectiveLevel(def, level) : 0;
    public static int EfficiencyReduction(ThingDef def, int level = 1) => IsKind(def, "Efficiency") ?
        (BionixSettings.Current?.EfficiencyPerLevel ?? 10) * EffectiveLevel(def, level) : 0;
    public static int PerformanceBonus(ThingDef def, int level = 1) => IsKind(def, "Performance") ?
        (BionixSettings.Current?.PerformancePerLevel ?? 10) * EffectiveLevel(def, level) : 0;
    public static int EfficiencyBonus(ThingDef def, int level = 1) => PerformanceBonus(def, level);
    public static int EnergyUse(ThingDef def, int level = 1)
    {
        var ext = def?.GetModExtension<BionixModuleExtension>();
        if (ext == null || BionixSettings.Current?.EnabledFor(def.defName) == false) return 0;
        if (ext.kind == "Battery") return 0;
        int baseCost = ext.energyCost != 0 ? ext.energyCost : ext.energyPercent;
        if (ext.kind == "Performance" && baseCost == 0)
            baseCost = BionixSettings.Current?.PerformancePerLevel ?? 10;
        return (BionixSettings.Current?.EnergyFor(def.defName, baseCost) ?? baseCost) * EffectiveLevel(def, level);
    }

    public static IEnumerable<StatModifier> WorkStats(ThingDef def)
    {
        var ext = def?.GetModExtension<BionixModuleExtension>();
        if (ext?.kind != "Work") yield break;
        var baseStats = ext.workStats ?? new List<StatModifier>();
        foreach (var stat in baseStats) yield return stat;
        string prefix = def.defName + ".";
        foreach (var pair in BionixSettings.Current?.ModuleStatPercent ?? new Dictionary<string, float>())
        {
            if (!pair.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
            string name = pair.Key.Substring(prefix.Length);
            if (baseStats.Any(s => s.stat?.defName == name)) continue;
            StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(name);
            if (stat != null) yield return new StatModifier { stat = stat, value = pair.Value };
        }
    }

    public static float MeleePenetrationMultiplier(Pawn pawn)
    {
        if (pawn == null || EnergyDebuff(pawn)) return 1f;
        float bonus = 0f;
        foreach (var hediff in Installed(pawn))
        {
            if (hediff is not IBionixSlots slots) continue;
            foreach (int index in ActiveSlotIndices(hediff.def, slots))
            {
                ThingDef module = GetSlot(slots, index);
                if (module?.defName != "BionixModuleMeleePenetration" || !CanInstall(hediff.def, module)) continue;
                float gain = (BionixSettings.Current?.GainFor(module.defName) ?? 100) / 100f;
                float perMk = BionixSettings.Current?.StatPercentFor(module.defName,
                    "MeleeArmorPenetration", 10f * gain) ?? 10f * gain;
                bonus += perMk * EffectiveLevel(module, GetSlotLevel(slots, index))
                    * SlotMultiplier(slots, index) * BionixNichrome.PerformanceFactor(pawn) / 100f;
            }
        }
        return Math.Max(0f, 1f + bonus);
    }

    /// <summary>Put work bonuses on the installed implant so pawn stats read them directly.</summary>
    public static void PopulateWorkStatBonuses(HediffStage stage, Def host, IBionixSlots slots, bool overloaded)
    {
        var offsets = new Dictionary<StatDef, float>();
        float nichromeFactor = slots is Hediff hediff ? BionixNichrome.PerformanceFactor(hediff.pawn) : 1f;
        if (!overloaded)
            for (int index = 1; index <= MaximumSlots(host); index++)
            {
                ThingDef module = GetSlot(slots, index);
                var ext = module?.GetModExtension<BionixModuleExtension>();
                if (ext?.kind != "Work" || !CanInstall(host, module)) continue;
                int level = EffectiveLevel(module, GetSlotLevel(slots, index));
                float gain = (BionixSettings.Current?.GainFor(module.defName) ?? 100) / 100f;
                foreach (var bonus in WorkStats(module))
                {
                    if (bonus.stat == null || bonus.value == 0f) continue;
                    float perMk = BionixSettings.Current?.StatPercentFor(module.defName, bonus.stat.defName, bonus.value * gain) ?? bonus.value * gain;
                    float value = perMk * level * SlotMultiplier(slots, index) * nichromeFactor / 100f;
                    if (bonus.stat.defName == "MeleeArmorPenetration") continue;
                    StatDef effectiveStat = bonus.stat.defName == "MeleeDPS"
                        ? DefDatabase<StatDef>.GetNamedSilentFail("MeleeDamageFactor") : bonus.stat;
                    if (effectiveStat != null)
                        offsets[effectiveStat] = offsets.GetValueOrDefault(effectiveStat) + value;
                }
                if (ext.armorPercent > 0f)
                    foreach (string name in new[] { "ArmorRating_Sharp", "ArmorRating_Blunt" })
                    {
                        StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(name);
                        if (stat != null) offsets[stat] = offsets.GetValueOrDefault(stat)
                            + (BionixSettings.Current?.StatPercentFor(module.defName, "Armor", ext.armorPercent * gain) ?? ext.armorPercent * gain)
                            * level * SlotMultiplier(slots, index) * nichromeFactor / 100f;
                    }
            }
        stage.statFactors = offsets.Where(pair => pair.Key.defaultBaseValue > 0f
            || pair.Key.defName is "CookSpeed" or "MeleeDodgeChance" or "ShootingAccuracyPawn"
                or "MeleeHitChance")
            .Select(pair => new StatModifier { stat = pair.Key, value = 1f + pair.Value }).ToList();
        stage.statOffsets = offsets.Where(pair => pair.Key.defaultBaseValue <= 0f
            && pair.Key.defName is not ("CookSpeed" or "MeleeDodgeChance" or "ShootingAccuracyPawn"
                or "MeleeHitChance"))
            .Select(pair => new StatModifier { stat = pair.Key, value = pair.Value }).ToList();
    }

    public static float SystemEffectPercent(ThingDef module, int level)
    {
        var ext = module?.GetModExtension<BionixModuleExtension>();
        if (ext?.kind != "System") return 0f;
        float perMk = BionixSettings.Current?.StatPercentFor(module.defName, "System", ext.systemPercentPerMk)
            ?? ext.systemPercentPerMk;
        return perMk * EffectiveLevel(module, level);
    }

    public static string SystemEffectLabel(string effect) => effect switch
    {
        "GlobalEnergy" => "BionixSystemGlobalEnergy".Translate(),
        "NichromeUse" => "BionixSystemNichromeUse".Translate(),
        "Margin" => "BionixSystemMargin".Translate(),
        "PsychoRisk" => "BionixSystemPsychoRisk".Translate(),
        _ => effect ?? ""
    };

    public static string SystemEffectValue(string effect, float amount)
        => effect == "Margin" ? $"−{amount:0.##} points" : $"−{amount:0.##}%";

    public static string ModuleDescription(ThingDef def, int level = 1, bool compact = false,
        float energyMultiplier = 1f, float statMultiplier = 1f)
    {
        var extension = def?.GetModExtension<BionixModuleExtension>();
        if (extension == null) return "";
        level = EffectiveLevel(def, level);
        if ((extension.kind == "Efficiency" && (BionixSettings.Current?.EfficiencyPerLevel ?? 10) == 0)
            || (extension.kind == "Performance" && (BionixSettings.Current?.PerformancePerLevel ?? 10) == 0)
            || (extension.kind == "Battery" && (BionixSettings.Current?.BatteryPerLevel ?? 100) == 0))
            return "BionixNoEffect".Translate();
        string description = extension.kind switch
        {
            "Efficiency" => $"{"BionixEfficiencyReduction".Translate()}: −{EfficiencyReduction(def, level) * statMultiplier:0.##}%",
            "Performance" => $"{"BionixPerformanceBonus".Translate()}: +{PerformanceBonus(def, level) * statMultiplier:0.##}%\n{"BionixTotalUse".Translate()}: +{EnergyUse(def, level) * energyMultiplier:0.##}",
            "Battery" => $"{"BionixEnergyMax".Translate()}: +{BonusCapacity(def, level) * statMultiplier:0.##}\n{"BionixTotalUse".Translate()}: 0",
            "System" => $"{SystemEffectLabel(extension.systemEffect)}: {SystemEffectValue(extension.systemEffect, SystemEffectPercent(def, level) * statMultiplier)}",
            "Work" => WorkDescription(def, level, compact, energyMultiplier, statMultiplier),
            "Special" => SpecialModuleDescription(extension, compact),
            _ => def.description
        };
        if (extension.kind is "Efficiency" or "Battery" or "System" && EnergyUse(def, level) > 0)
            description += $"\n{"BionixTotalUse".Translate()}: +{EnergyUse(def, level) * energyMultiplier:0.##}";
        if (extension.kind == "Work") return description;
        string configuredParts = BionixSettings.Current?.AllowedPartsFor(def.defName, extension.allowedParts);
        if (configuredParts == null && !extension.coreOnly) return description + "\nCompatible parts: All";
        string hosts = configuredParts ?? "BionixCore";
        hosts = string.Join(", ", hosts.Split(',').Select(name => DefDatabase<ThingDef>.GetNamedSilentFail(name)?.LabelCap.ToString() ?? name));
        return description + "\nCompatible parts: " + hosts;
    }

    private static string WorkDescription(ThingDef def, int level, bool compact, float energyMultiplier, float statMultiplier)
    {
        var ext = def.GetModExtension<BionixModuleExtension>();
        level = EffectiveLevel(def, level);
        float gain = (BionixSettings.Current?.GainFor(def.defName) ?? 100) / 100f;
        var lines = WorkStats(def).Where(s => s.value != 0).Select(s => $"{s.stat.LabelCap} : {(BionixSettings.Current?.StatPercentFor(def.defName, s.stat.defName, s.value * gain) ?? s.value * gain) * level * statMultiplier:+0.##;-0.##}%").ToList();
        if (ext.capacity != null)
            foreach (var cap in ext.capacity.Split(','))
                lines.Add($"{DefDatabase<PawnCapacityDef>.GetNamedSilentFail(cap)?.LabelCap.ToString() ?? cap} : +{(BionixSettings.Current?.CapacityPercentFor(def.defName, cap, ext.capacityPercent * gain) ?? ext.capacityPercent * gain) * level * statMultiplier:0.##}%");
        if (ext.painReductionPercent > 0) lines.Add($"Pain : −{(BionixSettings.Current?.StatPercentFor(def.defName, "Pain", ext.painReductionPercent * gain) ?? ext.painReductionPercent * gain) * level * statMultiplier:0.##}%");
        if (ext.armorPercent > 0) { lines.Add($"{DefDatabase<StatDef>.GetNamed("ArmorRating_Sharp").LabelCap} : +{(BionixSettings.Current?.StatPercentFor(def.defName, "Armor", ext.armorPercent * gain) ?? ext.armorPercent * gain) * level * statMultiplier:0.##}%"); lines.Add($"{DefDatabase<StatDef>.GetNamed("ArmorRating_Blunt").LabelCap} : +{(BionixSettings.Current?.StatPercentFor(def.defName, "Armor", ext.armorPercent * gain) ?? ext.armorPercent * gain) * level * statMultiplier:0.##}%"); }
        if (!compact) lines.Add($"{"BionixTotalUse".Translate()}: +{EnergyUse(def, level) * energyMultiplier:0.##}");
        if (!compact) lines.Add("Compatible parts: " + string.Join(", ", BionixSettings.Current?.AllowedPartsFor(def.defName, ext.allowedParts)?.Split(',').Select(name => DefDatabase<ThingDef>.GetNamedSilentFail(name)?.LabelCap.ToString() ?? name) ?? Enumerable.Empty<string>()));
        return string.Join("\n", lines);
    }

    private static StatDrawEntry Entry(string name, string value, int priority)
        => new StatDrawEntry(DefDatabase<StatCategoryDef>.GetNamed("BionixModuleStats"), name, value, "", priority);

    /// <summary>Separate rows in the normal RimWorld info card, with one energy row.</summary>
    public static IEnumerable<StatDrawEntry> ModuleStatEntries(ThingDef def, int level)
    {
        var ext = def.GetModExtension<BionixModuleExtension>();
        if (ext == null) yield break;
        level = EffectiveLevel(def, level);
        float gain = (BionixSettings.Current?.GainFor(def.defName) ?? 100) / 100f;
        if (ext.kind == "Work")
        {
            foreach (var stat in WorkStats(def))
                if (stat.value != 0) yield return Entry(stat.stat.LabelCap.ToString(), $"{(BionixSettings.Current?.StatPercentFor(def.defName, stat.stat.defName, stat.value * gain) ?? stat.value * gain) * level:+0.##;-0.##}%", 990);
            if (ext.capacity != null)
                foreach (var cap in ext.capacity.Split(','))
                    yield return Entry(DefDatabase<PawnCapacityDef>.GetNamedSilentFail(cap)?.LabelCap.ToString() ?? cap,
                        $"+{(BionixSettings.Current?.CapacityPercentFor(def.defName, cap, ext.capacityPercent * gain) ?? ext.capacityPercent * gain) * level:0.##}%", 980);
            if (ext.painReductionPercent > 0) yield return Entry("Pain", $"−{(BionixSettings.Current?.StatPercentFor(def.defName, "Pain", ext.painReductionPercent * gain) ?? ext.painReductionPercent * gain) * level:0.##}%", 980);
            if (ext.armorPercent > 0) { yield return Entry(DefDatabase<StatDef>.GetNamed("ArmorRating_Sharp").LabelCap.ToString(), $"+{(BionixSettings.Current?.StatPercentFor(def.defName, "Armor", ext.armorPercent * gain) ?? ext.armorPercent * gain) * level:0.##}%", 980); yield return Entry(DefDatabase<StatDef>.GetNamed("ArmorRating_Blunt").LabelCap.ToString(), $"+{(BionixSettings.Current?.StatPercentFor(def.defName, "Armor", ext.armorPercent * gain) ?? ext.armorPercent * gain) * level:0.##}%", 980); }
            yield return Entry("BionixTotalUse".Translate(), $"+{EnergyUse(def, level)}", 970);
        }
        else if (ext.kind == "Efficiency")
        {
            yield return Entry("BionixEfficiencyReduction".Translate(), $"−{EfficiencyReduction(def, level)}%", 990);
            if (EnergyUse(def, level) > 0) yield return Entry("BionixTotalUse".Translate(), $"+{EnergyUse(def, level)}", 980);
        }
        else if (ext.kind == "Performance")
        {
            yield return Entry("BionixPerformanceBonus".Translate(), $"+{PerformanceBonus(def, level)}%", 990);
            yield return Entry("BionixTotalUse".Translate(), $"+{EnergyUse(def, level)}", 980);
        }
        else if (ext.kind == "Battery")
        {
            yield return Entry("BionixEnergyMax".Translate(), $"+{BonusCapacity(def, level)}", 990);
            yield return Entry("BionixTotalUse".Translate(), "0", 980);
        }
        else if (ext.kind == "System")
        {
            yield return Entry(SystemEffectLabel(ext.systemEffect), SystemEffectValue(ext.systemEffect, SystemEffectPercent(def, level)), 990);
            yield return Entry("BionixTotalUse".Translate(), $"+{EnergyUse(def, level)}", 980);
        }
        string allowed = BionixSettings.Current?.AllowedPartsFor(def.defName, ext.allowedParts);
        yield return Entry("Compatible parts", allowed == null && !ext.coreOnly ? "All" :
            string.Join(", ", (allowed ?? "BionixCore").Split(',').Select(name => DefDatabase<ThingDef>.GetNamedSilentFail(name)?.LabelCap.ToString() ?? name)), 960);
    }

    public static IEnumerable<StatDrawEntry> PartStatEntries(ThingDef part, IBionixSlots slots)
    {
        if (part == null) yield break;
        foreach (string line in StatsDescription(part, slots).Split('\n'))
        {
            int colon = line.IndexOf(':');
            if (colon > 0) yield return Entry(line.Substring(0, colon), line.Substring(colon + 1).Trim(), 1000);
        }
        yield return Entry("BionixUnlockedSlots".Translate(), $"{UnlockedSlots(part, slots)} / {MaximumSlots(part)}", 900);
        foreach (int i in Enumerable.Range(1, MaximumSlots(part)))
            yield return Entry($"{"BionixSlot".Translate()} {i}",
                IsSlotUnlocked(part, slots, i)
                    ? (GetSlot(slots, i)?.LabelCap.ToString() ?? "BionixEmptySlot".Translate())
                    : "BionixLockedSlot".Translate(), 890 - i);
    }

    private static string SpecialModuleDescription(BionixModuleExtension extension, bool compact)
    {
        var source = extension.sourceHediff;
        if (source == null) return "";
        var stage = source.stages?.FirstOrDefault();
        float scale = SpecialScale(extension);
        var lines = new List<string>();
        if (extension.efficiencyBonus != 0)
            lines.Add($"+{extension.efficiencyBonus}% {"BionixPerformanceBonus".Translate()}");
        if (stage?.statOffsets != null)
            lines.AddRange(stage.statOffsets.Where(s => s.value != 0).Select(s => $"{s.value * scale:+0.##;-0.##} {s.stat.LabelCap}"));
        if (stage?.statFactors != null)
            lines.AddRange(stage.statFactors.Where(s => s.value != 1).Select(s => $"{(ScaledFactor(s.value, scale) - 1f) * 100f:+0.##;-0.##}% {s.stat.LabelCap}"));
        if (stage?.capMods != null)
            lines.AddRange(stage.capMods.Where(c => c.offset != 0).Select(c => $"{c.offset * scale * 100f:+0.##;-0.##}% {c.capacity.LabelCap}"));
        if (stage?.makeImmuneTo != null)
            lines.AddRange(stage.makeImmuneTo.Select(d => $"{"BionixImmunity".Translate()}: {d.LabelCap}"));
        if (stage != null && stage.hungerRateFactor != 1f)
            lines.Add($"{(ScaledFactor(stage.hungerRateFactor, scale, 0.01f) - 1f) * 100f:+0.##;-0.##}% {"BionixHunger".Translate()}");
        if (stage != null && stage.foodPoisoningChanceFactor != 1f)
            lines.Add($"{(ScaledFactor(stage.foodPoisoningChanceFactor, scale) - 1f) * 100f:+0.##;-0.##}% {"BionixFoodPoisoning".Translate()}");
        if (stage != null && stage.naturalHealingFactor > 0f)
            lines.Add($"{(stage.naturalHealingFactor - 1f) * scale * 100f:+0.##;-0.##}% {"BionixHealing".Translate()}");
        if (stage != null && stage.totalBleedFactor != 1f)
            lines.Add($"{(ScaledFactor(stage.totalBleedFactor, scale) - 1f) * 100f:+0.##;-0.##}% {"BionixBleeding".Translate()}");
        if (source.abilities != null)
            lines.AddRange(source.abilities.Select(a => a.LabelCap.ToString()));
        if (source.comps != null)
            foreach (var giver in source.comps.OfType<HediffCompProperties_VerbGiver>())
                if (giver.tools != null)
                    lines.AddRange(giver.tools.Select(t => $"{t.LabelCap}: {t.power:0.##} {"BionixMeleeDamage".Translate()}"));
        return lines.Count > 0 ? string.Join("\n", lines) : compact ? source.LabelCap.ToString() : source.description;
    }

    public static float SpecialScale(BionixModuleExtension extension)
        => extension.hasMk ? extension.level * (BionixSettings.Current?.GainFor(extension.sourceHediff?.defName ?? "") ?? 100) / 100f : 1f;

    public static float ScaledFactor(float original, float scale, float minimum = 0f)
        => Math.Max(minimum, 1f + (original - 1f) * scale);
    public static bool CanInstall(Def part, ThingDef module)
    {
        var extension = module?.GetModExtension<BionixModuleExtension>();
        if (extension == null) return true;
        if (BionixSettings.Current?.EnabledFor(module.defName) == false) return false;
        var target = part?.GetModExtension<BionixPartExtension>();
        int maxLevel = extension.kind == "Work" && extension.hasMk
            ? BionixSettings.Current?.MaxForSpecial(module.defName) ?? 5
            : extension.kind == "Special" && extension.hasMk
            ? BionixSettings.Current?.MaxForSpecial(extension.sourceHediff?.defName ?? "") ?? 3
            : MaxLevel(module);
        if (extension.level > maxLevel) return false;
        string allowed = BionixSettings.Current?.AllowedPartsFor(module.defName, extension.allowedParts);
        if (allowed != null) return ContainsAllowedPart(allowed, target?.itemDef?.defName);
        // Generated alien parts accept universal efficiency modules. Other modules
        // require an explicit stat match added by the alien-race XML patch.
        if (target?.itemDef?.defName?.StartsWith("BionixAlien", StringComparison.Ordinal) == true
            && extension.kind is "Efficiency" or "Performance") return true;
        if (extension.allowedPart != null) return target?.itemDef?.defName == extension.allowedPart;
        if (target?.allowGenericModules == false) return false;
        return extension.coreOnly ? (target?.baseCapacity ?? 0) > 0 : (target?.baseConsumption ?? 0) > 0;
    }

    private static bool ContainsAllowedPart(string allowed, string partName)
    {
        if (partName == null) return false;
        // Compare whole comma-delimited names without allocating a new string array.
        for (int start = 0; start < allowed.Length;)
        {
            int end = allowed.IndexOf(',', start);
            if (end < 0) end = allowed.Length;
            if (end - start == partName.Length
                && string.CompareOrdinal(allowed, start, partName, 0, partName.Length) == 0) return true;
            start = end + 1;
        }
        return false;
    }
    private static bool IsKind(ThingDef def, string kind)
    {
        var extension = def?.GetModExtension<BionixModuleExtension>();
        return extension?.kind == kind && BionixSettings.Current?.EnabledFor(def.defName) != false
            && extension.level <= MaxLevel(def);
    }

    public static string SlotsDescription(IBionixSlots slots, Def part = null, bool includeLocked = true)
    {
        var indices = includeLocked ? Enumerable.Range(1, MaximumSlots(part)) : ActiveSlotIndices(part, slots);
        return string.Join("\n", indices.Select(i =>
        {
            ThingDef module = GetSlot(slots, i);
            string value = !IsSlotUnlocked(part, slots, i) ? "BionixLockedSlot".Translate().ToString()
                : module?.label ?? "BionixEmptySlot".Translate().ToString();
            string mk = module?.GetModExtension<BionixModuleExtension>()?.hasMk == true ? $" Mk.{GetSlotLevel(slots, i)}" : "";
            string boost = SlotMultiplier(slots, i) > 1f ? $" ×{SlotMultiplier(slots, i):0.##}" : "";
            return $"{"BionixSlot".Translate()} {i}: {value}{mk}{boost}";
        }));
    }

    public static string StatsDescription(Def partDef, IBionixSlots slots, bool overloaded = false, bool includeCapacity = true)
    {
        float performance = ActiveSlotIndices(partDef, slots).Sum(i => CanInstall(partDef, GetSlot(slots, i))
            ? PerformanceBonus(GetSlot(slots, i), GetSlotLevel(slots, i)) * SlotMultiplier(slots, i) : 0f);
        int battery = ActiveSlotIndices(partDef, slots).Sum(i => CanInstall(partDef, GetSlot(slots, i))
            ? (int)Math.Round(BonusCapacity(GetSlot(slots, i), GetSlotLevel(slots, i)) * SlotMultiplier(slots, i)) : 0);
        int baseUse = BaseEnergy(partDef);
        int baseCapacity = partDef.GetModExtension<BionixPartExtension>()?.baseCapacity ?? 0;
        var lines = new List<string>();
        if (battery > 0 && includeCapacity)
            lines.Add($"{"BionixTotalUse".Translate()} / {"BionixEnergyMax".Translate()}: {UsageFor(partDef, slots)} / {CapacityFor(partDef, slots)}");
        else lines.Add($"{"BionixTotalUse".Translate()}: {UsageFor(partDef, slots)}");
        if (baseCapacity > 0 && includeCapacity && battery == 0)
            lines.Add($"{"BionixEnergyMax".Translate()}: {CapacityFor(partDef, slots)}");
        if (performance != 0) lines.Add($"{"BionixPerformanceBonus".Translate()}: {performance:+0.##;-0.##}%");
        if (battery > 0) lines.Add($"{"BionixEnergyMax".Translate()}: +{battery}");
        float reduction = ActiveSlotIndices(partDef, slots).Sum(i => CanInstall(partDef, GetSlot(slots, i))
            ? EfficiencyReduction(GetSlot(slots, i), GetSlotLevel(slots, i)) * SlotMultiplier(slots, i) : 0f);
        if (reduction > 0) lines.Add($"{"BionixEfficiencyReduction".Translate()}: −{reduction:0.##}%");
        foreach (int i in ActiveSlotIndices(partDef, slots))
        {
            ThingDef system = GetSlot(slots, i);
            var systemExt = system?.GetModExtension<BionixModuleExtension>();
            if (systemExt?.kind == "System" && CanInstall(partDef, system))
                lines.Add($"{SystemEffectLabel(systemExt.systemEffect)}: {SystemEffectValue(systemExt.systemEffect, SystemEffectPercent(system, GetSlotLevel(slots, i)) * SlotMultiplier(slots, i))}");
        }
        var totals = new Dictionary<string, float>();
            foreach (int i in ActiveSlotIndices(partDef, slots))
            {
                var module = GetSlot(slots, i);
                var ext = module?.GetModExtension<BionixModuleExtension>();
                if (ext?.kind != "Work" || !CanInstall(partDef, module)) continue;
                foreach (var stat in WorkStats(module))
                    if (stat.stat != null && stat.value != 0f)
                    {
                        string name = stat.stat.LabelCap.ToString();
                        float perMk = BionixSettings.Current?.StatPercentFor(module.defName, stat.stat.defName,
                            stat.value * (BionixSettings.Current?.GainFor(module.defName) ?? 100) / 100f) ?? stat.value;
                        totals[name] = totals.GetValueOrDefault(name) + perMk * EffectiveLevel(module, GetSlotLevel(slots, i)) * SlotMultiplier(slots, i);
                    }
                if (ext.capacity != null)
                    foreach (string cap in ext.capacity.Split(','))
                    {
                        string name = DefDatabase<PawnCapacityDef>.GetNamedSilentFail(cap)?.LabelCap.ToString() ?? cap;
                        totals[name] = totals.GetValueOrDefault(name) + (BionixSettings.Current?.CapacityPercentFor(module.defName, cap, ext.capacityPercent * (BionixSettings.Current?.GainFor(module.defName) ?? 100) / 100f) ?? ext.capacityPercent) * EffectiveLevel(module, GetSlotLevel(slots, i)) * SlotMultiplier(slots, i);
                    }
                if (ext.painReductionPercent > 0f) totals["Pain"] = totals.GetValueOrDefault("Pain") - (BionixSettings.Current?.StatPercentFor(module.defName, "Pain", ext.painReductionPercent * (BionixSettings.Current?.GainFor(module.defName) ?? 100) / 100f) ?? ext.painReductionPercent) * EffectiveLevel(module, GetSlotLevel(slots, i)) * SlotMultiplier(slots, i);
                if (ext.armorPercent > 0f)
                    foreach (string name in new[] { "ArmorRating_Sharp", "ArmorRating_Blunt" })
                    {
                        string label = DefDatabase<StatDef>.GetNamedSilentFail(name)?.LabelCap.ToString() ?? name;
                        totals[label] = totals.GetValueOrDefault(label) + (BionixSettings.Current?.StatPercentFor(module.defName, "Armor", ext.armorPercent * (BionixSettings.Current?.GainFor(module.defName) ?? 100) / 100f) ?? ext.armorPercent) * EffectiveLevel(module, GetSlotLevel(slots, i)) * SlotMultiplier(slots, i);
                    }
            }
        lines.AddRange(totals.Where(p => p.Value != 0f).Select(p => $"{p.Key}: {p.Value:+0.##;-0.##}%"));
        return string.Join("\n", lines);
    }

    /// <summary>Compact live summary for the Health tab, using the pawn's actual energy state.</summary>
    public static string InstalledDescription(Hediff hediff)
    {
        if (hediff is not IBionixSlots slots) return "";
        bool overloaded = EnergyDebuff(hediff.pawn);
        var lines = new List<string> { StatsDescription(hediff.def, slots) };
        if (overloaded)
            lines.Add("<color=#FF5555>" + "BionixNotEnoughEnergy".Translate() + "</color>");
        lines.Add("");
        lines.Add($"{"BionixUnlockedSlots".Translate()}: {UnlockedSlots(hediff.def, slots)} / {MaximumSlots(hediff.def)}");
        lines.Add(SlotsDescription(slots, hediff.def));
        return string.Join("\n", lines);
    }

    public static ThingDef GetSlot(IBionixSlots slots, int index) => index switch
    { 1 => slots.Slot1, 2 => slots.Slot2, _ => slots.Extra.Get(index) };
    public static int GetSlotLevel(IBionixSlots slots, int index) => index switch
    { 1 => slots.Slot1Level, 2 => slots.Slot2Level, _ => slots.Extra.Level(index) };
    public static void SetSlotLevel(IBionixSlots slots, int index, int level)
    { if (index == 1) slots.Slot1Level = level; else if (index == 2) slots.Slot2Level = level; else slots.Extra.SetLevel(index, level); }
    public static void SetSlot(IBionixSlots slots, int index, ThingDef value)
    {
        if (index == 1) slots.Slot1 = value;
        else if (index == 2) slots.Slot2 = value;
        else slots.Extra.Set(index, value);
    }
    public static void CopySlots(IBionixSlots source, IBionixSlots target)
    {
        target.Slot1 = source.Slot1; target.Slot2 = source.Slot2;
        target.Slot1Level = source.Slot1Level; target.Slot2Level = source.Slot2Level;
        target.Extra = source.Extra.Copy();
    }

    public static void NotifyChanged(Pawn pawn)
    {
        if (pawn == null) return;
        var state = State(pawn);
        state.Revision++;
        state.HealthCount = -1;
        SyncEffects(pawn);
        foreach (var hediff in Installed(pawn)) pawn.health.Notify_HediffChanged(hediff);
    }

    /// <summary>Keeps special add-on effects attached to their Bionix host, unless energy is insufficient.</summary>
    public static void SyncEffects(Pawn pawn)
    {
        if (pawn?.health == null) return;
        var state = State(pawn);
        int now = Find.TickManager?.TicksGame ?? 0;
        int healthCount = pawn.health.hediffSet.hediffs.Count;
        if (state.LastSyncRevision == state.Revision && state.LastSyncHealthCount == healthCount
            && now - state.LastSyncTick < 2500) return;
        var desired = new HashSet<(HediffDef effect, BodyPartRecord part)>();
        if (!EnergyDebuff(pawn))
            foreach (var implant in Installed(pawn))
            {
                var slots = (IBionixSlots)implant;
                foreach (var module in ActiveSlotIndices(implant.def, slots).Select(i => GetSlot(slots, i)))
                {
                    var effect = module?.GetModExtension<BionixModuleExtension>()?.effectHediff;
                    if (effect != null && CanInstall(implant.def, module)) desired.Add((effect, implant.Part));
                }
            }
        foreach (var active in pawn.health.hediffSet.hediffs.Where(h => h is Hediff_BionixEffect or Hediff_BionixWorkEffect).ToList())
            if (!desired.Contains((active.def, active.Part)))
            {
                RemoveVanillaLinkedEffect(pawn, active);
                pawn.health.RemoveHediff(active);
            }
        foreach (var target in desired)
            if (!pawn.health.hediffSet.hediffs.Any(h => h.def == target.effect && h.Part == target.part))
                pawn.health.AddHediff(target.effect, target.part);
        foreach (var active in pawn.health.hediffSet.hediffs.Where(h => h is Hediff_BionixEffect).ToList())
        {
            var source = active.def.GetModExtension<BionixSpecialEffectExtension>()?.source;
            // Love enhancer is detected by its exact vanilla defName in game code.
            if (source?.defName == "LoveEnhancer" && !pawn.health.hediffSet.hediffs.Any(h => h.def == source && h.Part == active.Part))
                pawn.health.AddHediff(source, active.Part);
        }
        state.LastSyncRevision = state.Revision;
        state.LastSyncTick = now;
        state.LastSyncHealthCount = pawn.health.hediffSet.hediffs.Count;
    }

    private static void RemoveVanillaLinkedEffect(Pawn pawn, Hediff marker)
    {
        var source = marker.def.GetModExtension<BionixSpecialEffectExtension>()?.source;
        if (source?.defName != "LoveEnhancer") return;
        var original = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == source && h.Part == marker.Part);
        if (original != null) pawn.health.RemoveHediff(original);
    }
}

