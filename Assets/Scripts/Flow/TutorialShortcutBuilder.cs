#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// GameObject > Elemento > Flow > Tutorial Hub Shortcut
// Builds the portal that lets a returning player skip the tutorial. It lists what it creates and asks first.
public static class TutorialShortcutBuilder
{
    private const string PortalPath = "Assets/Prefabs/Level/Flow/StartPortal.prefab";
    private const string BallPath = "Assets/ART/Materials/Ball/M_Ball_BaseSpark.mat";
    private const string SkinsPath = "Assets/Data/SkinCatalog.asset";

    // on the intro pad, left of the cube (the floor there goes from X -30 to 14)
    private static readonly Vector3 Place = new Vector3(-11f, -58.5f, 0f);

    [MenuItem("GameObject/Elemento/Flow/Tutorial Hub Shortcut", false, 22)]
    private static void Create()
    {
        const string title = "Tutorial Hub Shortcut";

        IntroSequence intro = Object.FindFirstObjectByType<IntroSequence>();
        CC_ELEMENTO player = Object.FindFirstObjectByType<CC_ELEMENTO>();
        if (intro == null || player == null)
        {
            EditorUtility.DisplayDialog(title, "Open W0_Tutorial first: this scene has no IntroSequence or no Player.", "OK");
            return;
        }

        TutorialShortcut old = Object.FindFirstObjectByType<TutorialShortcut>(FindObjectsInactive.Include);
        if (old != null)
        {
            Selection.activeGameObject = old.gameObject;
            EditorUtility.DisplayDialog(title, "This scene already has one. It is now selected. Nothing was created.", "OK");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortalPath);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog(title, "Prefab not found:\n" + PortalPath, "OK");
            return;
        }

        bool ok = EditorUtility.DisplayDialog(title,
            "This will create in the open scene:\n\n" +
            "- HubShortcut at (-11, -58.5, 0): Box Collider trigger + TutorialShortcut\n" +
            "- HubShortcut_Portal: a StartPortal prefab, child of it\n\n" +
            "It also fills the links (Player, Loadout, Intro, white screen, gold ball, skins).\n" +
            "No other object is changed. Ctrl+Z removes it.",
            "Create", "Cancel");
        if (!ok) return;

        GameObject root = new GameObject("HubShortcut");
        Undo.RegisterCreatedObjectUndo(root, "Create Tutorial Hub Shortcut");
        root.transform.position = Place;

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 2f, 0f);
        box.size = new Vector3(1f, 4f, 2f);

        GameObject portal = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
        portal.name = "HubShortcut_Portal";
        portal.transform.localPosition = Vector3.zero;

        TutorialShortcut shortcut = root.AddComponent<TutorialShortcut>();
        shortcut.Player = player;
        shortcut.Intro = intro;
        shortcut.Portal = portal;
        shortcut.Loadout = Object.FindFirstObjectByType<LevelLoadout>();
        shortcut.TrueBall = AssetDatabase.LoadAssetAtPath<Material>(BallPath);
        shortcut.Skins = AssetDatabase.LoadAssetAtPath<SkinCatalog>(SkinsPath);

        PowerUnlockCeremony ceremony = Object.FindFirstObjectByType<PowerUnlockCeremony>();
        if (ceremony != null) shortcut.WhiteScreen = ceremony.FlashGroup;

        if (shortcut.Loadout == null || shortcut.TrueBall == null || shortcut.Skins == null || shortcut.WhiteScreen == null)
            Debug.LogWarning("Tutorial Hub Shortcut: a link was not found. Look for 'None' on the TutorialShortcut component.", root);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
    }
}
#endif
