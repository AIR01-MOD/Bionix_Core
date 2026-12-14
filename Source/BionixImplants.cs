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

/// <summary>Extensible parameters attached to each Bionix item and hediff definition.</summary>
public sealed class BionixPartExtension : DefModExtension
{
    public int baseConsumption;
    public int baseCapacity;
    public int defaultMaxSlots;
    public int defaultInitialSlots;
    public ThingDef itemDef;
    public bool allowGenericModules = true;
}

public sealed class BionixModuleExtension : DefModExtension
{
    public string kind;
    public int level = 1;
    public bool coreOnly;
    public bool uniquePerBionix;
    public string allowedPart;
    public HediffDef effectHediff;
    public HediffDef sourceHediff;
    public int efficiencyBonus;
    public bool hasMk;
    public string allowedParts;
    public int energyPercent;
    // Fixed NiXe cost. energyPercent remains as a legacy XML fallback.
    public int energyCost;
    public List<StatModifier> workStats;
    public string capacity;
    public float capacityPercent;
    public float painReductionPercent;
    public float armorPercent;
    public string systemEffect;
    public float systemPercentPerMk;
}

public sealed class BionixSpecialEffectExtension : DefModExtension
{
    public HediffDef source;
    public int level = 1;
}
public sealed class BionixWorkEffectExtension : DefModExtension
{
    public ThingDef module;
}

/// <summary>Two physical module slots, shared by inventory items and installed implants.</summary>
public interface IBionixSlots
{
    ThingDef Slot1 { get; set; }
    ThingDef Slot2 { get; set; }
    int Slot1Level { get; set; }
    int Slot2Level { get; set; }
    BionixSlotState Extra { get; set; }
}

public sealed class CompProperties_BionixModuleLevel : CompProperties
{
    public CompProperties_BionixModuleLevel() => compClass = typeof(CompBionixModuleLevel);

    // Recipe info cards have a ThingDef request but no crafted ThingComp yet.
    public override IEnumerable<StatDrawEntry> SpecialDisplayStats(StatRequest req)
        => req.HasThing ? Enumerable.Empty<StatDrawEntry>()
            : BionixMath.ModuleStatEntries(req.Def as ThingDef, 1);
}

/// <summary>One item definition per module; the Mk is saved on the individual item.</summary>
public sealed class CompBionixModuleLevel : ThingComp
{
    public int Level = 1;
    public override void PostExposeData() { base.PostExposeData(); Scribe_Values.Look(ref Level, "bionixMk", 1); Level = Math.Clamp(Level, 1, 10); }
    public override string CompInspectStringExtra() => $"Mk.{Level}\n" + BionixMath.ModuleDescription(parent.def, Level);
    public override string GetDescriptionPart() => $"Mk.{Level}";
    public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
    {
        foreach (var entry in BionixMath.ModuleStatEntries(parent.def, Level)) yield return entry;
    }
}

public sealed class CompProperties_BionixSlots : CompProperties
{
    public CompProperties_BionixSlots() => compClass = typeof(CompBionixSlots);

    public override IEnumerable<StatDrawEntry> SpecialDisplayStats(StatRequest req)
        => req.HasThing ? Enumerable.Empty<StatDrawEntry>()
            : BionixMath.PartStatEntries(req.Def as ThingDef, new CompBionixSlots());
}

public sealed class CompProperties_BionixModuleInfo : CompProperties
{
    public CompProperties_BionixModuleInfo() => compClass = typeof(CompBionixModuleInfo);
}

/// <summary>Uses current balance settings in the world inspector and item info card.</summary>
public sealed class CompBionixModuleInfo : ThingComp
{
    public override string CompInspectStringExtra() => BionixMath.ModuleDescription(parent.def);
    public override string GetDescriptionPart() => BionixMath.ModuleDescription(parent.def);
}

