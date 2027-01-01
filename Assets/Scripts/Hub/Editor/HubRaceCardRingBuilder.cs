using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Puts the electric ring on the card of the hub races (HubRaceHud.prefab). It says what it does and asks first.
// Safe to run again: it never makes a second one, and it keeps the values you tuned on the material.
public static class HubRaceCardRingBuilder
{
    private const string Title = "Race Card: Electric Ring";
    private const string PrefabPath = "Assets/Prefabs/Hub/Race/HubRaceHud.prefab";
    private const string MaterialPath = "Assets/ART/Materials/Hub/M_HubRace_CardRing.mat";
    private const string ShaderName = "Elemento/UI/HubRaceCardRing";
    private const string ObjectName = "Electric";
    private const float Size = 620f;   // the outer line of the ring is 360 wide, the rest is room for the soft light

    [MenuItem("Elemento/Hub/Race Card: Electric Ring")]
    private static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(Title, "Stop Play first.", "OK");
            return;
        }

        Shader shader = Shader.Find(ShaderName);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        HubRaceCard card = prefab != null ? prefab.GetComponentInChildren<HubRaceCard>(true) : null;
        if (shader == null || card == null || card.transform.Find("Ring") == null)
        {
            EditorUtility.DisplayDialog(Title, shader == null
                ? "The shader " + ShaderName + " is missing or has an error."
                : "The card or its object \"Ring\" was not found in " + PrefabPath + ".", "OK");
            return;
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        string plan = (material == null ? "New material: " + MaterialPath : "Material kept as it is: " + MaterialPath)
                      + "\n\nIn " + PrefabPath + ":\n- one object, Card > Ring > " + ObjectName + (card.ElectricRing != null ? " (already there, linked again)" : "")
                      + "\n- the slot Electric Ring of HubRaceCard\n\nNothing is deleted. No scene is changed.";
        if (!EditorUtility.DisplayDialog(Title, plan, "Build", "Cancel")) return;

        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        using (var scope = new PrefabUtility.EditPrefabContentsScope(PrefabPath))
        {
            card = scope.prefabContentsRoot.GetComponentInChildren<HubRaceCard>(true);
            Transform ring = card.transform.Find("Ring");
            Transform old = ring.Find(ObjectName);
            GameObject go = old != null ? old.gameObject : new GameObject(ObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            if (old == null)
            {
                go.layer = ring.gameObject.layer;
                RectTransform rect = go.GetComponent<RectTransform>();
                rect.SetParent(ring, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(Size, Size);
            }

            Image image = go.GetComponent<Image>();
            image.material = material;
            image.raycastTarget = false;
            card.ElectricRing = image;
        }

        AssetDatabase.SaveAssetIfDirty(material);
        Debug.Log("[" + Title + "] done. Tune the look on " + MaterialPath, material);
    }
}
