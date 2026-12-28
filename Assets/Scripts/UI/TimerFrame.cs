using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The neon frame around the level time. It takes the color of the world.
//
//   - It reads the start of the scene name (W1_L05 starts with "W1_") and uses the matching line of World Looks.
//   - It colors the frame, the small TIME label, the digits and the glow of the digits.
//   - It hides with the timer: LEVEL TIMER OFF in the menu, or the HUD hidden during a boss intro.
//
// LevelHUD still writes the time. This script only handles the look, and it makes no garbage while playing.
// Built for you by Elemento > UI > Build Timer Frame.
public class TimerFrame : MonoBehaviour
{
    [Serializable]
    public struct WorldLook
    {
        [Tooltip("The start of the scene name. W1_ works for W1_L01, W1_L02...")]
        public string ScenePrefix;

        [Tooltip("Color of the frame, the TIME label and the glow of the digits.")]
        public Color Frame;

        [Tooltip("Color of the digits. Keep it almost white so the time is easy to read.")]
        public Color Digits;

        public WorldLook(string scenePrefix, Color frame, Color digits)
        {
            ScenePrefix = scenePrefix;
            Frame = frame;
            Digits = digits;
        }
    }

    [Header("Parts (filled by the builder)")]
    [Tooltip("The time text that LevelHUD writes.")]
    public TMP_Text TimerText;
    public Image Frame;
    public TMP_Text Label;

    [Header("Colors")]
    [Tooltip("One line per world. The first line that matches the scene name is used.")]
    public WorldLook[] WorldLooks =
    {
        new WorldLook("W1_", new Color(1f, 0.46f, 0.08f), new Color(1f, 0.94f, 0.87f)),          // Fire
        new WorldLook("W2_", new Color(0.25f, 1f, 0.35f), new Color(0.91f, 1f, 0.9f)),           // Earth
        new WorldLook("W3_", new Color(0.78f, 0.92f, 1f), new Color(1f, 1f, 1f)),                // Air
        new WorldLook("W4_", new Color(0.2f, 0.58f, 1f), new Color(0.88f, 0.95f, 1f)),           // Water
        new WorldLook("W5_", new Color(0.65f, 0.35f, 1f), new Color(0.95f, 0.9f, 1f)),           // Aether
        new WorldLook("BSOD", new Color(0.65f, 0.35f, 1f), new Color(0.95f, 0.9f, 1f)),          // final boss
        new WorldLook("SECRET", new Color(0.65f, 0.35f, 1f), new Color(0.95f, 0.9f, 1f)),        // secret levels
    };

    [Tooltip("Used when no line above matches (tutorial, templates, test scenes).")]
    public WorldLook OtherScenes = new WorldLook("", new Color(0.35f, 0.95f, 1f), new Color(0.92f, 0.98f, 1f));

    [Tooltip("Leave it empty. Type W2_ (for example) to force the look of a world in any scene. Works live in Play mode.")]
    public string ForcePrefix = "";

    [Header("Mix")]
    [Tooltip("How much white is mixed into the TIME label.")]
    [Range(0f, 1f)] public float LabelWhite = 0.25f;

    [Tooltip("Strength of the glow around the digits.")]
    [Range(0f, 1f)] public float DigitGlow = 0.6f;

    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

    private Material _digitMaterial;   // our own copy, so the shared material file is never changed
    private bool _shown = true;

    // Awake, not Start: TimeBonusHud reads the color of the digits in its Start (to come back to it after a flash)
    private void Awake()
    {
        Apply();
    }

    private void OnDestroy()
    {
        if (_digitMaterial != null) Destroy(_digitMaterial);
    }

    // LevelHUD shows or hides the time in its Update, so we follow it just after
    private void LateUpdate()
    {
        bool show = TimerText != null && TimerText.isActiveAndEnabled;
        if (show == _shown) return;

        _shown = show;
        if (Frame != null) Frame.enabled = show;
        if (Label != null) Label.enabled = show;
    }

    private void Apply()
    {
        string scene = string.IsNullOrEmpty(ForcePrefix) ? gameObject.scene.name : ForcePrefix;
        WorldLook look = FindLook(scene);

        if (Frame != null) Frame.color = look.Frame;
        if (Label != null) Label.color = Color.Lerp(look.Frame, Color.white, LabelWhite);

        if (TimerText == null) return;

        TimerText.color = look.Digits;

        if (_digitMaterial == null) _digitMaterial = TimerText.fontMaterial;   // this makes the copy

        Color glow = look.Frame;
        glow.a = DigitGlow;
        _digitMaterial.SetColor(GlowColorId, glow);
    }

    private WorldLook FindLook(string sceneName)
    {
        if (WorldLooks != null && !string.IsNullOrEmpty(sceneName))
        {
            for (int i = 0; i < WorldLooks.Length; i++)
            {
                string prefix = WorldLooks[i].ScenePrefix;
                if (!string.IsNullOrEmpty(prefix) && sceneName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return WorldLooks[i];
            }
        }

        return OtherScenes;
    }

#if UNITY_EDITOR
    // change a color in Play mode and see it at once
    private void OnValidate()
    {
        if (Application.isPlaying && _digitMaterial != null) Apply();
    }
#endif
}
