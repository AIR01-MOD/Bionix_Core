using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Bionix.Core;

public sealed class Window_BionixStatPicker : Window
{
    private readonly ThingDef module;
    private string search = "";
    private Vector2 scroll;
    public override Vector2 InitialSize => new Vector2(620, 640);

    public Window_BionixStatPicker(ThingDef module)
    { this.module = module; doCloseX = true; draggable = true; }

    public override void DoWindowContents(Rect rect)
    {
        Widgets.DrawBoxSolid(rect, BionixMenuStyle.Background);
        BionixMenuStyle.Label(new Rect(rect.x + 8, rect.y + 5, rect.width - 16, 30),
            "BionixCustomChooseStat".Translate(), BionixMenuStyle.Text, GameFont.Medium);
        search = Widgets.TextField(new Rect(rect.x + 8, rect.y + 42, rect.width - 16, 32), search);
        var existing = BionixMath.WorkStats(module).Select(s => s.stat).ToHashSet();
        var stats = DefDatabase<StatDef>.AllDefsListForReading
            .Where(s => (s.category?.defName?.StartsWith("Pawn", StringComparison.Ordinal) == true
                    || s.category?.defName?.StartsWith("BasicsPawn", StringComparison.Ordinal) == true
                    || s.category?.defName is "CapacityEffects" or "Meditation") && !existing.Contains(s)
                && s.LabelCap.ToString().IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
            .OrderBy(s => s.label).ToList();
        var area = new Rect(rect.x + 8, rect.y + 82, rect.width - 16, rect.height - 90);
        var view = new Rect(0, 0, area.width - 18, Mathf.Max(area.height, stats.Count * 39));
        Widgets.BeginScrollView(area, ref scroll, view);
        for (int i = 0; i < stats.Count; i++)
        {
            var stat = stats[i];
            if (BionixMenuStyle.Button(new Rect(0, i * 39, view.width, 35), stat.LabelCap.ToString()))
            {
                BionixSettings.Current.ModuleStatPercent[module.defName + "." + stat.defName] = 0f;
                BionixSettings.BalanceRevision++;
                Close();
                break;
            }
        }
        Widgets.EndScrollView();
    }
}
