using System;
using System.Linq;
using UnityEngine;
using Verse;

namespace Bionix.Core;

/// <summary>Keep recipe icons in sync with the final item graphics, including optional graphic replacers.</summary>
[StaticConstructorOnStartup]
internal static class BionixCraftIcons
{
    static BionixCraftIcons() => LongEventHandler.ExecuteWhenFinished(Refresh);

    private static void Refresh()
    {
        foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading
            .Where(d => d.GetModExtension<BionixPartExtension>() != null
                || d.GetModExtension<BionixModuleExtension>() != null))
        {
            try
            {
                if (def.graphic?.MatSingle?.mainTexture is not Texture2D texture) continue;
                def.uiIcon = texture;
                def.uiIconColor = def.graphic.MatSingle.color;
            }
            catch (Exception ex)
            {
                Log.Warning($"BioniXe: could not refresh craft icon for {def.defName}: {ex.Message}");
            }
        }
    }
}