public sealed class CompBionixSlots : ThingComp, IBionixSlots
{
    public ThingDef Slot1 { get; set; }
    public ThingDef Slot2 { get; set; }
    public int Slot1Level { get; set; } = 1;
    public int Slot2Level { get; set; } = 1;
    private BionixSlotState extra;
    public BionixSlotState Extra { get => extra ??= new BionixSlotState(); set => extra = value; }

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        if (respawningAfterLoad || Extra.QualityRolled) return;
        Pawn crafter = parent.Map?.mapPawns.AllPawnsSpawned
            .Where(p => p.CurJob?.GetTarget(TargetIndex.A).Thing is Building_BionixWorkbench
                && Math.Abs(p.Position.x - parent.Position.x) + Math.Abs(p.Position.z - parent.Position.z) <= 4)
            .OrderBy(p => Math.Abs(p.Position.x - parent.Position.x) + Math.Abs(p.Position.z - parent.Position.z))
            .FirstOrDefault();
        BionixMath.RollSlotQuality(this, parent.def, crafter);
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Deep.Look(ref extra, "bionixExtraSlots");
        var first = Slot1;
        var second = Slot2;
        Scribe_Defs.Look(ref first, "bionixSlot1");
        Scribe_Defs.Look(ref second, "bionixSlot2");
        Slot1 = first;
        Slot2 = second;
        int level1 = Slot1Level, level2 = Slot2Level;
        Scribe_Values.Look(ref level1, "bionixSlot1Mk", 1);
        Scribe_Values.Look(ref level2, "bionixSlot2Mk", 1);
        Slot1Level = Math.Clamp(level1, 1, 10);
        Slot2Level = Math.Clamp(level2, 1, 10);
    }

    public override string CompInspectStringExtra()
        => BionixMath.SlotsDescription(this, parent.def, includeLocked: false)
            + "\n" + BionixMath.StatsDescription(parent.def, this);

    // The info card of this specific item includes its installed add-ons.
    public override string GetDescriptionPart()
        => BionixMath.SlotsDescription(this, parent.def);
    public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
    {
        foreach (var entry in BionixMath.PartStatEntries(parent.def, this)) yield return entry;
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (var gizmo in base.CompGetGizmosExtra()) yield return gizmo;
        if (DebugSettings.ShowDevGizmos && parent.Spawned)
            yield return new Command_Action
            {
                defaultLabel = "BionixDebugEdit".Translate(),
                icon = TexCommand.Install,
                action = () => Find.WindowStack.Add(new Window_Bionix(parent))
            };
    }
}

/// <summary>Rebuilds a host's work stat modifiers only when its modules or balance change.</summary>
internal sealed class BionixWorkStatCache
{
    private bool initialized;
    private readonly ThingDef[] modules = new ThingDef[10];
    private readonly int[] levels = new int[10];
    private readonly int[] gains = new int[10];
    private readonly float[] boosts = new float[10];
    private bool wasOverloaded;
    private float lastNichromeFactor = -1f;
    private int revision = -1;
    private int pawnRevision = -1;
    private int lastScanTick = -2500;

    public void Refresh(HediffStage stage, Def host, IBionixSlots slots, bool overloaded)
    {
        int currentPawnRevision = slots is Hediff owner ? BionixMath.PawnRevision(owner.pawn) : -1;
        bool changed = !initialized || wasOverloaded != overloaded || revision != BionixSettings.BalanceRevision
            || pawnRevision != currentPawnRevision;
        float nichromeFactor = slots is Hediff hostHediff ? BionixNichrome.PerformanceFactor(hostHediff.pawn) : 1f;
        if (Math.Abs(lastNichromeFactor - nichromeFactor) > 0.0001f) changed = true;
        int now = Find.TickManager?.TicksGame ?? 0;
        if (!changed && now - lastScanTick < 2500) return;
        lastScanTick = now;
        for (int i = 0; i < 10; i++)
        {
            var module = BionixMath.GetSlot(slots, i + 1);
            int level = BionixMath.EffectiveLevel(module, BionixMath.GetSlotLevel(slots, i + 1));
            int gain = BionixSettings.Current?.GainFor(module?.defName ?? "") ?? 100;
            if (modules[i] != module || levels[i] != level || gains[i] != gain) changed = true;
            float slotBoost = BionixMath.SlotMultiplier(slots, i + 1);
            if (Math.Abs(boosts[i] - slotBoost) > 0.0001f) changed = true;
            modules[i] = module; levels[i] = level; gains[i] = gain;
            boosts[i] = slotBoost;
        }
        if (!changed) return;
        initialized = true;
        wasOverloaded = overloaded;
        lastNichromeFactor = nichromeFactor;
        revision = BionixSettings.BalanceRevision;
        pawnRevision = currentPawnRevision;
        BionixMath.PopulateWorkStatBonuses(stage, host, slots, overloaded);
    }
}

