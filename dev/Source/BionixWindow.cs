using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Bionix.Core;

public sealed class Building_BionixOperationTable : Building_Bed
{
    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (var gizmo in base.GetGizmos()) yield return gizmo;
        yield return new Command_Action
        {
            defaultLabel = "BionixPlanSurgery".Translate(),
            defaultDesc = "BionixPlanSurgeryDesc".Translate(),
            icon = TexCommand.Install,
            action = () => Find.WindowStack.Add(new Window_Bionix(this))
        };
    }
}

/// <summary>Shared colors and card primitives for the Bionix planner.</summary>
internal static class BionixMenuStyle
{
    public static readonly Color Background = new Color(0.075f, 0.105f, 0.14f);
    public static readonly Color Panel = new Color(0.11f, 0.15f, 0.19f);
    public static readonly Color Card = new Color(0.15f, 0.20f, 0.24f);
    public static readonly Color Hover = new Color(0.19f, 0.26f, 0.30f);
    public static readonly Color Accent = new Color(0.31f, 0.80f, 0.76f);
    public static readonly Color Gold = new Color(0.98f, 0.75f, 0.35f);
    public static readonly Color Debug = new Color(0.76f, 0.30f, 0.32f);
    public static readonly Color Text = new Color(0.94f, 0.96f, 0.97f);
    public static readonly Color Muted = new Color(0.67f, 0.74f, 0.78f);
    public static readonly Color Border = new Color(0.27f, 0.35f, 0.39f);

    public static void Box(Rect rect, Color fill, Color border)
    {
        Widgets.DrawBoxSolid(rect, border);
        Widgets.DrawBoxSolid(rect.ContractedBy(1f), fill);
    }

    public static void Label(Rect rect, string value, Color color, GameFont font = GameFont.Small,
        TextAnchor anchor = TextAnchor.UpperLeft)
    {
        var oldColor = GUI.color;
        var oldFont = Verse.Text.Font;
        var oldAnchor = Verse.Text.Anchor;
        GUI.color = color;
        Verse.Text.Font = font;
        Verse.Text.Anchor = anchor;
        Widgets.Label(rect, value);
        GUI.color = oldColor;
        Verse.Text.Font = oldFont;
        Verse.Text.Anchor = oldAnchor;
    }

    public static bool Button(Rect rect, string value, bool selected = false, Color? tint = null, bool enabled = true)
    {
        bool hover = Mouse.IsOver(rect);
        Color active = tint ?? Accent;
        Box(rect, !enabled ? Panel : selected || tint.HasValue ? active : hover ? Hover : Card,
            !enabled ? Border : selected || tint.HasValue ? active : Border);
        Label(rect, value, !enabled ? Muted : selected ? Background : Text, GameFont.Small, TextAnchor.MiddleCenter);
        return enabled && Widgets.ButtonInvisible(rect);
    }
}

/// <summary>One planner for assembly, surgery, and direct debug edits.</summary>
public sealed partial class Window_Bionix : Window
{
    private sealed class SlotEdit
    {
        public bool Changed;
        public Thing Item;
        public ThingDef Def;
        public int Level = 1;
        public void Reset() { Changed = false; Item = null; Def = null; Level = 1; }
    }

    private sealed class PreviewSlots : IBionixSlots
    {
        public ThingDef Slot1 { get; set; }
        public ThingDef Slot2 { get; set; }
        public int Slot1Level { get; set; } = 1;
        public int Slot2Level { get; set; } = 1;
        public BionixSlotState Extra { get; set; } = new BionixSlotState();
    }

    private readonly Building_BionixWorkbench workbench;
    private readonly Building_BionixOperationTable operationTable;
    private readonly Pawn debugPawn;
    private Thing selectedItem;
    private ThingDef selectedPartDef;
    private Hediff selectedImplant;
    private Pawn selectedPawn;
    private readonly PreviewSlots definitionSlots = new PreviewSlots();
    private bool showInstalled;
    private bool showAllBionics;
    private bool showAllModules;
    private bool pawnDropdownOpen;
    private Vector2 pawnScroll;
    private Vector2 installSitesScroll;
    private int selectedSlot = 1;
    private readonly SlotEdit firstEdit = new SlotEdit();
    private readonly SlotEdit secondEdit = new SlotEdit();
    private readonly SlotEdit thirdEdit = new SlotEdit();
    private readonly SlotEdit fourthEdit = new SlotEdit();
    private readonly SlotEdit fifthEdit = new SlotEdit();
    private readonly SlotEdit[] extraEdits = Enumerable.Range(0, 5).Select(_ => new SlotEdit()).ToArray();
    private int plannedUnlockMask;
    private bool PendingUnlock(int index) => (plannedUnlockMask & BionixMath.SlotBit(index)) != 0;
    private int PendingUnlockCount => Enumerable.Range(1, 10).Count(PendingUnlock);
    private string itemSearch = "";
    private string moduleSearch = "";
    private Vector2 itemScroll;
    private Vector2 moduleScroll;
    private Vector2 statsScroll;
    private readonly Dictionary<ThingDef, int> debugModuleLevels = new Dictionary<ThingDef, int>();
    private static List<ThingDef> allBionics;
    private static List<ThingDef> allModules;
    private static readonly Dictionary<ThingDef, Thing> iconSamples = new Dictionary<ThingDef, Thing>();
    private static Thing IconSample(ThingDef def)
    {
        if (def == null) return null;
        if (!iconSamples.TryGetValue(def, out Thing item)) iconSamples[def] = item = ThingMaker.MakeThing(def);
        return item;
    }
    private string cachedBionicSearch;
    private bool cachedUnifyAlienParts;
    private string cachedModuleSearch;
    private List<ThingDef> matchingBionics;
    private List<ThingDef> matchingModules;
    private Map cachedItemMap;
    private List<Thing> cachedMapItems;
    private float cachedMapItemsAt = -1f;

