using System.Collections.Generic;
using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace Bionix.Core;

public sealed class Building_BionixWorkbench : Building_WorkTable
{
    public Thing_BionixUnfinished PendingUnfinished;
    public Thing PendingItem;
    public Thing PendingModule1;
    public Thing PendingModule2;
    public Thing PendingModule3;
    public Thing PendingModule4;
    public Thing PendingModule5;
    public List<Thing> PendingExtraModules = new List<Thing>();
    public int PendingExtraChangeMask;
    public bool PendingChange1;
    public bool PendingChange2;
    public bool PendingChange3;
    public bool PendingChange4;
    public bool PendingChange5;
    public int PendingUnlock;
    public int PendingUnlockMask;
    public Thing PendingModule(int index) => index switch
    { 1 => PendingModule1, 2 => PendingModule2, 3 => PendingModule3, 4 => PendingModule4, 5 => PendingModule5, _ => index <= 10 && PendingExtraModules.Count > index - 6 ? PendingExtraModules[index - 6] : null };
    public bool PendingChange(int index) => index switch
    { 1 => PendingChange1, 2 => PendingChange2, 3 => PendingChange3, 4 => PendingChange4, 5 => PendingChange5, _ => (PendingExtraChangeMask & BionixMath.SlotBit(index)) != 0 };

    // Read the original one-slot queue from existing saves, then migrate it.
    private Thing legacyPendingModule;
    private int legacyPendingSlot;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref PendingUnfinished, "bionixPendingUnfinished");
        Scribe_References.Look(ref PendingItem, "bionixPendingItem");
        Scribe_References.Look(ref PendingModule1, "bionixPendingModule1");
        Scribe_References.Look(ref PendingModule2, "bionixPendingModule2");
        Scribe_References.Look(ref PendingModule3, "bionixPendingModule3");
        Scribe_References.Look(ref PendingModule4, "bionixPendingModule4");
        Scribe_References.Look(ref PendingModule5, "bionixPendingModule5");
        Scribe_Collections.Look(ref PendingExtraModules, "bionixPendingExtraModules", LookMode.Reference);
        Scribe_Values.Look(ref PendingExtraChangeMask, "bionixPendingExtraChangeMask");
        PendingExtraModules ??= new List<Thing>();
        Scribe_Values.Look(ref PendingChange1, "bionixPendingChange1");
        Scribe_Values.Look(ref PendingChange2, "bionixPendingChange2");
        Scribe_Values.Look(ref PendingChange3, "bionixPendingChange3");
        Scribe_Values.Look(ref PendingChange4, "bionixPendingChange4");
        Scribe_Values.Look(ref PendingChange5, "bionixPendingChange5");
        Scribe_Values.Look(ref PendingUnlock, "bionixPendingUnlock");
        Scribe_Values.Look(ref PendingUnlockMask, "bionixPendingUnlockMask");
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            Scribe_References.Look(ref legacyPendingModule, "bionixPendingModule");
            Scribe_Values.Look(ref legacyPendingSlot, "bionixPendingSlot");
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit && legacyPendingSlot != 0)
        {
            PendingChange1 = legacyPendingSlot == 1;
            PendingChange2 = legacyPendingSlot == 2;
            if (PendingChange1) PendingModule1 = legacyPendingModule;
            if (PendingChange2) PendingModule2 = legacyPendingModule;
            legacyPendingSlot = 0;
            legacyPendingModule = null;
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit && PendingUnlockMask == 0 && PendingUnlock > 0)
            PendingUnlockMask = BionixMath.SlotBit(PendingUnlock);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            BionixUnfinishedBillMigration.Upgrade(BillStack);
            BionixRecipes.AllowBillIngredients(BillStack);
        }
    }

    public void Queue(Thing item, bool change1, Thing module1, bool change2, Thing module2,
        bool change3 = false, Thing module3 = null, bool change4 = false, Thing module4 = null,
        bool change5 = false, Thing module5 = null, int unlockMask = 0, List<Thing> extraModules = null, int extraChangeMask = 0)
    {
        PendingItem = item;
        PendingChange1 = change1;
        PendingChange2 = change2;
        PendingModule1 = module1;
        PendingModule2 = module2;
        PendingChange3 = change3; PendingModule3 = module3;
        PendingChange4 = change4; PendingModule4 = module4;
        PendingChange5 = change5; PendingModule5 = module5;
        PendingExtraModules = extraModules ?? new List<Thing>(); PendingExtraChangeMask = extraChangeMask;
        PendingUnlockMask = unlockMask;
        PendingUnlock = 0;
    }

    public void ClearQueue()
    {
        PendingUnfinished = null;
        PendingItem = null;
        PendingModule1 = null;
        PendingModule2 = null;
        PendingModule3 = PendingModule4 = PendingModule5 = null;
        PendingExtraModules.Clear(); PendingExtraChangeMask = 0;
        PendingChange1 = false;
        PendingChange2 = false;
        PendingChange3 = PendingChange4 = PendingChange5 = false;
        PendingUnlock = 0;
        PendingUnlockMask = 0;
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (var gizmo in base.GetGizmos()) yield return gizmo;
        yield return new Command_Action
        {
            defaultLabel = "BionixConfigure".Translate(),
            defaultDesc = "BionixConfigureDesc".Translate(),
            icon = TexCommand.Install,
            action = () => Find.WindowStack.Add(new Window_Bionix(this))
        };
        if (PendingItem != null || PendingUnfinished != null)
            yield return new Command_Action { defaultLabel = "BionixCancelTask".Translate(), action = () =>
            {
                if (PendingUnfinished != null && !PendingUnfinished.Destroyed) PendingUnfinished.Destroy(DestroyMode.Cancel);
                else ClearQueue();
            } };
    }
}

