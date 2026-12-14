using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Bionix.Core;

/// <summary>Berserk behavior with a rising BioniXe bonus until Nichrome is exhausted.</summary>
public sealed class MentalState_BionixNichromeBerserk : MentalState_Berserk
{
    public override void MentalStateTick(int delta)
    {
        if (pawn.MentalState != this) return;
        if (BionixSettings.Current?.NichromeEnabled == false
            || BionixSettings.Current?.NichromeCrisisEnabled == false || BionixNichrome.Core(pawn) == null)
        {
            RecoverFromState();
            BionixMath.NotifyChanged(pawn);
            return;
        }
        if (BionixNichrome.Core(pawn).Nichrome <= 0f)
        {
            if (BionixSettings.Current?.NichromeCrisisExplodes != false
                && Rand.Chance((BionixSettings.Current?.NichromeCrisisExplosionChance ?? 50) / 100f))
                FinishCrisis();
            if (pawn.MentalState == this) RecoverFromState();
            BionixMath.NotifyChanged(pawn);
            return;
        }
        // Existing saves may still contain the former time-based recovery value.
        forceRecoverAfterTicks = -1;
        base.MentalStateTick(delta);
        if (pawn.MentalState == this && pawn.IsHashIntervalTick(250, delta))
            BionixMath.NotifyChanged(pawn);
    }

    private void FinishCrisis()
    {
        var settings = BionixSettings.Current;
        Map map = pawn.Map;
        IntVec3 position = pawn.Position;
        int installedParts = BionixMath.ImplantCounts(pawn).parts;
        var dropped = new List<Thing>();
        if (settings?.NichromeCrisisDropsBionix != false)
        {
            foreach (var hediff in BionixMath.Installed(pawn).ToList())
            {
                ThingDef itemDef = hediff.def.GetModExtension<BionixPartExtension>()?.itemDef;
                if (itemDef == null || hediff is not IBionixSlots slots) continue;
                Thing item = ThingMaker.MakeThing(itemDef);
                if (item.TryGetComp<CompBionixSlots>() is { } itemSlots)
                    BionixMath.CopySlots(slots, itemSlots);
                dropped.Add(item);
                pawn.health.RemoveHediff(hediff);
            }
        }
        if (settings?.NichromeCrisisExplodes != false && map != null && position.IsValid)
            GenExplosion.DoExplosion(position, map,
                Mathf.Lerp(2f, 6f, (Mathf.Clamp(installedParts, 1, 20) - 1) / 19f),
                DamageDefOf.Bomb, pawn, 25);
        if (map != null && position.IsValid)
            foreach (Thing item in dropped)
                GenPlace.TryPlaceThing(item, position, map, ThingPlaceMode.Near);
    }
}
