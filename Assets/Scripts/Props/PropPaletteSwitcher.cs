using UnityEngine;
using UnityEngine.InputSystem;

// Scene helper for PropsTest: switches all PropPaletteTarget props (and optional test terrain)
// between all 6 world palettes via Inspector dropdown or keys 1-6 / Tab in Play Mode.
// Uses New Input System only; zero allocations per frame.
[ExecuteAlways]
public class PropPaletteSwitcher : MonoBehaviour
{
    private static readonly string[] WorldLabels =
    {
        "World Palette [1-6 / Tab]: 1 - Tutorial (Dead PC)",
        "World Palette [1-6 / Tab]: 2 - W1 Fire (OVERHEAT.SYS)",
        "World Palette [1-6 / Tab]: 3 - W2 Earth (DEFENDER.BIN)",
        "World Palette [1-6 / Tab]: 4 - W3 Air (FAN.DRV)",
        "World Palette [1-6 / Tab]: 5 - W4 Water (CACHE_PURGE.BAT)",
        "World Palette [1-6 / Tab]: 6 - W5 Aether (BSOD.SYS)"
    };

    [Header("Palette")]
    [Tooltip("Shared PropWorldPalette asset.")]
    public PropWorldPalette Palette;

    [Tooltip("Currently active world palette.")]
    public PropWorld CurrentWorld = PropWorld.Fire;

    [Header("Optional Terrain Preview")]
    [Tooltip("Optional level floor/platform renderers to swap alongside props (order: Tutorial..Aether).")]
    public Renderer[] TerrainRenderers;
    public Material[] TerrainMaterials = new Material[6];

    [Tooltip("Optional ledge renderers to swap alongside props (order: Tutorial..Aether).")]
    public Renderer[] LedgeRenderers;
    public Material[] LedgeMaterials = new Material[6];

    [Tooltip("Optional one-way platform renderers to swap alongside props (order: Tutorial..Aether).")]
    public Renderer[] OneWayRenderers;
    public Material[] OneWayMaterials = new Material[6];

    [Header("HUD")]
    [Tooltip("Show a small world-palette label in the top-left corner during Play Mode.")]
    [SerializeField] private bool ShowHud = true;

    private PropPaletteTarget[] _targets;
    private GUIStyle _hudStyle;
    private Rect _hudRect = new Rect(16f, 16f, 480f, 30f);

    private void Awake()
    {
        CacheTargets();
        ApplyCurrentWorld();
    }

    private void OnValidate()
    {
        CacheTargets();
        ApplyCurrentWorld();
    }

    private void Update()
    {
        if (!Application.isPlaying)
            return;

        Keyboard kb = Keyboard.current;
        if (kb == null)
            return;

        if (kb.digit1Key.wasPressedThisFrame) SetWorld(PropWorld.Tutorial);
        else if (kb.digit2Key.wasPressedThisFrame) SetWorld(PropWorld.Fire);
        else if (kb.digit3Key.wasPressedThisFrame) SetWorld(PropWorld.Earth);
        else if (kb.digit4Key.wasPressedThisFrame) SetWorld(PropWorld.Air);
        else if (kb.digit5Key.wasPressedThisFrame) SetWorld(PropWorld.Water);
        else if (kb.digit6Key.wasPressedThisFrame) SetWorld(PropWorld.Aether);
        else if (kb.tabKey.wasPressedThisFrame)
        {
            int next = ((int)CurrentWorld + 1) % 6;
            SetWorld((PropWorld)next);
        }
    }

    private void OnGUI()
    {
        if (!ShowHud || !Application.isPlaying)
            return;

        if (_hudStyle == null)
        {
            _hudStyle = new GUIStyle(GUI.skin.box);
            _hudStyle.alignment = TextAnchor.MiddleLeft;
            _hudStyle.fontSize = 14;
            _hudStyle.normal.textColor = Color.white;
        }

        int idx = Mathf.Clamp((int)CurrentWorld, 0, WorldLabels.Length - 1);
        GUI.Box(_hudRect, WorldLabels[idx], _hudStyle);
    }

    public void CacheTargets()
    {
        _targets = FindObjectsByType<PropPaletteTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    public void SetWorld(PropWorld world)
    {
        CurrentWorld = world;
        ApplyCurrentWorld();
    }

    [ContextMenu("Apply Current World")]
    public void ApplyCurrentWorld()
    {
        if (Palette == null)
            return;

        if (_targets == null)
            CacheTargets();

        if (_targets != null)
        {
            for (int i = 0; i < _targets.Length; i++)
            {
                if (_targets[i] != null)
                    _targets[i].ApplyWorld(CurrentWorld, Palette);
            }
        }

        int idx = (int)CurrentWorld;
        SwapRendererArray(TerrainRenderers, TerrainMaterials, idx);
        SwapRendererArray(LedgeRenderers, LedgeMaterials, idx);
        SwapRendererArray(OneWayRenderers, OneWayMaterials, idx);
    }

    private static void SwapRendererArray(Renderer[] renderers, Material[] materials, int idx)
    {
        if (renderers == null || materials == null || idx < 0 || idx >= materials.Length)
            return;

        Material mat = materials[idx];
        if (mat == null) return;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
                renderers[i].sharedMaterial = mat;
        }
    }
}