/// <summary>Finds one saved assembly request per workbench for the Crafting work type.</summary>
public sealed class WorkGiver_BionixAssemble : WorkGiver_Scanner
{
    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        => pawn.Map.listerBuildings.allBuildingsColonist;

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (t is not Building_BionixWorkbench bench) return false;
        if (bench.PendingUnfinished?.Spawned == true)
            return pawn.CanReserveAndReach(bench, PathEndMode.InteractionCell, Danger.Some)
                && pawn.CanReserve(bench.PendingUnfinished)
                && HasUnlockResources(bench, pawn);
        if (bench.PendingItem?.Spawned != true || (!Enumerable.Range(1, 10).Any(bench.PendingChange)
            && !Enumerable.Range(1, 10).Any(i => (bench.PendingUnlockMask & BionixMath.SlotBit(i)) != 0
                && !BionixMath.IsSlotUnlocked(bench.PendingItem.def,
                    bench.PendingItem.TryGetComp<CompBionixSlots>(), i)))) return false;
        var modules = Enumerable.Range(1, 10).Select(bench.PendingModule).Where(m => m != null).ToList();
        var currentSlots = bench.PendingItem.TryGetComp<CompBionixSlots>();
        var plannedDefs = Enumerable.Range(1, BionixMath.MaximumSlots(bench.PendingItem.def))
            .Select(i => bench.PendingChange(i) ? bench.PendingModule(i)?.def
                : currentSlots == null ? null : BionixMath.GetSlot(currentSlots, i));
        if (modules.Any(m => !m.Spawned || !BionixMath.CanInstall(bench.PendingItem.def, m.def))
            || modules.Distinct().Count() != modules.Count
            || BionixMath.HasDuplicateUniqueModule(bench.PendingItem.def, plannedDefs)) return false;
        if (!HasUnlockResources(bench, pawn)) return false;
        var power = bench.GetComp<CompPowerTrader>();
        if (power != null && !power.PowerOn) return false;
        return pawn.CanReserveAndReach(bench, PathEndMode.InteractionCell, Danger.Some)
            && pawn.CanReserveAndReach(bench.PendingItem, PathEndMode.ClosestTouch, Danger.Some)
            && modules.All(m => pawn.CanReserveAndReach(m, PathEndMode.ClosestTouch, Danger.Some));
    }

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (!HasJobOnThing(pawn, t, forced)) return null;
        var bench = (Building_BionixWorkbench)t;
        var job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("BionixAssemble"), bench, (Thing)bench.PendingUnfinished ?? bench.PendingItem,
            Enumerable.Range(1, 10).Select(bench.PendingModule).FirstOrDefault(m => m != null));
        job.count = 1; // StartCarryThing rejects Job.count == -1.
        return job;
    }

    public static bool HasUnlockResources(Building_BionixWorkbench bench, Pawn worker)
    {
        if (bench.PendingItem?.TryGetComp<CompBionixSlots>() is not { } slots) return false;
        int unlockCount = Enumerable.Range(1, 10).Count(i => (bench.PendingUnlockMask & BionixMath.SlotBit(i)) != 0
            && !BionixMath.IsSlotUnlocked(bench.PendingItem.def, slots, i));
        foreach (var pair in new[] { (ThingDefOf.Gold, false), (ThingDefOf.ComponentSpacer, true) })
        {
            int cost = unlockCount * BionixMath.UnlockCost(1, pair.Item2);
            if (cost == 0) continue;
            int available = bench.Map.listerThings.ThingsOfDef(pair.Item1)
                .Where(t => t.Spawned && !t.IsForbidden(Faction.OfPlayer)
                    && (worker == null || worker.CanReserveAndReach(t, PathEndMode.ClosestTouch, Danger.Some)))
                .Sum(t => t.stackCount);
            if (available < cost) return false;
        }
        return true;
    }
}

