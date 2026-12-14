using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Bionix.Core;

public sealed class BionixNichromeDose : IExposable
{
    public string Kind;
    public int ExpiresAt;
    public void ExposeData()
    {
        Scribe_Values.Look(ref Kind, "kind");
        Scribe_Values.Look(ref ExpiresAt, "expiresAt");
    }
}

public static class BionixNichrome
{
    public static Hediff_BionixCore Core(Pawn pawn)
        => BionixMath.Core(pawn);

    public static float Capacity => BionixSettings.Current?.NichromeCapacity ?? 100f;

    public static float DailyConsumption(Pawn pawn)
    {
        var (parts, modules) = BionixMath.ImplantCounts(pawn);
        return DailyConsumption(parts, modules) * Math.Max(0f,
            1f - BionixMath.SystemModulePercent(pawn, "NichromeUse") / 100f);
    }

    public static float DailyConsumption(int parts, int modules)
        => parts * (BionixSettings.Current?.NichromePerPartPerDay ?? 2)
            + modules * (BionixSettings.Current?.NichromePerModulePerDay ?? 1);

    public static int OverloadMultiplier(int used, int maximum)
    {
        if (used <= maximum) return 1;
        if (maximum <= 0) return 4;
        int extraThresholds = Math.Min(20, (used - 1) / maximum);
        return 1 << Math.Min(extraThresholds + 1, 20);
    }

    public static int OverloadTier(int used, int maximum)
        => used <= maximum ? 0 : maximum <= 0 ? 1 : Math.Min(20, used / maximum);

    private static BionixNichromeDose ActiveDose(Hediff_BionixCore core)
    {
        int now = Find.TickManager?.TicksGame ?? 0;
        BionixNichromeDose latest = null;
        if (core?.NichromeDoses == null) return null;
        foreach (var dose in core.NichromeDoses)
            if (dose != null && dose.ExpiresAt > now && (latest == null || dose.ExpiresAt >= latest.ExpiresAt))
                latest = dose;
        return latest;
    }

    public static (int low, int high) Margins(Pawn pawn)
    {
        var core = Core(pawn);
        int tier = OverloadTier(BionixMath.Used(pawn), BionixMath.Maximum(pawn));
        string kind = ActiveDose(core)?.Kind;
        int shift = kind == "Raw" ? 20 : kind == "Cut" ? 10 : 0;
        int moduleShift = (int)Math.Round(BionixMath.SystemModulePercent(pawn, "Margin"));
        return Margins(BionixSettings.Current?.NichromeLowMargin ?? 30,
            BionixSettings.Current?.NichromeHighMargin ?? 70, tier, shift, moduleShift);
    }

    public static (int low, int high) Margins(int baseLow, int baseHigh, int tier, int shift, int moduleShift = 0)
    {
        int low = Math.Clamp(baseLow + tier * 10 + shift - moduleShift, 0, 100);
        int high = Math.Clamp(baseHigh - tier * 10 - shift - moduleShift, 0, 100);
        if (low > high) low = 0;
        return (low, high);
    }

    public static float BerserkChance(Pawn pawn)
    {
        var core = Core(pawn);
        int rawBonus = ActiveDose(core)?.Kind == "Raw" ? 20 : 0;
        float chance = Math.Clamp((BionixSettings.Current?.NichromeBerserkChance ?? 10)
            + OverloadTier(BionixMath.Used(pawn), BionixMath.Maximum(pawn)) * 10 + rawBonus, 0, 100);
        return chance * Math.Max(0f, 1f - BionixMath.SystemModulePercent(pawn, "PsychoRisk") / 100f) / 100f;
    }

    public static bool StartCrisis(Pawn pawn, bool forced = false)
    {
        if (!forced && BionixSettings.Current?.NichromeCrisisEnabled == false) return false;
        if (pawn?.mindState?.mentalStateHandler == null || pawn.InMentalState) return false;
        var crisis = DefDatabase<MentalStateDef>.GetNamedSilentFail("BionixNichromeBerserk");
        if (crisis == null || !pawn.mindState.mentalStateHandler.TryStartMentalState(crisis,
                "BionixNichromeBerserkReason".Translate())) return false;
        if (pawn.MentalState != null)
            pawn.MentalState.forceRecoverAfterTicks = -1;
        BionixMath.NotifyChanged(pawn);
        return true;
    }

    public static void ApplyDose(Pawn pawn, string kind, int count = 1)
    {
        var core = Core(pawn);
        if (core == null || count <= 0 || BionixSettings.Current?.NichromeEnabled == false) return;
        core.Nichrome = Math.Min(Capacity, core.Nichrome + count * (kind == "Raw" ? 100f : kind == "Refined" ? 50f : 10f));
        core.NichromeDoses.Clear();
        if (kind is "Raw" or "Cut" or "Pure")
            core.NichromeDoses.Add(new BionixNichromeDose
            {
                Kind = kind,
                ExpiresAt = (Find.TickManager?.TicksGame ?? 0) + 60000
            });
        BionixMath.NotifyChanged(pawn);
    }

