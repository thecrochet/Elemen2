using UnityEngine;

// The theme of a secret portal (BAD SECTORS): its 8 colors, its background and its light. One asset per portal.
// Put it in "Look" of the SecretView of a level: the whole level changes at once, nothing else to touch.
// Create > Elemento > Secret Look
[CreateAssetMenu(menuName = "Elemento/Secret Look", fileName = "Look_")]
public class SecretLook : ScriptableObject
{
    [Header("Colors")]
    [Tooltip("8 colors, from the darkest to the brightest. Everything that is not alive (blocks, background) is drawn with these only.")]
    public Color[] Colors = new Color[8];
    [Tooltip("The picture effects of the game (ELEMENTO_NEON) make everything about 20% darker. This gives it back, so the screen shows the colors above.")]
    [Range(1f, 2f)] public float Brightness = 1.28f;
    [Tooltip("The brightest color shines a little more than the screen can show: this is what gives it a glow. 1 = no glow.")]
    [Range(1f, 3f)] public float Glow = 1.3f;

    [Header("Background")]
    [Tooltip("A material with the shader Elemento/SecretSky. Its Scene drop-down chooses the picture.")]
    public Material Background;

    [Header("Light of the ball")]
    [Tooltip("How far it reaches, in world units.")]
    [Range(1f, 15f)] public float LightRadius = 6.2f;
    [Range(0f, 2f)] public float LightStrength = 0.95f;
    [Tooltip("The same light on the background. Keep it lower: the background must always be darker than the edges of the blocks.")]
    [Range(0f, 1f)] public float LightOnBackground = 0.7f;

    [Header("Far from the ball (0 = black)")]
    [Tooltip("Edge far from the ball: the TOP of the blocks. This is where the player lands, never make it hard to see.")]
    [Range(0f, 1.5f)] public float TopEdgeFar = 0.84f;
    [Tooltip("Edge far from the ball: the left and right SIDES of the blocks.")]
    [Range(0f, 1.5f)] public float SideEdgeFar = 0.8f;
    [Tooltip("The bricks inside the blocks.")]
    [Range(0f, 1.5f)] public float BricksFar = 0.52f;
    [Tooltip("The background.")]
    [Range(0f, 1.5f)] public float BackgroundFar = 0.54f;

#if UNITY_EDITOR
    // a color changed here is seen at once in the open level
    private void OnValidate()
    {
        foreach (SecretView view in FindObjectsByType<SecretView>(FindObjectsSortMode.None))
            if (view.Look == this) view.SendLook();
    }
#endif
}