/// <summary>Hauls the chosen implant and module to the bench, works, then saves the result.</summary>
public sealed class JobDriver_BionixAssemble : JobDriver
{
    private Building_BionixWorkbench Bench => (Building_BionixWorkbench)job.GetTarget(TargetIndex.A).Thing;
    private Thing_BionixUnfinished Unfinished => Bench.PendingUnfinished;
    private Thing Item => Unfinished?.Item ?? job.GetTarget(TargetIndex.B).Thing;
    private Thing Module1 => Unfinished?.Module1 ?? Bench.PendingModule1;
    private Thing Module2 => Unfinished?.Module2 ?? Bench.PendingModule2;
    private Thing Module(int index) => Unfinished == null ? Bench.PendingModule(index) : index switch
    { 1 => Unfinished.Module1, 2 => Unfinished.Module2, 3 => Unfinished.Module3,
        4 => Unfinished.Module4, 5 => Unfinished.Module5, _ => index <= 10 && Unfinished.ExtraModules.Count > index - 6 ? Unfinished.ExtraModules[index - 6] : null };

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(Bench, job, 1, -1, null, errorOnFailed)
            && pawn.Reserve(job.GetTarget(TargetIndex.B).Thing, job, 1, 1, null, errorOnFailed)
            && (Unfinished != null || Enumerable.Range(1, 10).All(i => Module(i) == null
                || pawn.Reserve(Module(i), job, 1, 1, null, errorOnFailed)));
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDestroyedOrNull(TargetIndex.A);
        this.FailOn(() => (Unfinished == null && Bench.PendingItem != Item)
            || Enumerable.Range(1, 10).Any(i => Module(i)?.Destroyed == true));
        this.FailOn(() =>
        {
            var power = Bench.GetComp<CompPowerTrader>();
            return power != null && !power.PowerOn;
        });

