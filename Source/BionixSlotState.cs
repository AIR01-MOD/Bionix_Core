using System;
using System.Collections.Generic;
using Verse;

namespace Bionix.Core;

/// <summary>Additional slots and the per-item crafting quality. Slots 1 and 2 retain their old save keys.</summary>
public sealed class BionixSlotState : IExposable
{
    public ThingDef Slot3;
    public ThingDef Slot4;
    public ThingDef Slot5;
    public ThingDef Slot6, Slot7, Slot8, Slot9, Slot10;
    public int Level3 = 1;
    public int Level4 = 1;
    public int Level5 = 1;
    public int Level6 = 1, Level7 = 1, Level8 = 1, Level9 = 1, Level10 = 1;
    public int Unlocked;
    public int UnlockedMask;
    public int BoostedSlot;
    public float Boost = 1f;
    public float Boost1 = 1f;
    public float Boost2 = 1f;
    public float Boost3 = 1f;
    public float Boost4 = 1f;
    public float Boost5 = 1f;
    public float Boost6 = 1f, Boost7 = 1f, Boost8 = 1f, Boost9 = 1f, Boost10 = 1f;
    public bool QualityRolled;
    public List<string> RarityIds = new List<string>();

    public string SlotRarity(int index) => index >= 1 && index <= RarityIds.Count ? RarityIds[index - 1] : null;
    public void SetSlotRarity(int index, string id)
    {
        if (index < 1 || index > 10) return;
        while (RarityIds.Count < 10) RarityIds.Add(null);
        RarityIds[index - 1] = id;
    }

    public float SlotBoost(int index) => index switch
    { 1 => Boost1, 2 => Boost2, 3 => Boost3, 4 => Boost4, 5 => Boost5, 6 => Boost6, 7 => Boost7, 8 => Boost8, 9 => Boost9, 10 => Boost10, _ => 1f };
    public void SetSlotBoost(int index, float value)
    {
        value = Math.Max(1f, value);
        switch (index)
        { case 1: Boost1 = value; break; case 2: Boost2 = value; break; case 3: Boost3 = value; break;
          case 4: Boost4 = value; break; case 5: Boost5 = value; break; case 6: Boost6 = value; break;
          case 7: Boost7 = value; break; case 8: Boost8 = value; break; case 9: Boost9 = value; break; case 10: Boost10 = value; break; }
    }

    public ThingDef Get(int index) => index switch { 3 => Slot3, 4 => Slot4, 5 => Slot5, 6 => Slot6, 7 => Slot7, 8 => Slot8, 9 => Slot9, 10 => Slot10, _ => null };
    public int Level(int index) => index switch { 3 => Level3, 4 => Level4, 5 => Level5, 6 => Level6, 7 => Level7, 8 => Level8, 9 => Level9, 10 => Level10, _ => 1 };
    public void Set(int index, ThingDef value)
    {
        switch (index) { case 3: Slot3 = value; break; case 4: Slot4 = value; break; case 5: Slot5 = value; break;
            case 6: Slot6 = value; break; case 7: Slot7 = value; break; case 8: Slot8 = value; break; case 9: Slot9 = value; break; case 10: Slot10 = value; break; }
    }
    public void SetLevel(int index, int value)
    {
        value = Math.Clamp(value, 1, 10);
        switch (index) { case 3: Level3 = value; break; case 4: Level4 = value; break; case 5: Level5 = value; break;
            case 6: Level6 = value; break; case 7: Level7 = value; break; case 8: Level8 = value; break; case 9: Level9 = value; break; case 10: Level10 = value; break; }
    }
    public BionixSlotState Copy() => new BionixSlotState
    {
        Slot3 = Slot3, Slot4 = Slot4, Slot5 = Slot5,
        Slot6 = Slot6, Slot7 = Slot7, Slot8 = Slot8, Slot9 = Slot9, Slot10 = Slot10,
        Level3 = Level3, Level4 = Level4, Level5 = Level5,
        Level6 = Level6, Level7 = Level7, Level8 = Level8, Level9 = Level9, Level10 = Level10,
        Unlocked = Unlocked, UnlockedMask = UnlockedMask,
        BoostedSlot = BoostedSlot, Boost = Boost,
        Boost1 = Boost1, Boost2 = Boost2, Boost3 = Boost3, Boost4 = Boost4, Boost5 = Boost5,
        Boost6 = Boost6, Boost7 = Boost7, Boost8 = Boost8, Boost9 = Boost9, Boost10 = Boost10,
        QualityRolled = QualityRolled, RarityIds = new List<string>(RarityIds)
    };
    public void ExposeData()
    {
        Scribe_Defs.Look(ref Slot3, "slot3");
        Scribe_Defs.Look(ref Slot4, "slot4");
        Scribe_Defs.Look(ref Slot5, "slot5");
        Scribe_Defs.Look(ref Slot6, "slot6"); Scribe_Defs.Look(ref Slot7, "slot7"); Scribe_Defs.Look(ref Slot8, "slot8");
        Scribe_Defs.Look(ref Slot9, "slot9"); Scribe_Defs.Look(ref Slot10, "slot10");
        Scribe_Values.Look(ref Level3, "level3", 1);
        Scribe_Values.Look(ref Level4, "level4", 1);
        Scribe_Values.Look(ref Level5, "level5", 1);
        Scribe_Values.Look(ref Level6, "level6", 1); Scribe_Values.Look(ref Level7, "level7", 1); Scribe_Values.Look(ref Level8, "level8", 1);
        Scribe_Values.Look(ref Level9, "level9", 1); Scribe_Values.Look(ref Level10, "level10", 1);
        Scribe_Values.Look(ref Unlocked, "unlocked");
        Scribe_Values.Look(ref UnlockedMask, "unlockedMask");
        Scribe_Values.Look(ref BoostedSlot, "boostedSlot");
        Scribe_Values.Look(ref Boost, "boost", 1f);
        Scribe_Values.Look(ref Boost1, "boost1", 1f);
        Scribe_Values.Look(ref Boost2, "boost2", 1f);
        Scribe_Values.Look(ref Boost3, "boost3", 1f);
        Scribe_Values.Look(ref Boost4, "boost4", 1f);
        Scribe_Values.Look(ref Boost5, "boost5", 1f);
        Scribe_Values.Look(ref Boost6, "boost6", 1f); Scribe_Values.Look(ref Boost7, "boost7", 1f); Scribe_Values.Look(ref Boost8, "boost8", 1f);
        Scribe_Values.Look(ref Boost9, "boost9", 1f); Scribe_Values.Look(ref Boost10, "boost10", 1f);
        Scribe_Values.Look(ref QualityRolled, "qualityRolled");
        Scribe_Collections.Look(ref RarityIds, "rarityIds", LookMode.Value);
        RarityIds ??= new List<string>();
        if (Scribe.mode == LoadSaveMode.PostLoadInit && BoostedSlot > 0)
        {
            SetSlotBoost(BoostedSlot, Boost);
            BoostedSlot = 0;
            Boost = 1f;
        }
        Level3 = Math.Clamp(Level3, 1, 10); Level4 = Math.Clamp(Level4, 1, 10); Level5 = Math.Clamp(Level5, 1, 10);
        Level6 = Math.Clamp(Level6, 1, 10); Level7 = Math.Clamp(Level7, 1, 10); Level8 = Math.Clamp(Level8, 1, 10);
        Level9 = Math.Clamp(Level9, 1, 10); Level10 = Math.Clamp(Level10, 1, 10);
    }
}
