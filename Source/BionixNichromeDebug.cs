using System;
using UnityEngine;
using Verse;

namespace Bionix.Core;

public sealed class Window_BionixNichromeDebug : Window
{
    private readonly Pawn pawn;
    private int current, maximum, low, high;
    private string currentBuffer, maximumBuffer, lowBuffer, highBuffer;

    public Window_BionixNichromeDebug(Pawn pawn)
    {
        this.pawn = pawn;
        current = (int)Math.Round(BionixNichrome.Core(pawn)?.Nichrome ?? 0f);
        maximum = BionixSettings.Current?.NichromeCapacity ?? 100;
        low = BionixSettings.Current?.NichromeLowMargin ?? 30;
        high = BionixSettings.Current?.NichromeHighMargin ?? 70;
        currentBuffer = current.ToString(); maximumBuffer = maximum.ToString();
        lowBuffer = low.ToString(); highBuffer = high.ToString();
        doCloseX = true;
    }

    public override Vector2 InitialSize => new Vector2(430f, 340f);

    public override void DoWindowContents(Rect rect)
    {
        Widgets.Label(new Rect(rect.x, rect.y, rect.width, 30), "BionixNichromeDebugTitle".Translate());
        DrawField(rect, 44, "BionixNichromeDebugCurrent".Translate(), ref current, ref currentBuffer, 0, 10000);
        DrawField(rect, 82, "BionixNichromeCapacity".Translate(), ref maximum, ref maximumBuffer, 1, 10000);
        DrawField(rect, 120, "BionixNichromeLowMargin".Translate(), ref low, ref lowBuffer, 0, 99);
        DrawField(rect, 158, "BionixNichromeHighMargin".Translate(), ref high, ref highBuffer, 1, 100);
        if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 80, rect.width, 32), "BionixNichromeDebugApply".Translate()))
            Apply();
        if (BionixMenuStyle.Button(new Rect(rect.x, rect.yMax - 40, rect.width, 32), "BionixNichromeDebugCrisis".Translate()))
        {
            Apply();
            BionixNichrome.StartCrisis(pawn, forced: true);
        }
    }

    private static void DrawField(Rect root, float y, string label, ref int value, ref string buffer, int min, int max)
    {
        Widgets.Label(new Rect(root.x, root.y + y, root.width - 112, 28), label);
        Widgets.TextFieldNumeric(new Rect(root.xMax - 105, root.y + y, 100, 28), ref value, ref buffer, min, max);
    }

    private void Apply()
    {
        var core = BionixNichrome.Core(pawn);
        if (core == null || BionixSettings.Current == null) return;
        BionixSettings.Current.NichromeCapacity = Math.Clamp(maximum, 1, 10000);
        BionixSettings.Current.NichromeLowMargin = Math.Clamp(low, 0, 99);
        BionixSettings.Current.NichromeHighMargin = Math.Clamp(high, BionixSettings.Current.NichromeLowMargin + 1, 100);
        core.Nichrome = Math.Clamp(current, 0, BionixSettings.Current.NichromeCapacity);
        BionixMath.NotifyChanged(pawn);
    }
}
