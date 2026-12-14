using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Bionix.Core;

/// <summary>Upgrades an existing module; the original item and its defName are preserved.</summary>
public sealed class Building_BionixModuleWorkbench : Building_WorkTable
{
    public Thing_BionixUnfinished PendingUnfinished;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref PendingUnfinished, "bionixUpgradeUnfinished");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            BionixUnfinishedBillMigration.Upgrade(BillStack);
            BionixRecipes.AllowBillIngredients(BillStack);
        }
    }

    public override void Notify_BillDeleted(Bill bill)
    {
        base.Notify_BillDeleted(bill);
        if (bill is Bill_BionixUpgrade upgrade && PendingUnfinished != null && !PendingUnfinished.Destroyed
            && PendingUnfinished.Item?.def == upgrade.ModuleDef
            && PendingUnfinished.TargetLevel == upgrade.TargetLevel)
            PendingUnfinished.Destroy(DestroyMode.Cancel);
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (var gizmo in base.GetGizmos()) yield return gizmo;
        yield return new Command_Action
        {
            defaultLabel = "BionixUpgradeTitle".Translate(),
            defaultDesc = "BionixUpgradeGizmoDesc".Translate(),
            icon = TexCommand.Install,
            action = () => Find.WindowStack.Add(new Window_BionixModuleUpgrade(this))
        };
    }

    public static readonly string[] UpgradeResources = { "BionixNichromeRefined", "Steel", "ComponentSpacer", "Plasteel", "BionixArchotechModulePart", "Gold" };
    public static int Cost(ThingDef module, string resource, int fromLevel, int targetLevel)
    {
        int max = BionixMath.MaxLevel(module);
        int total = 0;
        for (int mk = fromLevel + 1; mk <= targetLevel; mk++)
            total += BionixRecipes.UpgradeCost(max, mk, resource);
        return total;
    }

    public Thing FindModule(Bill_BionixUpgrade bill, Pawn worker = null)
    {
        if (bill?.ModuleDef == null || bill.suspended || Map == null) return null;
        if (PendingUnfinished?.Spawned == true)
            return PendingUnfinished.IsUpgrade && PendingUnfinished.Item?.def == bill.ModuleDef
                && PendingUnfinished.TargetLevel == bill.TargetLevel ? PendingUnfinished : null;
        var ext = bill.ModuleDef.GetModExtension<BionixModuleExtension>();
        int max = BionixMath.MaxLevel(bill.ModuleDef);
        if (bill.TargetLevel > max) return null;
        var power = GetComp<CompPowerTrader>();
        if (power != null && !power.PowerOn) return null;
        return Map.listerThings.ThingsOfDef(bill.ModuleDef)
            .Where(item => item.Spawned && !item.IsForbidden(Faction.OfPlayer)
                && item.TryGetComp<CompBionixModuleLevel>() is { } mk && mk.Level < bill.TargetLevel
                && (worker == null || worker.CanReserveAndReach(item, PathEndMode.ClosestTouch, Danger.Some))
                && HasResources(item.def, mk.Level, bill.TargetLevel, worker))
            .OrderBy(item => item.TryGetComp<CompBionixModuleLevel>().Level)
            .FirstOrDefault();
    }

    private bool HasResources(ThingDef module, int fromLevel, int targetLevel, Pawn worker)
    {
        foreach (var resource in UpgradeResources)
        {
            int needed = Cost(module, resource, fromLevel, targetLevel);
            if (needed == 0) continue;
            var def = DefDatabase<ThingDef>.GetNamed(resource);
            int available = Map.listerThings.ThingsOfDef(def)
                .Where(t => t.Spawned && !t.IsForbidden(Faction.OfPlayer)
                    && (worker == null || worker.CanReserveAndReach(t, PathEndMode.ClosestTouch, Danger.Some)))
                .Sum(t => t.stackCount);
            if (available < needed) return false;
        }
        return true;
    }

    public bool CanUpgrade(Bill_BionixUpgrade bill, Pawn worker = null) => FindModule(bill, worker) != null;

    public bool CompleteUpgrade(Bill_BionixUpgrade bill, Thing item, Pawn worker)
    {
        if (item?.Spawned != true || item.def != bill.ModuleDef || !BillStack.Bills.Contains(bill)
            || item.TryGetComp<CompBionixModuleLevel>() is not { } current || current.Level >= bill.TargetLevel
            || !HasResources(item.def, current.Level, bill.TargetLevel, worker)) return false;
        int fromLevel = current.Level;
        foreach (var resource in UpgradeResources)
        {
            int remaining = Cost(item.def, resource, fromLevel, bill.TargetLevel);
            if (remaining == 0) continue;
            var def = DefDatabase<ThingDef>.GetNamed(resource);
            foreach (var stack in Map.listerThings.ThingsOfDef(def)
                .Where(t => t.Spawned && !t.IsForbidden(Faction.OfPlayer)
                    && worker.CanReserveAndReach(t, PathEndMode.ClosestTouch, Danger.Some)).ToList())
            {
                int take = Math.Min(remaining, stack.stackCount);
                if (take <= 0) continue;
                stack.SplitOff(take).Destroy(DestroyMode.Vanish);
                remaining -= take;
                if (remaining == 0) break;
            }
        }
        item.TryGetComp<CompBionixModuleLevel>().Level = bill.TargetLevel;
        worker.skills?.Learn(SkillDefOf.Crafting, 300f);
        return true;
    }
}

