using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Bionix.Core;

public sealed class CompProperties_BionixNichromeInfo : CompProperties
{
    public CompProperties_BionixNichromeInfo() => compClass = typeof(CompBionixNichromeInfo);

    public override IEnumerable<StatDrawEntry> SpecialDisplayStats(StatRequest req)
        => req.HasThing ? System.Linq.Enumerable.Empty<StatDrawEntry>()
            : BionixNichromeInfo.Entries(req.Def as ThingDef);
}

public sealed class CompBionixNichromeInfo : ThingComp
{
    public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
        => BionixNichromeInfo.Entries(parent.def);
}

public static class BionixNichromeInfo
{
    public static IEnumerable<StatDrawEntry> Entries(ThingDef def)
    {
        if (def == null) yield break;
        bool raw = def.defName == "BionixNichromeRaw";
        bool refined = def.defName == "BionixNichromeRefined";
        bool cut = def.defName == "BionixNichromeCut";
        bool pure = def.defName == "BionixNichromePure";
        var category = DefDatabase<StatCategoryDef>.GetNamed("BionixModuleStats");
        yield return new StatDrawEntry(category, "BionixNichromeRestored".Translate(), raw ? "+100" : refined ? "+50" : "+10", "", 1000);
        yield return new StatDrawEntry(category, "BionixNichromePerformance".Translate(), pure ? "+10%" : "0%", "", 990);
        string margin = raw ? "BionixNichromeRawMargin".Translate().ToString()
            : cut ? "BionixNichromeCutMargin".Translate().ToString() : "0%";
        yield return new StatDrawEntry(category, "BionixNichromeRiskMargin".Translate(), margin, "", 980);
        string addiction = raw ? "10%" : cut ? "5%" : "1%";
        yield return new StatDrawEntry(category, "BionixNichromeAddictionChance".Translate(), addiction, "", 970);
    }
}