    private static void TryAutoSupply(Pawn pawn, Hediff_BionixCore core, int now)
    {
        if (now < core.NextNichromeSupplyTick || !pawn.Spawned || pawn.Drafted || pawn.Downed || pawn.Dead
            || pawn.Faction != Faction.OfPlayer || pawn.InMentalState
            || pawn.jobs == null || pawn.jobs.curJob?.def == JobDefOf.Ingest || pawn.jobs.curJob?.playerForced == true
            || core.Nichrome >= core.NichromeTarget * Capacity - 9.99f) return;
        core.NextNichromeSupplyTick = now + 2500;
        foreach (var (name, enabled) in new[]
        {
            ("BionixNichromeCapsule", core.AllowNichromeCapsule),
            ("BionixNichromePure", core.AllowNichromePure),
            ("BionixNichromeCut", core.AllowNichromeCut),
            ("BionixNichromeRefined", core.AllowNichromeRefined),
            ("BionixNichromeRaw", core.AllowNichromeRaw)
        })
        {
            if (!enabled) continue;
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(name);
            if (def == null) continue;
            Thing item = pawn.inventory?.innerContainer?.FirstOrDefault(t => t.def == def)
                ?? pawn.Map?.listerThings?.ThingsOfDef(def)
                    .Where(t => !t.IsForbidden(pawn) && pawn.CanReserveAndReach(t, PathEndMode.Touch, Danger.Some))
                    .OrderBy(t => (t.Position - pawn.Position).LengthHorizontalSquared).FirstOrDefault();
            if (item == null) continue;
            var job = JobMaker.MakeJob(JobDefOf.Ingest, item);
            int requested = name is "BionixNichromeRaw" or "BionixNichromeRefined" ? 1
                : Math.Clamp((int)Math.Ceiling((core.NichromeTarget * Capacity - core.Nichrome) / 10f), 1, 10);
            job.count = Math.Min(item.stackCount, requested);
            // RimWorld otherwise determines the swallowed amount from hunger, which
            // consumes only one nutrition-free capsule even when job.count is larger.
            job.ingestTotalCount = true;
            pawn.jobs.TryTakeOrderedJob(job);
            return;
        }
    }

    public static float EffectiveDailyConsumption(Pawn pawn)
    {
        float use = DailyConsumption(pawn) * OverloadMultiplier(BionixMath.Used(pawn), BionixMath.Maximum(pawn));
        return pawn?.MentalState is MentalState_BionixNichromeBerserk ? Math.Max(200f, use) : use;
    }

    public static float Fraction(Pawn pawn)
    {
        var core = Core(pawn);
        return core == null ? 1f : Mathf.Clamp01(core.Nichrome / Capacity);
    }

    public static float PerformanceFactor(Pawn pawn)
    {
        if (BionixSettings.Current?.NichromeEnabled == false) return 1f;
        var core = Core(pawn);
        if (core == null) return 1f;
        var (low, high) = Margins(pawn);
        float fraction = Fraction(pawn);
        float factor = fraction <= 0f ? 0.2f : fraction >= high / 100f ? 1.2f
            : fraction <= low / 100f ? 0.6f : 1f;
        factor += ActiveDose(core)?.Kind == "Pure" ? 0.1f : 0f;
        if (pawn.MentalState is MentalState_BionixNichromeBerserk crisis)
        {
            float duration = Math.Max(1, (BionixSettings.Current?.NichromeCrisisDurationHours ?? 12) * 2500);
            float progress = Mathf.Clamp01(crisis.Age / duration);
            float peak = 1f + (BionixSettings.Current?.NichromeCrisisPeakBonus ?? 200) / 100f;
            factor = (float)Math.Round(Mathf.Lerp(factor, peak, progress), 2);
        }
        return factor;
    }

    public static float PerformanceFactor(float fraction)
    {
        if (BionixSettings.Current?.NichromeEnabled == false) return 1f;
        if (fraction <= 0f) return 0.2f;
        if (fraction <= (BionixSettings.Current?.NichromeLowMargin ?? 30) / 100f) return 0.6f;
        if (fraction >= (BionixSettings.Current?.NichromeHighMargin ?? 70) / 100f) return 1.2f;
        return 1f;
    }

    public static void Tick(Pawn pawn, int elapsedTicks)
    {
        var core = Core(pawn);
        if (core == null || elapsedTicks <= 0 || BionixSettings.Current?.NichromeEnabled == false) return;
        float capacity = Capacity;
        float before = PerformanceFactor(pawn);
        int now = Find.TickManager?.TicksGame ?? 0;
        bool expiredDose = core.NichromeDoses.RemoveAll(d => d == null || d.ExpiresAt <= now) > 0;
        float effectiveConsumption = EffectiveDailyConsumption(pawn);
        float change = -effectiveConsumption * elapsedTicks / 60000f;
        core.Nichrome = Mathf.Clamp(core.Nichrome + change, 0f, capacity);
        if (expiredDose || Math.Abs(before - PerformanceFactor(pawn)) > 0.001f) BionixMath.NotifyChanged(pawn);

        TryAutoSupply(pawn, core, now);
        if (BionixSettings.Current?.NichromeCrisisEnabled == false
            || Fraction(pawn) <= 0f || Fraction(pawn) < Margins(pawn).high / 100f
            || pawn.Dead || pawn.mindState?.mentalStateHandler == null
            || pawn.mindState.mentalStateHandler.InMentalState) return;
        float chancePerDay = BerserkChance(pawn);
        float chance = 1f - Mathf.Pow(1f - chancePerDay, elapsedTicks / 60000f);
        if (Rand.Chance(chance)) StartCrisis(pawn);
    }
}
