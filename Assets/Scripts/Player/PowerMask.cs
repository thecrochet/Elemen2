using UnityEngine;

// The powers you OWN for good (earned from the bosses), as a set of ticks.
//
// Each tick is the bit of the element's number in PowerUpType (Fire 0, Air 1, Earth 2, Water 3, Aether 5),
// so this list follows PowerUpType: when you add an element at the END of PowerUpType, add it here too.
[System.Flags]
public enum PowerMask
{
    None = 0,
    Fire = 1 << 0,
    Air = 1 << 1,
    Earth = 1 << 2,
    Water = 1 << 3,
    Aether = 1 << 5
}

public static class PowerMaskUtil
{
    // the bit of one element (None gives 0: the base ball is never "owned")
    public static int Bit(PowerUpType power)
    {
        return power == PowerUpType.None ? 0 : 1 << (int)power;
    }
}

// The BASE ELECTRICITY = the base skill WALL JUMP. It is not an element, so it has no bit in PowerMask.
// The Gold Halo ceremony at the end of the tutorial saves it (PowerUnlockCeremony, Power = None).
// Saved in the save file under "Unlocked_Electricity". "Clear Saved Powers" (new game) clears it too.
//
//   ElectricitySave.Unlock();   // the tutorial ceremony does this
//   ElectricitySave.Has();
public static class ElectricitySave
{
    private const string Key = "Unlocked_Electricity";

    public static bool Has()
    {
        return SaveFile.GetInt(Key, 0) == 1;
    }

    public static void Unlock()
    {
        Set(true);
    }

    public static void Set(bool owned)
    {
        if (Has() == owned) return;

        if (owned)
            SaveFile.SetInt(Key, 1);
        else
            SaveFile.DeleteKey(Key);

        SaveFile.Save();
    }

    public static void Clear()
    {
        Set(false);
    }
}

// Reads and writes the owned powers in the save file (SaveFile, key "Unlocked_Powers").
//
//   PowerSave.Unlock(PowerUpType.Fire);     // call this when a boss is beaten
//   PowerSave.Has(PowerUpType.Fire);
//   PowerSave.Clear();                      // start a new game (or use the menu Elemento > Clear Saved Powers)
public static class PowerSave
{
    private const string Key = "Unlocked_Powers";

    // always read from the file being played (it is in memory: cheap), so changing file changes the powers
    public static int Mask => SaveFile.GetInt(Key, 0);

    public static bool Has(PowerUpType power)
    {
        return (Mask & PowerMaskUtil.Bit(power)) != 0;
    }

    public static void Unlock(PowerUpType power)
    {
        int bit = PowerMaskUtil.Bit(power);
        if (bit == 0 || (Mask & bit) != 0) return;

        SaveFile.SetInt(Key, Mask | bit);
        SaveFile.Save();
    }

    // Takes one power away again (for testing: tick and untick a power in the Inspector)
    public static void Lock(PowerUpType power)
    {
        int bit = PowerMaskUtil.Bit(power);
        if (bit == 0 || (Mask & bit) == 0) return;

        SaveFile.SetInt(Key, Mask & ~bit);
        SaveFile.Save();
    }

    // Owned or not, in one call
    public static void Set(PowerUpType power, bool owned)
    {
        if (owned)
            Unlock(power);
        else
            Lock(power);
    }

    // All four elements at once (the same as having beaten every boss)
    public static void UnlockAll()
    {
        int all = PowerMaskUtil.Bit(PowerUpType.Fire) | PowerMaskUtil.Bit(PowerUpType.Air)
              | PowerMaskUtil.Bit(PowerUpType.Earth) | PowerMaskUtil.Bit(PowerUpType.Water);
        SaveFile.SetInt(Key, all);
        SaveFile.Save();
    }

    public static void Clear()
    {
        SaveFile.DeleteKey(Key);
        SaveFile.Save();

        ElectricitySave.Clear();   // a new game starts without the wall jump too
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Elemento/Clear Saved Powers")]
    private static void ClearFromMenu()
    {
        Clear();
        Debug.Log("Elemento: saved powers cleared.");
    }
#endif
}