/// <summary>Persistent bill for every eligible module of one type below the target Mk.</summary>
public sealed class Bill_BionixUpgrade : Bill_Production
{
    public ThingDef ModuleDef;
    // Kept to migrate bills written by older versions of the mod.
    public Thing ChosenModule;
    public int TargetLevel = 2;
    public Bill_BionixUpgrade() { }
    public Bill_BionixUpgrade(RecipeDef recipe, ThingDef module, int level) : base(recipe, null)
    { ModuleDef = module; TargetLevel = level; RenamableLabel = Label; }
    public override string Label => $"{ModuleDef?.label ?? "module"} → Mk.{TargetLevel}";
    public override string LabelCap => Label.CapitalizeFirst();
    protected override bool CanCopy => false;
    protected override void DoConfigInterface(Rect rect, Color color)
    {
        if (ModuleDef == null) return;
        Widgets.Label(rect, $"{ModuleDef.LabelCap} ×1  •  Mk.{TargetLevel}");
    }
    public override bool ShouldDoNow() => false; // Custom work giver executes this bill.
    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Defs.Look(ref ModuleDef, "bionixUpgradeDef");
        Scribe_References.Look(ref ChosenModule, "bionixUpgradeItem");
        Scribe_Values.Look(ref TargetLevel, "bionixUpgradeMk", 2);
        if (Scribe.mode == LoadSaveMode.PostLoadInit && ModuleDef == null)
            ModuleDef = ChosenModule?.def;
    }
}

public sealed class WorkGiver_BionixCraftSelectedModule : WorkGiver_Scanner
{
    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn) => pawn.Map.listerBuildings.allBuildingsColonist;
    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        => t is Building_BionixModuleWorkbench bench
            && pawn.CanReserveAndReach(bench, PathEndMode.InteractionCell, Danger.Some)
            && bench.BillStack.Bills.OfType<Bill_BionixUpgrade>().Any(b => bench.CanUpgrade(b, pawn));
    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (t is not Building_BionixModuleWorkbench bench || !HasJobOnThing(pawn, t, forced)) return null;
        var bill = bench.BillStack.Bills.OfType<Bill_BionixUpgrade>().First(b => bench.CanUpgrade(b, pawn));
        var job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("BionixCraftSelectedModule"), bench, bench.FindModule(bill, pawn));
        job.count = 1;
        return job;
    }
}