    private List<Thing> MapBionixItems()
    {
        Map map = Map;
        float now = Time.realtimeSinceStartup;
        if (cachedMapItems != null && cachedItemMap == map && now - cachedMapItemsAt < 0.25f)
            return cachedMapItems;
        // GUI layout and repaint can run several times per frame. Refresh briefly
        // even while the game is paused so new items still appear in the planner.
        cachedItemMap = map;
        cachedMapItemsAt = now;
        cachedMapItems = map?.listerThings.AllThings.Where(t => t.def.GetModExtension<BionixPartExtension>() != null
            || t.def.GetModExtension<BionixModuleExtension>() != null).ToList() ?? new List<Thing>();
        return cachedMapItems;
    }

    private static List<ThingDef> AllBionics => allBionics ??= DefDatabase<ThingDef>.AllDefsListForReading
        .Where(d => d.GetModExtension<BionixPartExtension>() != null).OrderBy(d => d.label).ToList();
    private static List<ThingDef> AllModules => allModules ??= DefDatabase<ThingDef>.AllDefsListForReading
        .Where(d => d.GetModExtension<BionixModuleExtension>() != null).OrderBy(d => d.label).ToList();

    private List<ThingDef> MatchingBionics()
    {
        bool unified = BionixSettings.Current?.UnifyAlienParts ?? true;
        if (matchingBionics == null || cachedBionicSearch != itemSearch || cachedUnifyAlienParts != unified)
        {
            cachedBionicSearch = itemSearch;
            cachedUnifyAlienParts = unified;
            matchingBionics = AllBionics.Where(BionixAlienOrigins.IsActive).Where(d => d.LabelCap.ToString().IndexOf(itemSearch,
                StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }
        return matchingBionics;
    }

    private List<ThingDef> MatchingModules()
    {
        if (matchingModules == null || cachedModuleSearch != moduleSearch)
        {
            cachedModuleSearch = moduleSearch;
            matchingModules = AllModules.Where(d => BionixCustomModules.IsActive(d) && d.LabelCap.ToString().IndexOf(moduleSearch,
                StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(d => d.label).ToList();
        }
        return matchingModules;
    }

    public override Vector2 InitialSize => new Vector2(1280f, 780f);
    private Map Map => workbench?.Map ?? operationTable?.Map ?? selectedItem?.Map ?? debugPawn?.Map;
    private bool IsMedical => operationTable != null || debugPawn != null;
    private bool DirectDebug => workbench == null && operationTable == null && debugPawn == null;
    private IBionixSlots CurrentSlots => selectedItem?.TryGetComp<CompBionixSlots>() as IBionixSlots
        ?? selectedImplant as IBionixSlots ?? (selectedPartDef != null ? definitionSlots : null);
    private SlotEdit Edit(int index) => index switch
    { 1 => firstEdit, 2 => secondEdit, 3 => thirdEdit, 4 => fourthEdit, 5 => fifthEdit, _ => extraEdits[index - 6] };
    private List<Thing> ExtraItems() => Enumerable.Range(6, 5).Select(i => Edit(i).Item).ToList();
    private int ExtraChangeMask() => Enumerable.Range(6, 5).Where(i => Edit(i).Changed).Aggregate(0, (mask, i) => mask | BionixMath.SlotBit(i));
    private SlotEdit ActiveEdit => Edit(selectedSlot);
    private bool HasChanges => Enumerable.Range(1, 10).Any(i => Edit(i).Changed) || plannedUnlockMask != 0;

    public Window_Bionix(Building_BionixWorkbench bench) { workbench = bench; Setup(); }
    public Window_Bionix(Building_BionixOperationTable table)
    {
        operationTable = table;
        selectedPawn = table.Map?.mapPawns.FreeColonists.FirstOrDefault();
        Setup();
    }
    public Window_Bionix(Thing item) { selectedItem = item; Setup(); }
    public Window_Bionix(Pawn pawn, Hediff implant)
    {
        debugPawn = pawn;
        selectedPawn = pawn;
        selectedImplant = implant;
        showInstalled = implant != null;
        Setup();
    }
    private void Setup() { doCloseX = true; draggable = true; }

    public override void DoWindowContents(Rect root)
    {
        if (Map == null) { Widgets.Label(root, "BionixNoMap".Translate()); return; }
        Widgets.DrawBoxSolid(root, BionixMenuStyle.Background);
        BionixMenuStyle.Label(new Rect(root.x + 12, root.y + 3, root.width - 24, 34),
            DirectDebug ? "BionixDebugTitle".Translate() : IsMedical ? "BionixMedicalTitle".Translate() : "BionixWorkshopTitle".Translate(),
            BionixMenuStyle.Text, GameFont.Medium);
        if (operationTable != null && DebugSettings.ShowDevGizmos)
        {
            var testButton = new Rect(root.xMax - 244, root.y + 4, 230, 30);
            if (BionixMenuStyle.Button(testButton, "BionixDebugFillPawn".Translate(),
                tint: BionixMenuStyle.Debug, enabled: selectedPawn?.Spawned == true))
                DebugFillPawn();
            TooltipHandler.TipRegion(testButton, "BionixDebugFillPawnDesc".Translate());
        }
        float y = root.y + 42;
        if (IsMedical) { DrawPatientBar(new Rect(root.x, y, root.width, 54)); y += 62; }

        float gap = 10f;
        float leftWidth = Mathf.Max(250f, root.width * 0.245f);
        float rightWidth = Mathf.Max(310f, root.width * 0.285f);
        var left = new Rect(root.x, y, leftWidth, root.yMax - y - 8f);
        var right = new Rect(root.xMax - rightWidth, y, rightWidth, left.height);
        var center = new Rect(left.xMax + gap, y, right.x - left.xMax - gap * 2f, left.height);
        BionixMenuStyle.Box(left, BionixMenuStyle.Panel, BionixMenuStyle.Border);
        BionixMenuStyle.Box(center, BionixMenuStyle.Panel, BionixMenuStyle.Border);
        BionixMenuStyle.Box(right, BionixMenuStyle.Panel, BionixMenuStyle.Border);
        if (pawnDropdownOpen && IsMedical)
            DrawPawnDropdown(new Rect(root.x, root.y + 42, root.width, 54));
        else
        {
            DrawInventory(left.ContractedBy(10));
            DrawCenter(center.ContractedBy(12));
            DrawModules(right.ContractedBy(10));
        }
    }

    private void DrawPatientBar(Rect rect)
    {
        BionixMenuStyle.Box(rect, BionixMenuStyle.Card, BionixMenuStyle.Border);
        var picker = new Rect(rect.x + 5, rect.y + 5, 290, rect.height - 10);
        BionixMenuStyle.Box(picker, Mouse.IsOver(picker) ? BionixMenuStyle.Hover : BionixMenuStyle.Panel, BionixMenuStyle.Border);
        if (selectedPawn != null) Widgets.ThingIcon(new Rect(picker.x + 3, picker.y + 2, 39, 39), selectedPawn);
        BionixMenuStyle.Label(new Rect(picker.x + 47, picker.y + 9, picker.width - 70, 27),
            selectedPawn?.LabelShortCap ?? "-", BionixMenuStyle.Text);
        BionixMenuStyle.Label(new Rect(picker.xMax - 23, picker.y + 8, 19, 27), "▾", BionixMenuStyle.Accent);
        if (Widgets.ButtonInvisible(picker)) pawnDropdownOpen = !pawnDropdownOpen;
        if (selectedPawn == null) return;
        int maximum = BionixMath.Maximum(selectedPawn);
        int used = BionixMath.Used(selectedPawn);
        int extraUse = 0, extraMax = 0;
        if (CurrentSlots != null)
        {
            ThingDef part = selectedItem?.def ?? selectedPartDef
                ?? selectedImplant?.def.GetModExtension<BionixPartExtension>()?.itemDef;
            if (part != null)
            {
                var preview = PreviewConfiguration();
                if (selectedImplant is IBionixSlots installed)
                {
                    extraUse = BionixMath.UsageFor(part, preview) - BionixMath.UsageFor(selectedImplant.def, installed);
                    extraMax = BionixMath.CapacityFor(part, preview) - BionixMath.CapacityFor(selectedImplant.def, installed);
                }
                else
                {
                    extraUse = BionixMath.UsageFor(part, preview);
                    extraMax = BionixMath.CapacityFor(part, preview);
                }
                float currentGlobalReduction = BionixMath.SystemModulePercent(selectedPawn, "GlobalEnergy");
                float projectedGlobalReduction = part.defName == "BionixCore"
                    ? BionixMath.SystemModulePercent(part, preview, "GlobalEnergy")
                    : currentGlobalReduction;
                if (currentGlobalReduction > 0f || projectedGlobalReduction > 0f)
                {
                    int rawUsed = BionixMath.Installed(selectedPawn).Where(h => h is IBionixSlots)
                        .Sum(h => BionixMath.UsageFor(h.def, (IBionixSlots)h));
                    extraUse = (int)Math.Round((rawUsed + extraUse) * (1f - projectedGlobalReduction / 100f)) - used;
                }
            }
        }
        bool projectedOverload = used + extraUse > maximum + extraMax;
        BionixMenuStyle.Label(new Rect(picker.xMax + 14, rect.y + 14, 120, 29),
            $"{used} / {maximum}", used > maximum ? BionixMenuStyle.Debug : BionixMenuStyle.Text);
        if (extraUse != 0)
            BionixMenuStyle.Label(new Rect(picker.xMax + 138, rect.y + 14, 95, 29),
                $"({extraUse:+#;-#;0})", projectedOverload ? BionixMenuStyle.Debug : new Color(1f, 0.58f, 0.14f));
        var bar = new Rect(picker.xMax + 240, rect.y + 11, rect.xMax - picker.xMax - 252, 32);
        BionixMenuStyle.Box(bar, BionixMenuStyle.Background, BionixMenuStyle.Border);
        int scale = Math.Max(1, Math.Max(maximum, maximum + extraMax));
        float fraction = Mathf.Clamp01((float)used / scale);
        if (fraction > 0) Widgets.DrawBoxSolid(new Rect(bar.x + 2, bar.y + 2, (bar.width - 4) * fraction, bar.height - 4),
            used > maximum ? BionixMenuStyle.Debug : BionixMenuStyle.Accent);
        if (extraUse > 0)
        {
            float after = Mathf.Clamp01((float)(used + extraUse) / scale);
            Widgets.DrawBoxSolid(new Rect(bar.x + 2 + (bar.width - 4) * fraction, bar.y + 2,
                (bar.width - 4) * Math.Max(0f, after - fraction), bar.height - 4),
                projectedOverload ? BionixMenuStyle.Debug : new Color(1f, 0.58f, 0.14f));
        }
        if (projectedOverload)
        {
            bool hasCore = BionixNichrome.Core(selectedPawn) != null
                || selectedImplant == null && (selectedItem?.def ?? selectedPartDef)?.defName == "BionixCore";
            string warning = hasCore && BionixSettings.Current?.NichromeEnabled != false
                ? "BionixNichromeUseMult".Translate(BionixNichrome.OverloadMultiplier(used + extraUse, maximum + extraMax))
                : "BionixNotEnoughEnergy".Translate();
            BionixMenuStyle.Label(bar, warning, Color.red, GameFont.Small, TextAnchor.MiddleCenter);
        }
    }

    private void DrawPawnDropdown(Rect bar)
    {
        var pawns = Map.mapPawns.FreeColonists.ToList();
        float height = Mathf.Min(300f, pawns.Count * 49f + 8f);
        var popup = new Rect(bar.x + 5, bar.yMax + 3, 290, height);
        BionixMenuStyle.Box(popup, BionixMenuStyle.Panel, BionixMenuStyle.Accent);
        var view = popup.ContractedBy(4);
        Widgets.BeginScrollView(view, ref pawnScroll,
            new Rect(0, 0, view.width - 17, Mathf.Max(view.height, pawns.Count * 49f)));
        for (int i = 0; i < pawns.Count; i++)
        {
            Pawn pawn = pawns[i];
            var row = new Rect(0, i * 49f, view.width - 19, 45);
            bool hovered = Mouse.IsOver(row);
            BionixMenuStyle.Box(row, pawn == selectedPawn || hovered ? BionixMenuStyle.Hover : BionixMenuStyle.Card,
                pawn == selectedPawn || hovered ? BionixMenuStyle.Accent : BionixMenuStyle.Border);
            Widgets.ThingIcon(new Rect(row.x + 4, row.y + 3, 39, 39), pawn);
            BionixMenuStyle.Label(new Rect(row.x + 49, row.y + 9, row.width - 54, 28), pawn.LabelShortCap,
                BionixMenuStyle.Text);
            if (Widgets.ButtonInvisible(row))
            {
                selectedPawn = pawn;
                selectedImplant = null;
                selectedItem = null;
                selectedPartDef = null;
                showInstalled = false;
                pawnDropdownOpen = false;
                ResetEdits();
            }
        }
        Widgets.EndScrollView();
    }

}