public sealed class Hediff_BionixCore : Hediff_Implant, IBionixSlots
{
    private readonly HediffStage effectiveStage = new HediffStage { becomeVisible = true };
    private readonly BionixWorkStatCache workStats = new BionixWorkStatCache();
    public ThingDef Slot1 { get; set; }
    public ThingDef Slot2 { get; set; }
    public int Slot1Level { get; set; } = 1;
    public int Slot2Level { get; set; } = 1;
    private BionixSlotState extra;
    public float Nichrome = 50f;
    public float NichromeTarget = 0.7f;
    public bool NichromeWarningShown;
    public bool AllowNichromeCut = true;
    public bool AllowNichromeCapsule = true;
    public bool AllowNichromePure = true;
    public bool AllowNichromeRefined;
    public bool AllowNichromeRaw;
    public int NextNichromeSupplyTick;
    public List<BionixNichromeDose> NichromeDoses = new List<BionixNichromeDose>();
    public BionixSlotState Extra { get => extra ??= new BionixSlotState(); set => extra = value; }

    public override HediffStage CurStage
    {
        get
        {
            workStats.Refresh(effectiveStage, def, this, BionixMath.EnergyDebuff(pawn));
            return effectiveStage;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref Nichrome, "bionixNichrome", 50f);
        Scribe_Values.Look(ref NichromeTarget, "bionixNichromeTarget", 0.7f);
        Scribe_Values.Look(ref NichromeWarningShown, "bionixNichromeWarningShown");
        Scribe_Values.Look(ref AllowNichromeCut, "allowNichromeCut", true);
        Scribe_Values.Look(ref AllowNichromeCapsule, "allowNichromeCapsule", true);
        Scribe_Values.Look(ref AllowNichromePure, "allowNichromePure", true);
        Scribe_Values.Look(ref AllowNichromeRefined, "allowNichromeRefined");
        Scribe_Values.Look(ref AllowNichromeRaw, "allowNichromeRaw");
        Scribe_Values.Look(ref NextNichromeSupplyTick, "nextNichromeSupplyTick");
        Scribe_Collections.Look(ref NichromeDoses, "nichromeDoses", LookMode.Deep);
        NichromeDoses ??= new List<BionixNichromeDose>();
        NichromeTarget = Math.Clamp(NichromeTarget, 0f, 1f);
        Scribe_Deep.Look(ref extra, "bionixExtraSlots");
        var first = Slot1;
        var second = Slot2;
        Scribe_Defs.Look(ref first, "bionixSlot1");
        Scribe_Defs.Look(ref second, "bionixSlot2");
        Slot1 = first;
        Slot2 = second;
        int level1 = Slot1Level, level2 = Slot2Level;
        Scribe_Values.Look(ref level1, "bionixSlot1Mk", 1);
        Scribe_Values.Look(ref level2, "bionixSlot2Mk", 1);
        Slot1Level = Math.Clamp(level1, 1, 10);
        Slot2Level = Math.Clamp(level2, 1, 10);
    }

    public override string TipStringExtra => BionixMath.InstalledDescription(this);
}

