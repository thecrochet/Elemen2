using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

// EDITOR ONLY.  Elemento > UI > Build Aether Rewind
// Puts the Aether rewind (Temporal Reflux) on the Player prefab and its icon in the middle of the power diamond.
// It lists everything first and only works after you press Build. Safe to run again: what is there is kept, not doubled.
public static class AetherRewindBuilder
{
    private const string Title = "Build Aether Rewind";
    private const string PlayerPath = "Assets/Prefabs/Player/Player.prefab";
    private const string HudPath = "Assets/Prefabs/UI/LevelUI.prefab";
    private const string CracksPath = "Assets/ART/Materials/Ball/M_Aether_Cracks.mat";
    private const string GreyPath = "Assets/ART/Materials/Ball/M_Aether_Grey.mat";
    private const string CracksShader = "Elemento/Ball/Aether Cracks";
    private const string GreyShader = "Hidden/Elemento/Aether Grey";

    private const string ShellName = "AetherShell";
    private const string DotName = "Dot_Aether";
    private const string CoreName = "AetherCore";

    [MenuItem("Elemento/UI/Build Aether Rewind")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "Stop Play mode first.", "OK");
            return;
        }

        if (Shader.Find(CracksShader) == null || Shader.Find(GreyShader) == null)
        {
            EditorUtility.DisplayDialog(Title, "The two shaders are missing: Ball_AetherCracks.shader and AetherGrey.shader. "
                + "Put them in Assets/ART/Shaders/Ball first.", "OK");
            return;
        }

        string list = "MATERIALS (Assets/ART/Materials/Ball), only if they are missing:\n"
            + "- M_Aether_Cracks, M_Aether_Grey\n\n"
            + "PLAYER PREFAB (every level gets it):\n"
            + "- ADD the scripts AetherRewind and AetherRewindView\n"
            + "- CREATE " + ShellName + " on the ball (the cracks, hidden until the power is there)\n"
            + "- CREATE " + DotName + " (a purple copy of an orb dot) and add it to HeldOrbDots\n\n"
            + "LEVELUI PREFAB:\n"
            + "- CREATE " + CoreName + " in the middle of the power diamond (hidden until an Aether gate was crossed)\n\n"
            + "Nothing is deleted or moved. The prefabs are saved at once (Ctrl+Z can't undo it: use git to go back).";

        if (!EditorUtility.DisplayDialog(Title, list, "Build", "Cancel")) return;

        Material cracks = MakeMaterial(CracksPath, CracksShader);
        Material grey = MakeMaterial(GreyPath, GreyShader);
        TMP_FontAsset font = null;

        bool hud = Edit(HudPath, root => BuildHud(root, out font));
        bool player = Edit(PlayerPath, root => BuildPlayer(root, cracks, grey, font));

        if (hud && player) Debug.Log(Title + ": done. To test: open a level, select the Player, AetherRewind > Test Charge, then Play and die.");
        else Debug.LogWarning(Title + ": not everything could be built, read the messages above.");
    }

    private delegate bool Work(GameObject root);

    private static bool Edit(string path, Work work)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);

        try
        {
            if (!work(root)) return false;
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            if (!saved) Debug.LogWarning(Title + ": " + path + " could not be saved.");
            return saved;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Material MakeMaterial(string path, string shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        material = new Material(Shader.Find(shader));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ------------------------------------------------------------------
    // PLAYER
    // ------------------------------------------------------------------
    private static bool BuildPlayer(GameObject root, Material cracks, Material grey, TMP_FontAsset font)
    {
        CC_ELEMENTO player = root.GetComponentInChildren<CC_ELEMENTO>(true);
        HeldOrbDots dots = root.GetComponentInChildren<HeldOrbDots>(true);

        if (player == null || dots == null || dots.Center == null)
        {
            Debug.LogWarning(Title + ": the Player prefab has no CC_ELEMENTO, or no HeldOrbDots with its Center linked.");
            return false;
        }

        GameObject go = player.gameObject;
        if (!go.TryGetComponent(out AetherRewind _)) go.AddComponent<AetherRewind>();
        if (!go.TryGetComponent(out AetherRewindView view)) view = go.AddComponent<AetherRewindView>();

        view.GreyMaterial = grey;
        if (view.Font == null) view.Font = font;
        view.Shell = MakeShell(dots.Center, cracks);
        AddDot(dots);
        return true;
    }

    // a second sphere just over the ball, like the morph shell
    private static Renderer MakeShell(Transform ball, Material cracks)
    {
        Transform old = ball.Find(ShellName);
        if (old != null) return old.GetComponent<Renderer>();

        GameObject shell = new GameObject(ShellName, typeof(MeshFilter), typeof(MeshRenderer));
        shell.layer = ball.gameObject.layer;
        shell.transform.SetParent(ball, false);
        shell.transform.localScale = Vector3.one * 1.04f;

        MeshFilter source = ball.GetComponent<MeshFilter>();
        shell.GetComponent<MeshFilter>().sharedMesh = source != null ? source.sharedMesh : Resources.GetBuiltinResource<Mesh>("Sphere.fbx");

        MeshRenderer renderer = shell.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = cracks;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.enabled = false;
        return renderer;
    }

    private static void AddDot(HeldOrbDots dots)
    {
        List<HeldOrbDots.Dot> all = new List<HeldOrbDots.Dot>(dots.Dots);
        if (all.Exists(d => d.Power == PowerUpType.Aether)) return;

        HeldOrbDots.Dot model = all.Find(d => d.Root != null);
        if (model == null)
        {
            Debug.LogWarning(Title + ": HeldOrbDots has no dot to copy, so there is no purple dot.");
            return;
        }

        GameObject copy = Object.Instantiate(model.Root.gameObject, model.Root.parent);
        copy.name = DotName;

        all.Add(new HeldOrbDots.Dot
        {
            Power = PowerUpType.Aether,
            Root = copy.transform,
            Renderer = copy.GetComponentInChildren<MeshRenderer>(true),
            Trail = copy.GetComponentInChildren<TrailRenderer>(true),
            Color = new Color(1.9f, 0.7f, 3f, 1f)
        });

        dots.Dots = all.ToArray();
    }

    // ------------------------------------------------------------------
    // HUD
    // ------------------------------------------------------------------
    private static bool BuildHud(GameObject root, out TMP_FontAsset font)
    {
        NeonPowerCross cross = root.GetComponentInChildren<NeonPowerCross>(true);
        TMP_Text text = root.GetComponentInChildren<TMP_Text>(true);
        font = text != null ? text.font : null;

        if (cross == null)
        {
            Debug.LogWarning(Title + ": no power diamond (NeonPowerCross) in " + HudPath + ".");
            return false;
        }

        if (cross.transform.Find(CoreName) != null) return true;

        // the middle of the four slots, wherever they are
        Vector3 middle = Vector3.zero;
        int count = 0;

        foreach (NeonPowerCross.Slot slot in cross.Slots)
        {
            if (slot.Root == null) continue;
            middle += slot.Root.localPosition;
            count++;
        }

        GameObject core = new GameObject(CoreName, typeof(RectTransform), typeof(CanvasRenderer), typeof(AetherCoreHud));
        core.layer = cross.gameObject.layer;

        RectTransform rect = (RectTransform)core.transform;
        rect.SetParent(cross.transform, false);
        rect.sizeDelta = new Vector2(36f, 36f);
        rect.localPosition = count > 0 ? middle / count : Vector3.zero;

        AetherCoreHud hud = core.GetComponent<AetherCoreHud>();
        hud.color = new Color(0.73f, 0.45f, 1f, 1f);
        hud.raycastTarget = false;
        return true;
    }
}