public sealed class JobDriver_BionixCraftSelectedModule : JobDriver
{
    private Building_BionixModuleWorkbench Bench => (Building_BionixModuleWorkbench)job.GetTarget(TargetIndex.A).Thing;
    private Thing_BionixUnfinished Unfinished => Bench.PendingUnfinished;
    private Thing Item => Unfinished?.Item ?? job.GetTarget(TargetIndex.B).Thing;
    private readonly List<(Thing stack, int count)> plannedResources = new();
    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        plannedResources.Clear();
        if (!pawn.Reserve(Bench, job, 1, -1, null, errorOnFailed)
            || !pawn.Reserve(job.GetTarget(TargetIndex.B).Thing, job, 1, 1, null, errorOnFailed)) return false;
        var bill = Bench.BillStack.Bills.OfType<Bill_BionixUpgrade>()
            .FirstOrDefault(b => b.ModuleDef == Item.def && b.TargetLevel > Item.TryGetComp<CompBionixModuleLevel>()?.Level);
        if (bill == null) return false;
        int fromLevel = Item.TryGetComp<CompBionixModuleLevel>().Level;
        foreach (string resource in Building_BionixModuleWorkbench.UpgradeResources)
        {
            int remaining = Building_BionixModuleWorkbench.Cost(Item.def, resource, fromLevel, bill.TargetLevel)
                - (Unfinished?.ingredients.Where(t => t.def.defName == resource).Sum(t => t.stackCount) ?? 0);
            if (remaining <= 0) continue;
            foreach (Thing stack in Bench.Map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed(resource))
                .Where(t => t.Spawned && !t.IsForbidden(Faction.OfPlayer)
                    && pawn.CanReserveAndReach(t, PathEndMode.ClosestTouch, Danger.Some)))
            {
                if (remaining <= 0) break;
                int count = Math.Min(remaining, stack.stackCount);
                if (!pawn.Reserve(stack, job, 1, count, null, errorOnFailed)) continue;
                plannedResources.Add((stack, count));
                remaining -= count;
            }
            if (remaining > 0) return false;
        }
        return true;
    }
    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDestroyedOrNull(TargetIndex.A);
        this.FailOn(() => Unfinished == null && (Item?.Destroyed != false ||
            !Bench.BillStack.Bills.OfType<Bill_BionixUpgrade>().Any(b => b.ModuleDef == Item.def
                && b.TargetLevel > Item.TryGetComp<CompBionixModuleLevel>()?.Level)));
        if (Unfinished == null)
        {
            yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch);
            yield return Toils_Haul.StartCarryThing(TargetIndex.B);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
            yield return Toils_Haul.DropCarriedThing();
            yield return Toils_General.Do(CreateUnfinished);
        }
        else
        {
            if (Unfinished.Position != Bench.Position)
            {
                yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch);
                yield return Toils_Haul.StartCarryThing(TargetIndex.B);
                yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
                yield return Toils_Haul.DropCarriedThing();
                yield return Toils_General.Do(() => Unfinished?.MoveOntoWorkbench());
            }
        }
        foreach (var resource in plannedResources)
        {
            var target = resource;
            yield return Toils_General.Do(() => { job.SetTarget(TargetIndex.C, target.stack); job.count = target.count; });
            yield return Toils_Goto.GotoThing(TargetIndex.C, PathEndMode.ClosestTouch);
            yield return Toils_Haul.StartCarryThing(TargetIndex.C);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
            yield return Toils_General.Do(() =>
            {
                if (pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out Thing dropped))
                {
                    Thing amount = dropped.stackCount > target.count ? dropped.SplitOff(target.count) : dropped;
                    Unfinished?.Hold(amount);
                }
            });
        }
        yield return Toils_General.Do(() =>
        {
            if (!HasAllIngredients(Unfinished)) pawn.jobs.EndCurrentJob(JobCondition.Incompletable);
        });
        var speedDef = DefDatabase<StatDef>.GetNamedSilentFail("BionixCraftSpeed");
        float speed = Math.Max(0.1f, speedDef == null ? 1f : pawn.GetStatValue(speedDef));
        var work = Toils_General.WaitWith(TargetIndex.A,
            Math.Max(1, (int)Math.Ceiling((Unfinished?.workLeft ?? 1200f) / speed)), useProgressBar: true);
        work.tickAction = () => { if (Unfinished != null) Unfinished.workLeft = Math.Max(0f, Unfinished.workLeft - speed); };
        yield return work;
        yield return Toils_General.Do(() =>
        {
            var unfinished = Unfinished;
            if (unfinished?.Spawned != true || Item?.TryGetComp<CompBionixModuleLevel>() is not { } mk) return;
            var bill = Bench.BillStack.Bills.OfType<Bill_BionixUpgrade>().FirstOrDefault(b => b.ModuleDef == Item.def
                && b.TargetLevel == unfinished.TargetLevel);
            if (bill == null || !HasAllIngredients(unfinished)) return;
            mk.Level = unfinished.TargetLevel;
            unfinished.Release(Item);
            foreach (Thing ingredient in unfinished.ingredients.ToList()) ingredient.Destroy(DestroyMode.Vanish);
            unfinished.ingredients.Clear();
            unfinished.Destroy(DestroyMode.Vanish);
            Bench.PendingUnfinished = null;
            pawn.skills?.Learn(SkillDefOf.Crafting, 300f);
        });
    }

    private static bool HasAllIngredients(Thing_BionixUnfinished unfinished)
    {
        if (unfinished?.Item?.TryGetComp<CompBionixModuleLevel>() is not { } mk) return false;
        return Building_BionixModuleWorkbench.UpgradeResources.All(resource =>
            unfinished.ingredients.Where(t => t.def.defName == resource).Sum(t => t.stackCount)
            >= Building_BionixModuleWorkbench.Cost(unfinished.Item.def, resource, mk.Level, unfinished.TargetLevel));
    }

    private void CreateUnfinished()
    {
        if (Bench.PendingUnfinished != null || Item?.Spawned != true) return;
        var bill = Bench.BillStack.Bills.OfType<Bill_BionixUpgrade>().FirstOrDefault(b => b.ModuleDef == Item.def
            && b.TargetLevel > Item.TryGetComp<CompBionixModuleLevel>()?.Level);
        if (bill == null) return;
        var unfinished = (Thing_BionixUnfinished)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("BionixUnfinishedWork"));
        unfinished.IsUpgrade = true;
        unfinished.Item = Item;
        unfinished.TargetLevel = bill.TargetLevel;
        unfinished.Workbench = Bench;
        unfinished.Creator = pawn;
        unfinished.workLeft = 1200f;
        GenSpawn.Spawn(unfinished, Bench.Position, Bench.Map);
        unfinished.Hold(Item);
        Bench.PendingUnfinished = unfinished;
    }
}

