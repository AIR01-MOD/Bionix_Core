using System.Linq;
using RimWorld;
using Verse;

namespace Bionix.Core;

public sealed class StatWorker_BionixGlobalPerformance : StatWorker
{
    public override bool ShouldShowFor(StatRequest req)
        => req.Thing is Pawn pawn && BionixMath.Installed(pawn).Any();

    public override float GetValueUnfinalized(StatRequest req, bool applyPostProcess = true)
        => req.Thing is Pawn pawn ? BionixNichrome.PerformanceFactor(pawn) : 1f;
}
