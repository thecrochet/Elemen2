using UnityEngine;

// Remembers which power cards the player has already seen (once per save file).
// Key: PowerCard_<Element>  (PowerCard_None = the Base / Ion Surge card)
// Read only when a gate is crossed, never every frame.
public static class PowerCardSave
{
    private const string Prefix = "PowerCard_";

    public static bool Seen(PowerUpType element)
    {
        return SaveFile.GetInt(Prefix + element, 0) == 1;
    }

    public static void MarkSeen(PowerUpType element)
    {
        SaveFile.SetInt(Prefix + element, 1);
        SaveFile.Save();
    }

    // Forget every card (for tests, or from a "reset save" button)
    public static void ResetAll()
    {
        foreach (PowerUpType element in System.Enum.GetValues(typeof(PowerUpType)))
            SaveFile.DeleteKey(Prefix + element);

        SaveFile.Save();
    }
}
