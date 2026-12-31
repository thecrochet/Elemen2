#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// PowerSlateTester: look at every "CAPTURED" slate (ARC, PYROLYSIS, SEDIMENT, AEROGEL, HYDROLYSIS, ENTROPY) one after the other,
// without playing a boss. Editor only: it is never in a build. It saves nothing and unlocks no power.
//
// HOW TO USE: new empty scene > empty object > Add Component > Power Slate Tester (the lists fill themselves) > Play.
//   1 to 6 = show one slate     N = next     F = freeze / unfreeze     A = play them all, on / off
//
// In Play it makes its own camera (same view as the celebration), its own bloom volume and a ball. They go away when Play stops.
public class PowerSlateTester : MonoBehaviour
{
    [Header("Filled by itself (right-click the component > Find Slates to refill)")]
    [Tooltip("The PowerSlateProfile assets, in the order of the keys 1 to 6.")]
    public PowerSlateProfile[] Slates = new PowerSlateProfile[0];
    [Tooltip("The skin of the ball for each slate, same order. Empty slot = no ball.")]
    public Material[] Balls = new Material[0];
    [Tooltip("The bloom of the levels (ELEMENTO_NEON). Empty = no bloom.")]
    public VolumeProfile Bloom;

    [Header("View (same as the celebration)")]
    [Tooltip("PowerUnlockCeremony > Close Distance.")]
    [Min(2f)] public float Distance = 15f;
    [Tooltip("The Field Of View of the level cameras.")]
    [Range(5f, 90f)] public float FieldOfView = 28.08f;
    public Color Background = new Color(0.02f, 0.027f, 0.059f, 1f);

    [Header("Play")]
    [Tooltip("ON = each slate is followed by the next one. OFF = it plays again and again.")]
    public bool PlayAll = true;
    [Tooltip("Seconds of black between two slates.")]
    [Min(0f)] public float Pause = 0.4f;

    private PowerSlate[] _slates = new PowerSlate[0];
    private MeshRenderer _ball;
    private int _current = -1;
    private float _wait;
    private bool _frozen;

    private static readonly string[] Order = { "Base", "Fire", "Earth", "Air", "Water", "Aether" };

    // Unity calls it when the component is added
    private void Reset() { FindSlates(); }

    [ContextMenu("Find Slates")]
    private void FindSlates()
    {
        var slates = new List<PowerSlateProfile>();
        var balls = new List<Material>();
        foreach (string power in Order)
        {
            PowerSlateProfile slate = Find<PowerSlateProfile>("PowerSlate_" + power);
            if (slate == null) continue;
            slates.Add(slate);
            balls.Add(Find<Material>(power == "Base" ? "M_Ball_BaseSpark" : "M_Ball_" + power));
        }

        Slates = slates.ToArray();
        Balls = balls.ToArray();
        Bloom = Find<VolumeProfile>("ELEMENTO_NEON");
    }

    private static T Find<T>(string assetName) where T : Object
    {
        foreach (string id in AssetDatabase.FindAssets(assetName))
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(id));
            if (asset != null && asset.name == assetName) return asset;
        }

        return null;
    }

    private void Start()
    {
        // far from everything else, so nothing of the scene is in the picture
        transform.SetPositionAndRotation(new Vector3(0f, 5000f, 0f), Quaternion.identity);
        transform.localScale = Vector3.one;

        var eye = new GameObject("Tester Camera").AddComponent<Camera>();
        eye.transform.SetParent(transform, false);
        eye.transform.localPosition = new Vector3(0f, 0f, -Distance);
        eye.fieldOfView = FieldOfView;
        eye.clearFlags = CameraClearFlags.SolidColor;
        eye.backgroundColor = Background;
        eye.depth = 100f;
        eye.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        if (Bloom != null)
        {
            Volume volume = new GameObject("Tester Volume").AddComponent<Volume>();
            volume.transform.SetParent(transform, false);
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.sharedProfile = Bloom;
        }

        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Tester Ball";
        Destroy(ball.GetComponent<Collider>());
        ball.transform.SetParent(transform, false);
        _ball = ball.GetComponent<MeshRenderer>();

        _slates = new PowerSlate[Slates.Length];
        for (int i = 0; i < Slates.Length; i++)
        {
            if (Slates[i] == null || Slates[i].Prefab == null)
            {
                Debug.LogWarning("PowerSlateTester: slot " + (i + 1) + " is empty, or its profile has no Prefab.", this);
                continue;
            }

            _slates[i] = Instantiate(Slates[i].Prefab, transform);
            _slates[i].name = Slates[i].name;
            _slates[i].Setup(Slates[i]);
        }

        Show(0);
    }

    private void Update()
    {
        if (_slates.Length == 0) return;

        Keyboard keys = Keyboard.current;
        if (keys != null)
        {
            for (int i = 0; i < _slates.Length && i < 9; i++)
                if (keys[Key.Digit1 + i].wasPressedThisFrame) Show(i);

            if (keys.nKey.wasPressedThisFrame) Show(_current + 1);
            if (keys.aKey.wasPressedThisFrame) PlayAll = !PlayAll;
            if (keys.fKey.wasPressedThisFrame) Freeze(!_frozen);
        }

        // the ball turns a little, like in the game
        if (_ball != null) _ball.transform.Rotate(0f, 25f * Time.deltaTime, 0f);

        PowerSlate now = _slates[_current];
        if (now != null && now.IsPlaying) return;

        _wait += Time.deltaTime;
        if (_wait >= Pause) Show(PlayAll ? _current + 1 : _current);
    }

    private void Show(int index)
    {
        if (_slates.Length == 0) return;

        Freeze(false);
        for (int i = 0; i < _slates.Length; i++) if (_slates[i] != null) _slates[i].Hide();

        _current = index % _slates.Length;
        _wait = 0f;

        Material skin = _current < Balls.Length ? Balls[_current] : null;
        _ball.enabled = skin != null;
        if (skin != null) _ball.sharedMaterial = skin;

        if (_slates[_current] != null) _slates[_current].Play(transform.position, Quaternion.identity);
    }

    private void Freeze(bool on)
    {
        _frozen = on;
        Time.timeScale = on ? 0f : 1f;
    }

    private void OnDestroy() { Time.timeScale = 1f; }

    private void OnGUI()
    {
        string title = _current >= 0 && Slates[_current] != null ? (_current + 1) + "  " + Slates[_current].Title : "no slate found";
        GUI.Label(new Rect(12f, 8f, 900f, 24f), title + (_frozen ? "   [FROZEN]" : "") + (PlayAll ? "   [ALL]" : "   [LOOP]"));
        GUI.Label(new Rect(12f, 28f, 900f, 24f), "1-" + Slates.Length + " choose    N next    F freeze    A all / loop");
    }
}
#endif