public sealed class Hediff_BionixLimb : Hediff_AddedPart, IBionixSlots
{
    private readonly HediffStage effectiveStage = new HediffStage { becomeVisible = true };
    private readonly BionixWorkStatCache workStats = new BionixWorkStatCache();
    public ThingDef Slot1 { get; set; }
    public ThingDef Slot2 { get; set; }
    public int Slot1Level { get; set; } = 1;
    public int Slot2Level { get; set; } = 1;
    private BionixSlotState extra;
    public BionixSlotState Extra { get => extra ??= new BionixSlotState(); set => extra = value; }

    // RimWorld calculates limb capacity from CurStage.partEfficiencyOffset.
    // The base part efficiency is 1.0, so this offset gives 100%, bonuses,
    // or the 60% overload penalty without mutating global HediffDef data.
    public override HediffStage CurStage
    {
        get
        {
            bool overloaded = BionixMath.EnergyDebuff(pawn);
            effectiveStage.partEfficiencyOffset = BionixMath.EfficiencyFor(this, def, overloaded) - 1f;
            workStats.Refresh(effectiveStage, def, this, overloaded);
            return effectiveStage;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Deep.Look(ref extra, "bionixExtraSlots");
        var first = Slot1;
        var second = Slot2;
        Scribe_Defs.Look(ref first, "bionixSlot1");
        Scribe_Defs.Look(ref second, "bionixSlot2");
        Slot1 = first;
        Slot2 = second;
        int level1 = Slot1Level, level2 = Slot2Level;
        Scribe_Values.Look(ref level1, "bionixSlot1Mk", 1);
        Scribe_Values.Look(ref level2, "bionixSlot2Mk", 1);
        Slot1Level = Math.Clamp(level1, 1, 10);
        Slot2Level = Math.Clamp(level2, 1, 10);
    }

    public override string TipStringExtra => BionixMath.InstalledDescription(this);
}

public sealed class HediffCompProperties_BionixStatus : HediffCompProperties
{
    public HediffCompProperties_BionixStatus() => compClass = typeof(HediffComp_BionixStatus);
}

/// <summary>Shows energy on pawn selection through RimWorld's normal health gizmo path.</summary>
public sealed class HediffComp_BionixStatus : HediffComp
{
    public override void CompPostTickInterval(ref float severityAdjustment, int delta)
    {
        base.CompPostTickInterval(ref severityAdjustment, delta);
        if (Pawn != null)
        {
            if (parent is Hediff_BionixCore && BionixNichrome.Core(Pawn) == parent)
                BionixNichrome.Tick(Pawn, delta);
            // Every implant comp ticks; one comp per pawn drives the periodic sync.
            if (Pawn.IsHashIntervalTick(60, delta) && BionixMath.BeginSyncTick(Pawn))
                BionixMath.SyncEffects(Pawn);
        }
    }

    public override IEnumerable<Gizmo> CompGetGizmos()
    {
        if (parent.def.defName == "BionixCore" && Pawn?.Faction == Faction.OfPlayer)
            yield return new Gizmo_BionixEnergy(Pawn);
        if (DebugSettings.ShowDevGizmos && parent is IBionixSlots && Pawn?.Spawned == true)
            yield return new Command_Action
            {
                defaultLabel = "BionixDebugEdit".Translate(),
                icon = TexCommand.Install,
                action = () => Find.WindowStack.Add(new Window_Bionix(Pawn, parent))
            };
    }
}

public sealed class Gizmo_BionixEnergy : Gizmo
{
    private readonly Pawn pawn;
    private static bool draggingNichromeTarget;
    public Gizmo_BionixEnergy(Pawn pawn) => this.pawn = pawn;
    public override float GetWidth(float maxWidth) => Math.Min(225f, maxWidth);

