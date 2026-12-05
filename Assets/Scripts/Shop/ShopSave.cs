using UnityEngine;
using UnityEngine.SceneManagement;

// Everything the shop remembers (PlayerPrefs), and how much money the player has.
// Money is never "removed" from your diamonds or stars: we save how much was SPENT.
//   balance = earned in the levels - spent
public static class ShopSave
{
    private const string EquippedKey = "Shop_Equipped";
    private const int MaxDiamondsPerLevel = 4;   // Diamond Id 0 to 3

    private static string OwnedKey(string id) => "Shop_Owned_" + id;
    private static string SpentKey(SkinCatalog.CurrencyType c) => "Shop_Spent_" + c;
    private static string BonusKey(SkinCatalog.CurrencyType c) => "Shop_TestBonus_" + c;

    public static string EquippedId => PlayerPrefs.GetString(EquippedKey, "");

    public static bool Owns(string id) => PlayerPrefs.GetInt(OwnedKey(id), 0) == 1;

    // all the diamonds saved over the scenes of the Build Settings
    private static int CountDiamonds()
    {
        int total = 0;

        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string scene = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));

            for (int id = 0; id < MaxDiamondsPerLevel; id++)
            {
                if (Diamond.IsCollected(scene, id)) total++;
            }
        }

        return total;
    }

    public static int Earned(SkinCatalog.CurrencyType currency)
    {
        int found = currency == SkinCatalog.CurrencyType.Diamonds ? CountDiamonds() : LevelManager.GetTotalSavedStars();
        return found + PlayerPrefs.GetInt(BonusKey(currency), 0);
    }

    public static int Balance(SkinCatalog.CurrencyType currency)
    {
        return Mathf.Max(0, Earned(currency) - PlayerPrefs.GetInt(SpentKey(currency), 0));
    }

    // false = not enough money
    public static bool TryBuy(SkinCatalog.Skin skin, SkinCatalog.CurrencyType currency)
    {
        if (Owns(skin.Id)) return true;
        if (Balance(currency) < skin.Price) return false;

        PlayerPrefs.SetInt(SpentKey(currency), PlayerPrefs.GetInt(SpentKey(currency), 0) + skin.Price);
        PlayerPrefs.SetInt(OwnedKey(skin.Id), 1);
        PlayerPrefs.Save();
        return true;
    }

    public static void Equip(string id)
    {
        PlayerPrefs.SetString(EquippedKey, id);
        PlayerPrefs.Save();
    }

    // ---------------- testing ----------------
    public static void AddTestMoney(SkinCatalog.CurrencyType currency, int amount)
    {
        PlayerPrefs.SetInt(BonusKey(currency), PlayerPrefs.GetInt(BonusKey(currency), 0) + amount);
        PlayerPrefs.Save();
    }

    // forgets purchases, spending and test money (found diamonds and stars are kept)
    public static void Reset(SkinCatalog catalog)
    {
        foreach (SkinCatalog.Skin skin in catalog.Skins)
            PlayerPrefs.DeleteKey(OwnedKey(skin.Id));

        foreach (SkinCatalog.CurrencyType currency in System.Enum.GetValues(typeof(SkinCatalog.CurrencyType)))
        {
            PlayerPrefs.DeleteKey(SpentKey(currency));
            PlayerPrefs.DeleteKey(BonusKey(currency));
        }

        PlayerPrefs.DeleteKey(EquippedKey);
        PlayerPrefs.Save();
    }
}
