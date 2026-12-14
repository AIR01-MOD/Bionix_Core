using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Bionix.Core;

/// <summary>Uses the carried stack count for a requested batch of nutrition-free capsules.</summary>
public sealed class Thing_BionixNichromeCapsule : ThingWithComps
{
    protected override void IngestedCalculateAmounts(Pawn ingester, float nutritionWanted,
        out int numTaken, out float nutritionIngested)
    {
        if (ingester?.jobs?.curJob?.def == JobDefOf.Ingest && ingester.jobs.curJob.ingestTotalCount)
        {
            numTaken = Math.Min(stackCount, Math.Max(1, def.ingestible.maxNumToIngestAtOnce));
            nutritionIngested = 0f;
            return;
        }
        base.IngestedCalculateAmounts(ingester, nutritionWanted, out numTaken, out nutritionIngested);
    }
}

/// <summary>Adds a manual batch command next to RimWorld's single-capsule command.</summary>
public sealed class FloatMenuOptionProvider_BionixNichromeBatch : FloatMenuOptionProvider
{
    protected override bool Drafted => true;
    protected override bool Undrafted => true;
    protected override bool Multiselect => false;

    protected override FloatMenuOption GetSingleOptionFor(Thing clickedThing, FloatMenuContext context)
    {
        if (clickedThing is not Thing_BionixNichromeCapsule || clickedThing.stackCount < 2) return null;
        Pawn pawn = context.FirstSelectedPawn;
        if (pawn == null || !clickedThing.IngestibleNow || !pawn.RaceProps.CanEverEat(clickedThing.def)
            || !pawn.DrugIsSuitable(clickedThing.def) || !pawn.CanReserveAndReach(clickedThing, PathEndMode.OnCell, Danger.Deadly))
            return null;
        int maximum = Math.Min(10, clickedThing.stackCount);
        return new FloatMenuOption("BionixNichromeTakeMultiple".Translate(), () =>
        {
            var options = new List<FloatMenuOption>(maximum - 1);
            for (int count = 2; count <= maximum; count++)
            {
                int amount = count;
                options.Add(new FloatMenuOption("BionixNichromeTakeCount".Translate(amount), () =>
                {
                    if (clickedThing.Destroyed || clickedThing.stackCount < amount) return;
                    clickedThing.SetForbidden(false);
                    Job job = JobMaker.MakeJob(JobDefOf.Ingest, clickedThing);
                    job.count = amount;
                    job.ingestTotalCount = true;
                    pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        });
    }
}

/// <summary>Applies a Nichrome dose through RimWorld's normal ingest job.</summary>
public sealed class IngestionOutcomeDoer_BionixNichrome : IngestionOutcomeDoer
{
    public string kind;

    protected override void DoIngestionOutcomeSpecial(Pawn pawn, Thing ingested, int ingestedCount)
    {
        if (BionixNichrome.Core(pawn) == null || BionixSettings.Current?.NichromeEnabled == false)
        {
            if (pawn.Faction == Faction.OfPlayer)
                Messages.Message("BionixNichromeNeedsCore".Translate(), MessageTypeDefOf.RejectInput);
            return;
        }
        BionixNichrome.ApplyDose(pawn, kind, ingestedCount);
    }
}
