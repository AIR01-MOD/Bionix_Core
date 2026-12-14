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

/// <summary>Hidden hediff holding the stage and comp effects copied from an official special implant.</summary>
public sealed class Hediff_BionixEffect : HediffWithComps
{
    private static readonly MethodInfo CloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
    private HediffStage scaledStage;
    private HediffStage cachedSource;
    private float lastScale = -1f;
    public override bool Visible => false;

    public override HediffStage CurStage
    {
        get
        {
            var source = base.CurStage;
            var ext = def.GetModExtension<BionixSpecialEffectExtension>();
            if (source == null || ext == null || ext.level <= 0) return source;
            float scale = ext.level * (BionixSettings.Current?.GainFor(ext.source?.defName ?? "") ?? 100)
                * BionixNichrome.PerformanceFactor(pawn) / 100f;
            if (Math.Abs(scale - 1f) < 0.0001f) return source;
            if (scaledStage != null && cachedSource == source && Math.Abs(scale - lastScale) < 0.0001f) return scaledStage;
            if (scaledStage == null || cachedSource != source)
            {
                // Own the stage and its modifier lists; never mutate the shared HediffDef.
                scaledStage = (HediffStage)CloneMethod.Invoke(source, null);
                scaledStage.statOffsets = source.statOffsets?.Select(s => new StatModifier { stat = s.stat }).ToList();
                scaledStage.statFactors = source.statFactors?.Select(s => new StatModifier { stat = s.stat }).ToList();
                scaledStage.capMods = source.capMods?.Select(c => new PawnCapacityModifier
                {
                    capacity = c.capacity, setMax = c.setMax, statFactorMod = c.statFactorMod,
                    setMaxCurveOverride = c.setMaxCurveOverride, setMaxCurveEvaluateStat = c.setMaxCurveEvaluateStat
                }).ToList();
                cachedSource = source;
            }
            if (source.statOffsets != null)
                for (int i = 0; i < source.statOffsets.Count; i++)
                    scaledStage.statOffsets[i].value = source.statOffsets[i].value * scale;
            if (source.statFactors != null)
                for (int i = 0; i < source.statFactors.Count; i++)
                    scaledStage.statFactors[i].value = BionixMath.ScaledFactor(source.statFactors[i].value, scale);
            if (source.capMods != null)
                for (int i = 0; i < source.capMods.Count; i++)
                {
                    scaledStage.capMods[i].offset = source.capMods[i].offset * scale;
                    scaledStage.capMods[i].postFactor = BionixMath.ScaledFactor(source.capMods[i].postFactor, scale);
                }
            scaledStage.hungerRateFactor = BionixMath.ScaledFactor(source.hungerRateFactor, scale, 0.01f);
            scaledStage.foodPoisoningChanceFactor = BionixMath.ScaledFactor(source.foodPoisoningChanceFactor, scale);
            scaledStage.naturalHealingFactor = source.naturalHealingFactor < 0f ? source.naturalHealingFactor : BionixMath.ScaledFactor(source.naturalHealingFactor, scale);
            scaledStage.totalBleedFactor = BionixMath.ScaledFactor(source.totalBleedFactor, scale);
            lastScale = scale;
            return scaledStage;
        }
    }
}

/// <summary>Applies the selected item's Mk and balance settings to its host pawn.</summary>
public sealed class Hediff_BionixWorkEffect : HediffWithComps
{
    private readonly HediffStage stage = new HediffStage { becomeVisible = false };
    private bool capacityInitialized;
    private string[] capacityNames;
    private List<PawnCapacityModifier> capacityModifiers;
    private int lastPawnRevision = -1;
    private int lastBalanceRevision = -1;
    private float lastNichromeFactor = -1f;
    private int lastCheckTick = -2500;
    public override bool Visible => false;
    public override HediffStage CurStage
    {
        get
        {
            int pawnRevision = BionixMath.PawnRevision(pawn);
            float nichromeFactor = BionixNichrome.PerformanceFactor(pawn);
            int now = Find.TickManager?.TicksGame ?? 0;
            if (lastPawnRevision == pawnRevision && lastBalanceRevision == BionixSettings.BalanceRevision
                && Math.Abs(lastNichromeFactor - nichromeFactor) < 0.0001f
                && now - lastCheckTick < 2500) return stage;
            var module = def.GetModExtension<BionixWorkEffectExtension>()?.module;
            var ext = module?.GetModExtension<BionixModuleExtension>();
            var hostHediff = BionixMath.Installed(pawn).FirstOrDefault(h => h.Part == Part && h is IBionixSlots slots
                && BionixMath.ActiveSlotIndices(h.def, slots).Any(i => BionixMath.GetSlot(slots, i) == module));
            var host = hostHediff as IBionixSlots;
            float levels = host == null ? 0f : BionixMath.ActiveSlotIndices(hostHediff.def, host)
                .Where(i => BionixMath.GetSlot(host, i) == module)
                .Sum(i => BionixMath.EffectiveLevel(module, BionixMath.GetSlotLevel(host, i)) * BionixMath.SlotMultiplier(host, i));
            levels *= nichromeFactor;
            float balance = (BionixSettings.Current?.GainFor(module?.defName ?? "") ?? 100) / 100f;
            // Work stats are carried by the visible host implant. Keep this marker for
            // capacity and pain effects only, so the pawn never receives a double bonus.
            stage.statFactors = null;
            stage.statOffsets = null;
            if (!capacityInitialized)
            {
                capacityNames = ext?.capacity?.Split(',');
                capacityModifiers = capacityNames?.Select(name => new PawnCapacityModifier
                    { capacity = DefDatabase<PawnCapacityDef>.GetNamedSilentFail(name) }).ToList();
                capacityInitialized = true;
            }
            if (capacityModifiers != null)
                for (int i = 0; i < capacityModifiers.Count; i++)
                    capacityModifiers[i].offset = (BionixSettings.Current?.CapacityPercentFor(module.defName,
                        capacityNames[i], ext.capacityPercent * balance) ?? ext.capacityPercent * balance) * levels / 100f;
            stage.capMods = capacityModifiers;
            stage.painFactor = Math.Max(0.01f, 1f - (BionixSettings.Current?.StatPercentFor(module?.defName ?? "", "Pain", (ext?.painReductionPercent ?? 0f) * balance) ?? (ext?.painReductionPercent ?? 0f) * balance) * levels / 100f);
            lastPawnRevision = pawnRevision;
            lastBalanceRevision = BionixSettings.BalanceRevision;
            lastNichromeFactor = nichromeFactor;
            lastCheckTick = now;
            return stage;
        }
    }
}