/// <summary>Module catalog and persistent mass-upgrade bill planner.</summary>
public sealed class Window_BionixModuleUpgrade : Window
{
    private readonly Building_BionixModuleWorkbench bench;
    private Thing selectedItem;
    private ThingDef selectedDef;
    private int targetLevel;
    private string search = "";
    private bool showAll;
    private Vector2 listScroll;
    private Vector2 statsScroll;
    private Vector2 ingredientsScroll;
    private static List<ThingDef> upgradeDefs;
    private static List<ThingDef> UpgradeDefs => upgradeDefs ??= DefDatabase<ThingDef>.AllDefsListForReading
        .Where(d => d.GetModExtension<BionixModuleExtension>()?.hasMk == true
            && DefDatabase<RecipeDef>.GetNamedSilentFail("BionixUpgrade" + d.defName) != null)
        .OrderBy(d => d.label).ToList();
    public override Vector2 InitialSize => new Vector2(990f, 760f);
    public Window_BionixModuleUpgrade(Building_BionixModuleWorkbench bench)
    { this.bench = bench; doCloseX = true; draggable = true; }

    public override void DoWindowContents(Rect root)
    {
        if (bench?.Map == null) return;
        Widgets.DrawBoxSolid(root, BionixMenuStyle.Background);
        BionixMenuStyle.Label(new Rect(root.x + 10, root.y + 3, root.width - 20, 33),
            "BionixUpgradeTitle".Translate(), BionixMenuStyle.Text, GameFont.Medium);
        var left = new Rect(root.x, root.y + 42, 315, root.height - 50);
        var center = new Rect(left.xMax + 10, left.y, root.xMax - left.xMax - 10, left.height);
        BionixMenuStyle.Box(left, BionixMenuStyle.Panel, BionixMenuStyle.Border);
        BionixMenuStyle.Box(center, BionixMenuStyle.Panel, BionixMenuStyle.Border);
        DrawList(left.ContractedBy(10));
        DrawDetails(center.ContractedBy(12));
    }