    public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
    {
        bool showNichrome = BionixSettings.Current?.NichromeEnabled != false;
        var rect = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), showNichrome ? 75f : 39f);
        Widgets.DrawWindowBackground(rect);
        if (showNichrome)
        {
        var core = BionixNichrome.Core(pawn);
        float capacity = BionixNichrome.Capacity;
        float current = core?.Nichrome ?? 0f;
        var nichromeBar = new Rect(rect.x + 8, rect.y + 19, rect.width - 47, 14);
        Widgets.Label(new Rect(rect.x + 8, rect.y + 2, rect.width - 77, 17), "BionixNichrome".Translate());
        if (DebugSettings.ShowDevGizmos && core != null
            && BionixMenuStyle.Button(new Rect(rect.xMax - 60, rect.y, 22, 16), "D"))
            Find.WindowStack.Add(new Window_BionixNichromeDebug(pawn));
        if (core != null)
        {
            var supplyButton = new Rect(rect.xMax - 34, rect.y + 14, 26, 24);
            Widgets.DrawBoxSolid(supplyButton, BionixMenuStyle.Panel);
            string supplyName = core.AllowNichromeCapsule ? "BionixNichromeCapsule"
                : core.AllowNichromePure ? "BionixNichromePure"
                : core.AllowNichromeCut ? "BionixNichromeCut"
                : core.AllowNichromeRefined ? "BionixNichromeRefined"
                : core.AllowNichromeRaw ? "BionixNichromeRaw" : "BionixNichromeCapsule";
            var supplyDef = DefDatabase<ThingDef>.GetNamedSilentFail(supplyName);
            if (supplyDef != null) Widgets.ThingIcon(supplyButton, supplyDef);
            if (Widgets.ButtonInvisible(supplyButton))
                Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                {
                    SupplyOption("BionixNichromeCapsule", core.AllowNichromeCapsule, () => core.AllowNichromeCapsule = !core.AllowNichromeCapsule),
                    SupplyOption("BionixNichromePure", core.AllowNichromePure, () => core.AllowNichromePure = !core.AllowNichromePure),
                    SupplyOption("BionixNichromeCut", core.AllowNichromeCut, () => core.AllowNichromeCut = !core.AllowNichromeCut),
                    SupplyOption("BionixNichromeRefined", core.AllowNichromeRefined, () => core.AllowNichromeRefined = !core.AllowNichromeRefined),
                    SupplyOption("BionixNichromeRaw", core.AllowNichromeRaw, () => core.AllowNichromeRaw = !core.AllowNichromeRaw)
                }));
            TooltipHandler.TipRegion(supplyButton, "BionixNichromeSupplyMenu".Translate());
        }
        Widgets.DrawBoxSolid(nichromeBar, BionixMenuStyle.Panel);
        var (lowMargin, highMargin) = BionixNichrome.Margins(pawn);
        Color shortageColor = new Color(0.45f, 0.49f, 0.53f);
        Color stableColor = new Color(0.16f, 0.55f, 0.85f);
        Color overdriveColor = new Color(1f, 0.53f, 0.16f);
        float fraction = Mathf.Clamp01(current / capacity);
        Widgets.DrawBoxSolid(new Rect(nichromeBar.x, nichromeBar.y, nichromeBar.width * fraction, nichromeBar.height - 4f),
            fraction <= 0f ? shortageColor : fraction >= highMargin / 100f ? overdriveColor
                : fraction <= lowMargin / 100f ? shortageColor : stableColor);
        float lowWidth = nichromeBar.width * lowMargin / 100f;
        float highWidth = nichromeBar.width * highMargin / 100f;
        Widgets.DrawBoxSolid(new Rect(nichromeBar.x, nichromeBar.yMax - 3f, lowWidth, 3f), shortageColor);
        Widgets.DrawBoxSolid(new Rect(nichromeBar.x + lowWidth, nichromeBar.yMax - 3f, highWidth - lowWidth, 3f), stableColor);
        Widgets.DrawBoxSolid(new Rect(nichromeBar.x + highWidth, nichromeBar.yMax - 3f,
            nichromeBar.width - highWidth, 3f), overdriveColor);
        foreach (float marker in new[] { lowMargin / 100f, highMargin / 100f })
            Widgets.DrawBoxSolid(new Rect(nichromeBar.x + nichromeBar.width * marker - 1f, nichromeBar.y, 2f, nichromeBar.height - 4f),
                BionixMenuStyle.Border);
        float targetX = nichromeBar.x + nichromeBar.width * (core?.NichromeTarget ?? 0.7f);
        var targetHandle = new Rect(targetX - 6, nichromeBar.y - 5, 12, nichromeBar.height + 10);
        Widgets.DrawBoxSolid(targetHandle, new Color(0.19f, 0.23f, 0.27f));
        Widgets.DrawBox(targetHandle, 1);
        BionixMenuStyle.Label(nichromeBar, $"{current:0.#} / {capacity:0.#}", BionixMenuStyle.Text,
            GameFont.Tiny, TextAnchor.MiddleCenter);
        if (Event.current.type == EventType.MouseUp) draggingNichromeTarget = false;
        if (core != null && BionixSettings.Current?.NichromeEnabled != false && Event.current.button == 0
            && ((Event.current.type == EventType.MouseDown && (nichromeBar.Contains(Event.current.mousePosition)
                || targetHandle.Contains(Event.current.mousePosition)))
                || (Event.current.type == EventType.MouseDrag && draggingNichromeTarget)))
        {
            draggingNichromeTarget = true;
            core.NichromeTarget = Mathf.Clamp01((Event.current.mousePosition.x - nichromeBar.x) / nichromeBar.width);
            if (!core.NichromeWarningShown
                && core.NichromeTarget >= highMargin / 100f)
            {
                core.NichromeWarningShown = true;
                Messages.Message("BionixNichromeTargetWarning".Translate(), MessageTypeDefOf.NeutralEvent);
            }
            Event.current.Use();
        }
        TooltipHandler.TipRegion(new Rect(rect.x + 4, rect.y + 1, rect.width - 43, 34),
            BionixSettings.Current?.NichromeEnabled == false ? "BionixNichromeDisabledTip".Translate().ToString()
                : "BionixNichromeTip".Translate(current.ToString("0.#"), capacity.ToString("0.#"),
                    BionixNichrome.EffectiveDailyConsumption(pawn).ToString("0.#"),
                    (core?.NichromeTarget * 100f ?? 70f).ToString("0"),
                    lowMargin.ToString(), highMargin.ToString(),
                    (BionixNichrome.BerserkChance(pawn) * 100f).ToString("0"),
                    (BionixSettings.Current?.NichromeCrisisDurationHours ?? 12).ToString()));
        }
        int max = BionixMath.Maximum(pawn);
        int used = BionixMath.Used(pawn);
        float energyY = showNichrome ? 37f : 1f;
        Widgets.Label(new Rect(rect.x + 8, rect.y + energyY, rect.width - 16, 17), "BionixEnergyShort".Translate());
        var energyBar = new Rect(rect.x + 8, rect.y + energyY + 18, rect.width - 16, 14);
        Widgets.DrawBoxSolid(energyBar, BionixMenuStyle.Panel);
        Widgets.DrawBoxSolid(new Rect(energyBar.x, energyBar.y,
            energyBar.width * (max <= 0 ? (used > 0 ? 1f : 0f) : Mathf.Clamp01((float)used / max)), energyBar.height),
            used > max ? BionixMenuStyle.Debug : BionixMenuStyle.Accent);
        BionixMenuStyle.Label(energyBar, $"{used} / {max}", BionixMenuStyle.Text, GameFont.Tiny, TextAnchor.MiddleCenter);
        TooltipHandler.TipRegion(new Rect(rect.x + 4, rect.y + energyY - 1, rect.width - 8, 37),
            "BionixEnergyDetailedTip".Translate(used.ToString(), max.ToString()));
        return new GizmoResult(GizmoState.Clear);
    }

    private static FloatMenuOption SupplyOption(string defName, bool enabled, Action toggle)
    {
        var def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
        return new FloatMenuOption((enabled ? "✓ " : "○ ") + (def?.LabelCap.ToString() ?? defName), toggle);
    }
}

