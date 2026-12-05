using System;
using UnityEngine;

// The list of everything the skin shop sells. One asset for the whole game (Assets/Data/SkinCatalog).
// Add, rename, re-price or reorder skins HERE, in the Inspector. No code needed.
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

    [Serializable]
    public class Skin
    {
        public string Id = "new_skin";
        public string Name = "NEW_SKIN.DAT";
        [TextArea(1, 3)] public string Description = "";
        [Min(0)] public int Price = 1;
        public Material Material;
    }

    public CurrencyType Currency = CurrencyType.Diamonds;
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
                if (Skins[i].Id == id && ShopSave.Owns(id)) return i;
            }

            return 0;
        }
    }

    public bool IsOwned(int index)
    {
        return index == 0 || ShopSave.Owns(Skins[index].Id);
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
