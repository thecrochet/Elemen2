#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Menu: Elemento > Hub > Build Secret Card
// Makes HubSecretCard.prefab, the window of the secret portals. It copies the card of HubRaceHud.prefab (read only), so the two
// windows are one family: same fonts, frame, places and buttons. It takes out the ring, two rows and one button, and adds the chip.
// It says what it makes and asks first. If the prefab exists, only its Card is drawn again: the values of the script are kept.
public static class HubSecretCardBuilder
{
    private const string RacePath = "Assets/Prefabs/Hub/Race/HubRaceHud.prefab";
    private const string PrefabPath = "Assets/Prefabs/Hub/UI/HubSecretCard.prefab";
    private const string CardName = "Card";
    private const float ChipSize = 62f;      // the whole icon, pins included
    private const float ChipGap = 18f;       // between the icon and the count

    [MenuItem("Elemento/Hub/Build Secret Card")]
    private static void Menu()
    {
        string problem = Problem();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Secret Card", problem, "OK");
            return;
        }

        if (EditorUtility.DisplayDialog("Secret Card", Plan(), "Build", "Cancel"))
            Debug.Log(BuildAfterUserOk());
    }

    private static string Problem()
    {
        if (EditorApplication.isPlaying) return "Stop the Play mode first.";
        GameObject race = AssetDatabase.LoadAssetAtPath<GameObject>(RacePath);
        HubRaceHud hud = race != null ? race.GetComponent<HubRaceHud>() : null;
        if (hud == null || hud.Card == null || hud.Card.Slate == null) return "The race card is missing or old: " + RacePath;
        return null;
    }

    private static string Plan()
    {
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
        return (exists
                ? "Draws again the inside of the object \"Card\" of:\n" + PrefabPath + "\n\nThe values of its script (words, colors, times) are kept. Changes made by hand inside \"Card\" are lost."
                : "Creates ONE new prefab:\n" + PrefabPath)
               + "\n\nIt copies the look of the race card (" + RacePath + "), which is only read.\nNo other asset and no scene is changed.";
    }

    // For the agent tools: only AFTER the user said OK to the same list
    public static string BuildAfterUserOk()
    {
        string problem = Problem();
        if (problem != null) return problem;

        HubRaceCard race = AssetDatabase.LoadAssetAtPath<GameObject>(RacePath).GetComponent<HubRaceHud>().Card;
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
        GameObject root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : NewRoot(race);
        try
        {
            Draw(root.GetComponent<HubSecretCard>(), race);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            if (exists) PrefabUtility.UnloadPrefabContents(root);
            else Object.DestroyImmediate(root);
        }
        return "Secret Card: " + PrefabPath + (exists ? " drawn again." : " created.");
    }

    private static GameObject NewRoot(HubRaceCard race)
    {
        var go = new GameObject("HubSecretCard", typeof(Canvas), typeof(CanvasScaler), typeof(HubSecretCard));
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;   // like the race card: over the hub counters, under the menus and the white fade
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // the values of the race card, once. After that they belong to the user
        HubSecretCard card = go.GetComponent<HubSecretCard>();
        card.ScreenTint = race.ScreenTint;
        card.GlowAlpha = race.GlowAlpha;
        card.SelectedWhiten = race.SelectedWhiten;
        card.DimColor = race.DimColor;
        card.ConfirmKey = race.ConfirmKey;
        card.BackKey = race.BackKey;
        card.KeyGap = race.KeyGap;
        return go;
    }

    private static void Draw(HubSecretCard card, HubRaceCard race)
    {
        Transform old = card.transform.Find(CardName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        GameObject panel = Object.Instantiate(race.gameObject, card.transform, false);
        panel.name = CardName;
        HubRaceCard copy = panel.GetComponent<HubRaceCard>();

        card.Panel = panel;
        card.Slate = copy.Slate;
        card.AlertText = copy.AlertText;
        card.TitleText = copy.TitleText;
        card.LineText = copy.HeaderText;
        card.LineText.name = "Line";
        card.KeysText = copy.KeysText;
        card.Buttons = new[] { copy.Buttons[0], copy.Buttons[1] };

        // the first row becomes: chip, count
        RectTransform label = copy.Rows[0].Label.rectTransform;
        card.CountText = copy.Rows[0].Value;
        card.CountText.name = "Count";
        RectTransform count = card.CountText.rectTransform;
        CoreChipGraphic chip = AddChip(panel.transform, label);
        chip.transform.SetSiblingIndex(label.GetSiblingIndex());
        count.anchoredPosition = new Vector2(label.anchoredPosition.x + ChipSize + ChipGap, count.anchoredPosition.y);
        card.ChipIcon = chip;

        for (int i = 0; i < copy.Rows.Length; i++)
        {
            Object.DestroyImmediate(copy.Rows[i].Label.gameObject);
            if (i > 0) Object.DestroyImmediate(copy.Rows[i].Value.gameObject);
        }
        for (int i = 2; i < copy.Buttons.Length; i++) Object.DestroyImmediate(copy.Buttons[i].Root);
        Transform ring = panel.transform.Find("Ring");
        if (ring != null) Object.DestroyImmediate(ring.gameObject);

        // the two lines and the halos are dark, the rest is bright
        var tinted = new List<Graphic>();
        var frame = new List<Graphic>();
        foreach (Graphic item in copy.Tinted)
            if (item != null) (item.name.EndsWith("Line") || item.name == "Halo" ? frame : tinted).Add(item);
        tinted.Add(chip);
        card.Tinted = tinted.ToArray();
        card.FrameParts = frame.ToArray();

        Object.DestroyImmediate(copy);
        panel.SetActive(false);
        EditorUtility.SetDirty(card);
    }

    // the chip of the hub counter (HubStarCounter), with the same proportions
    private static CoreChipGraphic AddChip(Transform parent, RectTransform place)
    {
        var go = new GameObject("Chip", typeof(RectTransform), typeof(CanvasRenderer), typeof(CoreChipGraphic));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = place.anchorMin;
        rect.anchorMax = place.anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = place.anchoredPosition + new Vector2(ChipSize * 0.5f, 0f);
        rect.sizeDelta = Vector2.one * ChipSize;

        CoreChipGraphic chip = go.GetComponent<CoreChipGraphic>();
        chip.Shape = CoreChipGraphic.ChipShape.Chip;
        chip.raycastTarget = false;
        chip.color = Color.white;
        chip.BodySize = ChipSize * 0.6f;
        chip.PinLength = ChipSize * 0.14f;
        chip.PinWidth = ChipSize * 0.07f;
        chip.OutlineWidth = ChipSize * 0.06f;
        return chip;
    }
}
#endif
