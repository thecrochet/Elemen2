using UnityEngine;

// Remembers which power cards the player has already seen (once per save file).
// Key: PowerCard_<Element>  (PowerCard_None = the Base / Ion Surge card)
// Read only when a gate is crossed, never every frame.
public static class PowerCardSave
{
    private const string Prefix = "PowerCard_";

    public static bool Seen(PowerUpType element)
    {
        return PlayerPrefs.GetInt(Prefix + element, 0) == 1;
    }

    public static void MarkSeen(PowerUpType element)
    {
        PlayerPrefs.SetInt(Prefix + element, 1);
        PlayerPrefs.Save();
    }

    // Forget every card (for tests, or from a "reset save" button)
    public static void ResetAll()
    {
        foreach (PowerUpType element in System.Enum.GetValues(typeof(PowerUpType)))
            PlayerPrefs.DeleteKey(Prefix + element);

        PlayerPrefs.Save();
    }
}
