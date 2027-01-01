using System;
using UnityEngine;

// The list of every skin of the ball. One asset for the whole game (Assets/Data/SkinCatalog).
// Add, rename, re-price or reorder skins HERE, in the Inspector. No code needed: the shop menu places each skin
// in the periodic table from its Number.
//
// The FIRST entry is the stock ball: always owned, free, and it keeps whatever BallVisuals already uses.
// Never change an "Id" after players have bought it (the save remembers the Id).
[CreateAssetMenu(menuName = "Elemento/Skin Catalog", fileName = "SkinCatalog")]
public class SkinCatalog : ScriptableObject
{
    public enum CurrencyType
    {
        Diamonds,   // the hidden diamonds
        Cores       // the stars (spending them never lowers the star total used by progression)
    }

    public enum SkinKind
    {
        Element,    // a square of the periodic table (Number 1 to 118)
        Molecule    // the small row under the table
    }

    public enum SkinSource
    {
        Shop,             // bought with the Price
        SecretLevel,      // given when its secret level is at 100% (3 chips, 3 diamonds, its atom). Hidden until then
        AllSecretLevels   // the ultimate skin: given when every secret skin is owned. Shown as "?" until then
    }

    [Serializable]
    public class Skin
    {
        public string Id = "new_skin";
        public string Name = "NEW_SKIN";
        [TextArea(1, 3)] public string Description = "";
        [Min(0)] public int Price = 1;
        public Material Material;

        [Header("Place in the table")]
        public SkinKind Kind = SkinKind.Element;
        [Tooltip("Atomic number, 1 to 118. The menu finds the square by itself.")]
        [Min(0)] public int Number;
        [Tooltip("Empty = the symbol of the Number. Molecules: write the formula, small digits as <sub>2</sub>.")]
        public string Symbol = "";

        [Header("How to get it")]
        public SkinSource Source = SkinSource.Shop;
        [Tooltip("Secret Level only: the world asset of its portal (for example World_SecretA).")]
        public WorldData SecretWorld;
        [Tooltip("Secret Level only: 1 = the first level of that portal.")]
        [Min(1)] public int SecretLevel = 1;

        [Header("Not bought: the missing pieces")]
        [Tooltip("0 = the normal holes. Another number = other holes, when the normal ones hide what makes the skin recognizable. " +
                 "The same number always gives the same holes, in the shop and in the menu.")]
        [Min(0)] public int HolePattern;

        public string ShownSymbol => !string.IsNullOrEmpty(Symbol) ? Symbol : PeriodicTable.Symbol(Number);
        public string ShownNumber => Kind == SkinKind.Element && Number > 0 ? Number.ToString() : "";
    }

    public CurrencyType Currency = CurrencyType.Diamonds;

    [Tooltip("How many secret skins are needed for the ultimate one (5 portals x 3 levels = 15).")]
    [Min(1)] public int SecretSkinsNeeded = 15;

    public Skin[] Skins = new Skin[0];

    public int Count => Skins != null ? Skins.Length : 0;

    // the skin the ball wears (0 = stock ball, also if the saved Id no longer exists)
    public int EquippedIndex
    {
        get
        {
            string id = ShopSave.EquippedId;

            for (int i = 1; i < Count; i++)
            {
                if (Skins[i].Id == id && IsOwned(i)) return i;
            }

            return 0;
        }
    }

    // Secret skins are never saved: they are read from the progress of their level.
    // So they need no code in the portals, and they follow the save file by themselves.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // The Debug Menu (F1) > Own every skin: nothing is saved, switch it off and you own what you bought
    public static bool DebugOwnAll { get; set; }
#endif

    public bool IsOwned(int index)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (DebugOwnAll && index >= 0 && index < Count) return true;
#endif
        if (index == 0) return true;

        Skin skin = Skins[index];
        switch (skin.Source)
        {
            case SkinSource.SecretLevel: return IsSecretComplete(skin);
            case SkinSource.AllSecretLevels: return CountSecretSkins() >= SecretSkinsNeeded;
            default: return ShopSave.Owns(skin.Id);
        }
    }

    // a secret element stays a mystery: the menu shows nothing until its level is complete
    public bool IsHidden(int index)
    {
        return Skins[index].Source == SkinSource.SecretLevel && !IsOwned(index);
    }

    // the "?" of the menu: visible, but its name and look are not
    public bool IsMystery(int index)
    {
        return Skins[index].Source == SkinSource.AllSecretLevels && !IsOwned(index);
    }

    private int CountSecretSkins()
    {
        int count = 0;
        foreach (Skin skin in Skins)
            if (skin.Source == SkinSource.SecretLevel && IsSecretComplete(skin)) count++;
        return count;
    }

    private static bool IsSecretComplete(Skin skin)
    {
        if (skin.SecretWorld == null) return false;

        LevelProgress.Level level = LevelProgress.Read(skin.SecretWorld, skin.SecretLevel - 1);
        return level.Finished
               && level.Chips >= LevelProgress.ChipsPerLevel
               && level.Diamonds >= Diamond.PerLevel
               && (!level.HasAtom || level.AtomFound);
    }

    // the material that replaces the stock ball (null = keep the stock ball)
    public Material EquippedMaterial
    {
        get
        {
            int index = EquippedIndex;
            return index > 0 ? Skins[index].Material : null;
        }
    }
}