    private void DrawList(Rect rect)
    {
        BionixMenuStyle.Label(new Rect(rect.x, rect.y, rect.width, 24), "BionixModules".Translate(), BionixMenuStyle.Text);
        float searchWidth = DebugSettings.ShowDevGizmos ? rect.width - 48 : rect.width;
        search = Widgets.TextField(new Rect(rect.x, rect.y + 27, searchWidth, 27), search);
        if (DebugSettings.ShowDevGizmos)
        {
            var toggle = new Rect(rect.xMax - 42, rect.y + 27, 42, 27);
            if (BionixMenuStyle.Button(toggle, "D", showAll)) { showAll = !showAll; listScroll = Vector2.zero; }
            TooltipHandler.TipRegion(toggle, "BionixDebugModules".Translate());
        }
        var owned = bench.Map.listerThings.AllThings.Where(t => t.Spawned && !t.IsForbidden(Faction.OfPlayer)
            && t.TryGetComp<CompBionixModuleLevel>() != null
            && UpgradeDefs.Contains(t.def)
            && t.def.LabelCap.ToString().IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
            .GroupBy(t => (t.def, mk: t.TryGetComp<CompBionixModuleLevel>().Level))
            .Select(g => (def: g.Key.def, item: g.First(), quantity: g.Sum(t => t.stackCount))).ToList();
        if (showAll && DebugSettings.ShowDevGizmos)
        {
            var present = new HashSet<ThingDef>(owned.Select(e => e.def));
            owned.AddRange(UpgradeDefs.Where(d => BionixCustomModules.IsActive(d) && !present.Contains(d)
                && d.LabelCap.ToString().IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(d => (def: d, item: (Thing)null, quantity: 0)));
        }
        owned = owned.OrderBy(e => e.def.label).ToList();
        var area = new Rect(rect.x, rect.y + 62, rect.width, rect.height - 65);
        Widgets.BeginScrollView(area, ref listScroll,
            new Rect(0, 0, rect.width - 18, Mathf.Max(area.height, owned.Count * 88f)));
        int first = Math.Max(0, Mathf.FloorToInt(listScroll.y / 88f) - 1);
        int last = Math.Min(owned.Count, Mathf.CeilToInt((listScroll.y + area.height) / 88f) + 1);
        for (int i = first; i < last; i++)
        {
            var entry = owned[i];
            var row = new Rect(0, i * 88f, rect.width - 20, 82);
            bool selected = selectedDef == entry.def && selectedItem == entry.item;
            bool hovered = Mouse.IsOver(row);
            BionixMenuStyle.Box(row, hovered || selected ? BionixMenuStyle.Hover : BionixMenuStyle.Card,
                hovered || selected ? BionixMenuStyle.Accent : BionixMenuStyle.Border);
            Widgets.ThingIcon(new Rect(row.x + 8, row.y + 9, 64, 64), entry.def);
            BionixMenuStyle.Label(new Rect(row.x + 80, row.y + 10, row.width - 88, 27), entry.def.LabelCap,
                BionixMenuStyle.Text);
            int current = entry.item?.TryGetComp<CompBionixModuleLevel>()?.Level ?? 1;
            BionixMenuStyle.Label(new Rect(row.x + 80, row.y + 44, row.width - 88, 26),
                $"Mk.{current}  ×{entry.quantity}", BionixMenuStyle.Muted);
            TooltipHandler.TipRegion(row, BionixMath.ModuleDescription(entry.def, current));
            if (Widgets.ButtonInvisible(row))
            {
                selectedDef = entry.def;
                selectedItem = entry.item;
                targetLevel = Math.Min(MaxLevel(entry.def), current + 1);
                statsScroll = Vector2.zero;
            }
        }
        Widgets.EndScrollView();
    }

    private static int MaxLevel(ThingDef def)
        => BionixMath.MaxLevel(def);

    private void DrawDetails(Rect rect)
    {
        if (selectedDef == null)
        { BionixMenuStyle.Label(rect, "BionixUpgradeSelect".Translate(), BionixMenuStyle.Muted); return; }
        int current = selectedItem?.Spawned == true ? selectedItem.TryGetComp<CompBionixModuleLevel>()?.Level ?? 1 : 1;
        int max = MaxLevel(selectedDef);
        if (targetLevel <= current || targetLevel > max) targetLevel = Math.Min(max, current + 1);
        BionixMenuStyle.Label(new Rect(rect.x, rect.y, rect.width, 29), selectedDef.LabelCap,
            BionixMenuStyle.Text, GameFont.Medium);
        var stage = new Rect(rect.x, rect.y + 35, rect.width, 150);
        BionixMenuStyle.Box(stage, BionixMenuStyle.Background, BionixMenuStyle.Border);
        Widgets.ThingIcon(new Rect(stage.center.x - 58, stage.center.y - 58, 116, 116), selectedDef);
        float mkY = rect.y + 193;
        BionixMenuStyle.Label(new Rect(rect.x, mkY, rect.width, 27),
            $"Mk.{current} → Mk.{targetLevel}", BionixMenuStyle.Text, GameFont.Medium, TextAnchor.MiddleCenter);
        if (BionixMenuStyle.Button(new Rect(rect.center.x - 125, mkY, 37, 31), "‹", enabled: targetLevel > current + 1)) targetLevel--;
        if (BionixMenuStyle.Button(new Rect(rect.center.x + 88, mkY, 37, 31), "›", enabled: targetLevel < max)) targetLevel++;
        if (max <= current)
            BionixMenuStyle.Label(new Rect(rect.x, mkY + 36, rect.width, 26),
                "BionixUpgradeMax".Translate(), BionixMenuStyle.Muted, GameFont.Small, TextAnchor.MiddleCenter);

        BionixMenuStyle.Label(new Rect(rect.x, rect.y + 242, rect.width, 25),
            "BionixUpgradeFinalStats".Translate(), BionixMenuStyle.Text);
        var statsArea = new Rect(rect.x, rect.y + 268, rect.width, 95);
        var lines = BionixMath.ModuleStatEntries(selectedDef, targetLevel)
            .Select(entry => $"{entry.LabelCap}: {entry.ValueString}").ToArray();
        Widgets.BeginScrollView(statsArea, ref statsScroll,
            new Rect(0, 0, rect.width - 18, Mathf.Max(statsArea.height, lines.Length * 29f)));
        for (int i = 0; i < lines.Length; i++)
        {
            var row = new Rect(0, i * 29f, rect.width - 20, 27);
            BionixMenuStyle.Box(row, i % 2 == 0 ? BionixMenuStyle.Card : BionixMenuStyle.Panel, BionixMenuStyle.Border);
            BionixMenuStyle.Label(row.ContractedBy(5), lines[i], BionixMenuStyle.Text);
        }
        Widgets.EndScrollView();

        BionixMenuStyle.Label(new Rect(rect.x, rect.y + 371, rect.width, 24),
            "BionixUpgradeIngredients".Translate(), BionixMenuStyle.Text);
        var costs = Building_BionixModuleWorkbench.UpgradeResources
            .Select(resource => (resource, cost: Building_BionixModuleWorkbench.Cost(selectedDef, resource, current, targetLevel)))
            .Where(item => item.cost > 0).ToList();
        var ingredientArea = new Rect(rect.x, rect.y + 396, rect.width, 185);
        Widgets.BeginScrollView(ingredientArea, ref ingredientsScroll,
            new Rect(0, 0, rect.width - 18, Mathf.Max(ingredientArea.height, costs.Count * 47)));
        int ingredientRow = 0;
        foreach (var (resource, cost) in costs)
        {
            DrawIngredient(new Rect(0, ingredientRow * 47, rect.width - 18, 43),
                DefDatabase<ThingDef>.GetNamed(resource), cost);
            ingredientRow++;
        }
        Widgets.EndScrollView();
        if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 80, rect.width, 34),
            "BionixUpgradePlan".Translate(), enabled: targetLevel > current)) PlanUpgrade();
        if (DebugSettings.ShowDevGizmos && BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 40, rect.width, 34),
            "BionixUpgradeDirect".Translate(), tint: BionixMenuStyle.Debug, enabled: targetLevel > current)) DirectUpgrade();
    }

    internal static void DrawIngredient(Rect rect, ThingDef def, int count)
    {
        BionixMenuStyle.Box(rect, BionixMenuStyle.Card, BionixMenuStyle.Border);
        Widgets.ThingIcon(new Rect(rect.x + 6, rect.y + 5, 35, 35), def);
        BionixMenuStyle.Label(new Rect(rect.x + 50, rect.y + 10, rect.width - 125, 27),
            def.LabelCap, BionixMenuStyle.Text);
        var amount = new Rect(rect.xMax - 68, rect.y + 7, 61, 31);
        BionixMenuStyle.Box(amount, BionixMenuStyle.Panel, BionixMenuStyle.Border);
        BionixMenuStyle.Label(amount, $"×{count}", BionixMenuStyle.Gold, GameFont.Small, TextAnchor.MiddleCenter);
    }

    private void PlanUpgrade()
    {
        var recipe = DefDatabase<RecipeDef>.GetNamedSilentFail("BionixUpgrade" + selectedDef.defName);
        if (recipe == null || targetLevel <= 1 || targetLevel > MaxLevel(selectedDef))
        { Messages.Message("BionixUpgradeInvalid".Translate(), MessageTypeDefOf.RejectInput); return; }
        if (bench.BillStack.Bills.OfType<Bill_BionixUpgrade>().Any(b => b.ModuleDef == selectedDef && b.TargetLevel == targetLevel))
        { Messages.Message("BionixUpgradeAlreadyPlanned".Translate(), MessageTypeDefOf.RejectInput); return; }
        bench.BillStack.AddBill(new Bill_BionixUpgrade(recipe, selectedDef, targetLevel));
        Messages.Message("BionixUpgradePlanned".Translate(), MessageTypeDefOf.TaskCompletion);
        Close();
    }

    private void DirectUpgrade()
    {
        if (!DebugSettings.ShowDevGizmos || selectedDef == null || targetLevel <= 1
            || targetLevel > MaxLevel(selectedDef)) return;
        Thing item = selectedItem?.Spawned == true ? selectedItem : ThingMaker.MakeThing(selectedDef);
        var mk = item.TryGetComp<CompBionixModuleLevel>();
        if (mk == null || mk.Level >= targetLevel) return;
        mk.Level = targetLevel;
        if (!item.Spawned && !GenPlace.TryPlaceThing(item, bench.Position, bench.Map, ThingPlaceMode.Near))
        { Messages.Message("BionixUpgradeInvalid".Translate(), MessageTypeDefOf.RejectInput); return; }
        Messages.Message("BionixUpgradeDirectDone".Translate(), MessageTypeDefOf.TaskCompletion);
    }
}