        if (Unfinished == null)
        {
            yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch);
            yield return Toils_Haul.StartCarryThing(TargetIndex.B);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
            yield return Toils_Haul.DropCarriedThing();
            for (int i = 1; i <= 10; i++)
            {
                Thing module = Module(i);
                if (module == null) continue;
                yield return Toils_General.Do(() => job.SetTarget(TargetIndex.C, module));
                yield return Toils_Goto.GotoThing(TargetIndex.C, PathEndMode.ClosestTouch);
                yield return Toils_Haul.StartCarryThing(TargetIndex.C);
                yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
                yield return Toils_Haul.DropCarriedThing();
            }
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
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
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
        var speedDef = DefDatabase<StatDef>.GetNamedSilentFail("BionixCraftSpeed");
        float speed = Math.Max(0.1f, speedDef == null ? 1f : pawn.GetStatValue(speedDef));
        var work = Toils_General.WaitWith(TargetIndex.A,
            Math.Max(1, (int)Math.Ceiling((Unfinished?.workLeft ?? 1200f) / speed)), useProgressBar: true);
        work.tickAction = () => { if (Unfinished != null) Unfinished.workLeft = Math.Max(0f, Unfinished.workLeft - speed); };
        yield return work;
        yield return Toils_General.Do(() =>
        {
            var unfinished = Unfinished;
            if (unfinished == null || !unfinished.Spawned) return;
            var slots = Item?.TryGetComp<CompBionixSlots>();
            if (slots == null) return;
            if (!WorkGiver_BionixAssemble.HasUnlockResources(Bench, pawn)) return;
            int unlockCount = Enumerable.Range(1, 10).Count(i => (Bench.PendingUnlockMask & BionixMath.SlotBit(i)) != 0
                && !BionixMath.IsSlotUnlocked(Item.def, slots, i));
            foreach (var pair in new[] { (ThingDefOf.Gold, false), (ThingDefOf.ComponentSpacer, true) })
            {
                int remaining = unlockCount * BionixMath.UnlockCost(1, pair.Item2);
                foreach (var stack in Bench.Map.listerThings.ThingsOfDef(pair.Item1)
                    .Where(t => t.Spawned && !t.IsForbidden(Faction.OfPlayer)).ToList())
                {
                    int take = Math.Min(remaining, stack.stackCount);
                    if (take > 0) { stack.SplitOff(take).Destroy(DestroyMode.Vanish); remaining -= take; }
                    if (remaining == 0) break;
                }
            }
            unfinished.Release(Item);
            foreach (int i in Enumerable.Range(1, 10).Where(i => (Bench.PendingUnlockMask & BionixMath.SlotBit(i)) != 0))
                BionixMath.UnlockSlot(Item.def, slots, i);
            for (int i = 1; i <= 10; i++) ApplySlot(slots, i, Bench.PendingChange(i), Module(i));
            unfinished.ingredients.Clear();
            unfinished.Destroy(DestroyMode.Vanish);
            Bench.PendingUnfinished = null;
            pawn.skills?.Learn(SkillDefOf.Crafting, 300f);
            Bench.ClearQueue();
        });
    }

    private void CreateUnfinished()
    {
        if (Bench.PendingUnfinished != null || Item?.Spawned != true) return;
        var unfinished = (Thing_BionixUnfinished)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("BionixUnfinishedWork"));
        unfinished.Item = Item;
        unfinished.Module1 = Module1;
        unfinished.Module2 = Module2;
        unfinished.Module3 = Module(3);
        unfinished.Module4 = Module(4);
        unfinished.Module5 = Module(5);
        unfinished.ExtraModules = Enumerable.Range(6, 5).Select(Module).ToList();
        unfinished.Workbench = Bench;
        unfinished.Creator = pawn;
        unfinished.workLeft = 1200f;
        GenSpawn.Spawn(unfinished, Bench.Position, Bench.Map);
        unfinished.Hold(Item);
        unfinished.Hold(Module1);
        unfinished.Hold(Module2);
        unfinished.Hold(Module(3));
        unfinished.Hold(Module(4));
        unfinished.Hold(Module(5));
        foreach (int i in Enumerable.Range(6, 5)) unfinished.Hold(Module(i));
        Bench.PendingUnfinished = unfinished;
    }

    private void ApplySlot(CompBionixSlots slots, int index, bool changed, Thing module)
    {
        if (!changed) return;
        var previous = BionixMath.GetSlot(slots, index);
        if (previous != null)
            BionixSurgeryUtil.ReturnModule(previous, pawn, BionixMath.GetSlotLevel(slots, index));
        BionixMath.SetSlot(slots, index, module?.def);
        BionixMath.SetSlotLevel(slots, index, module?.TryGetComp<CompBionixModuleLevel>()?.Level ?? 1);
        module?.Destroy(DestroyMode.Vanish);
    }
}
