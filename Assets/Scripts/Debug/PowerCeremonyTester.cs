#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// PowerCeremonyTester: plays the REAL celebration (rise, charge, break, slate, light wave, reveal) with any power.
// Do not put it on an object: it adds the tab CEREMONIES to the Debug Menu (F1). Editor only, never in a build.
//
// It opens the boss scene, puts the ball next to the portal and starts PowerUnlockCeremony with the chosen power.
// The boss itself (wave, alert card, explosion) is switched off. No scene is changed and no power is saved.
//   1 to 6 = another power     N = next     R = again     F = freeze / unfreeze     A = play them all, on / off     Q = back to where you were
//
// WHEN YOU DON'T NEED IT ANY MORE: delete this file. The tab goes away, nothing else uses it.
// (PowerUnlockCeremony > EditorSetup was made for it: it can stay, it does nothing alone.)
public class PowerCeremonyTester : MonoBehaviour
{
    public const string OnKey = "PowerCeremonyTester_On";   // used by the old window only
    public const string PowerKey = "PowerCeremonyTester_Power";
    public const string AllKey = "PowerCeremonyTester_All";
    public const string SceneKey = "PowerCeremonyTester_Scene";

    public static readonly PowerUpType[] Powers =
        { PowerUpType.None, PowerUpType.Fire, PowerUpType.Earth, PowerUpType.Air, PowerUpType.Water, PowerUpType.Aether };
    public static readonly string[] Names = { "Base", "Fire", "Earth", "Air", "Water", "Aether" };
    private static readonly string[] Portals =
        { "M_Ceremony_GoldHalo", "M_Portal_FireCore", "M_HubPortal_Earth", "M_HubPortal_Air", "M_HubPortal_Water", "M_Ceremony_Aether" };

    private static readonly Vector3 StartOffset = new Vector3(-4.6f, 1.5f, 0f);   // the ball starts here, from the ceremony object
    private const float PlaceAt = 0.4f;      // seconds after the scene is loaded: the ball is placed
    private const float PlayAt = 1.6f;       // ... and the celebration starts

    // THE STAGE: the scene chosen with the button of the tab. Not chosen, or gone: these ones, the first that exists.
    private const string StageKey = "EKA87_CeremonyStage";
    private static readonly string[] Stages =
    {
        "Assets/Scenes/Demo/POWERS_SHOWCASE.unity",
        "Assets/Scenes/Templates/LEVEL_TEMPLATE_BOSS.unity"
    };
    private static string s_stage;

    private static PowerCeremonyTester s_running;
    private static string s_backTo;

    private PowerUnlockCeremony _ceremony;
    private float _time;
    private float _started = -1f;
    private float _length;
    private bool _placed;
    private bool _frozen;
    private bool _loading;

    private static int Index
    {
        get => Mathf.Clamp(SessionState.GetInt(PowerKey, 0), 0, Powers.Length - 1);
        set => SessionState.SetInt(PowerKey, (value + Powers.Length) % Powers.Length);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Begin()
    {
        PowerUnlockCeremony.EditorSetup = null;
        s_running = null;
        s_stage = null;
        DebugMenu.AddTab("CEREMONIES", DrawTab);
    }

    private static void DrawTab(DebugMenu menu, float x, float y)
    {
        menu.Title(x, y, "WATCH A POWER CEREMONY, FROM THE CHARGE TO THE LIGHT WAVE");
        y += 42f;
        for (int i = 0; i < Names.Length; i++)
        {
            int power = i;
            menu.Button("cer" + i, x + i % 3 * 207f, y + i / 3 * 42f, 196f, Names[i], s_running != null && Index == i, () => Play(menu, power, false));
        }
        y += 84f;
        menu.Button("cerAll", x, y, 610f, "Play all 6", false, () => Play(menu, 0, true));
        y += 60f;
        menu.Label(x, y, "Keys during the show:  1-6 choose   N next   R again   F freeze   A all / loop");
        y += 42f;
        if (s_running != null) menu.Button("cerBack", x, y, 610f, "Stop, back to where I was  (Q)", false, () => { menu.Close(); s_running.Leave(); });
        else menu.Label(x, y, "Q = back to where you were. No power is saved.");
        y += 60f;
        menu.Title(x, y, "THE SCENE OF THE SHOW:  " + System.IO.Path.GetFileNameWithoutExtension(Stage()));
        y += 42f;
        menu.Button("cerStage", x, y, 610f, "Use the scene I am in now", false, () => ChooseStage(menu));
    }

    private static bool Exists(string path)
    {
        return !string.IsNullOrEmpty(path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
    }

    // "" = none found
    private static string Stage()
    {
        if (s_stage != null) return s_stage;

        s_stage = EditorPrefs.GetString(StageKey, "");
        if (Exists(s_stage)) return s_stage;

        // a scene called POWERS_SHOWCASE, "Power Showcase"... wherever it is
        foreach (string id in AssetDatabase.FindAssets("showcase t:Scene"))
        {
            string path = AssetDatabase.GUIDToAssetPath(id);
            if (path.IndexOf("power", StringComparison.OrdinalIgnoreCase) < 0) continue;
            s_stage = path;
            return s_stage;
        }

        s_stage = Array.Find(Stages, Exists) ?? "";
        return s_stage;
    }

    private static void ChooseStage(DebugMenu menu)
    {
        if (FindFirstObjectByType<PowerUnlockCeremony>() == null)
        {
            menu.Say("This scene has no BossCeremony, so it can't play a ceremony.");
            return;
        }

        s_stage = SceneManager.GetActiveScene().path;
        EditorPrefs.SetString(StageKey, s_stage);
        menu.Say("The ceremonies play in this scene from now on.");
    }

    private static void Play(DebugMenu menu, int power, bool all)
    {
        string stage = Stage();
        if (stage.Length == 0)
        {
            menu.Say("No scene for the show. Open one with a BossCeremony, then press Use the scene I am in now.");
            return;
        }

        menu.Close();
        SessionState.SetBool(AllKey, all);
        SessionState.SetString(SceneKey, stage);

        if (s_running == null)
        {
            s_backTo = SceneManager.GetActiveScene().path;
            s_running = new GameObject("Power Ceremony Tester").AddComponent<PowerCeremonyTester>();
            DontDestroyOnLoad(s_running.gameObject);
            PowerUnlockCeremony.EditorSetup = s_running.Prepare;
            SceneManager.sceneLoaded += s_running.SceneLoaded;
        }

        s_running.Load(power);
    }

    private void Leave()
    {
        Freeze(false);
        PowerUnlockCeremony.EditorSetup = null;   // the next scene plays its own ceremony normally
        string back = s_backTo;
        s_running = null;
        Destroy(gameObject);
        EditorSceneManager.LoadSceneInPlayMode(back, new LoadSceneParameters(LoadSceneMode.Single));
    }

    private void OnDestroy()
    {
        if (s_running == this || s_running == null) PowerUnlockCeremony.EditorSetup = null;
        if (s_running == this) s_running = null;
        SceneManager.sceneLoaded -= SceneLoaded;
        RespawnManager.DebugUntouchable = false;
        Time.timeScale = 1f;
    }

    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // you left with Go To: the show is over
        if (scene.path != SessionState.GetString(SceneKey, ""))
        {
            s_running = null;
            Destroy(gameObject);
            return;
        }

        _time = 0f;
        _started = -1f;
        _placed = false;
        _loading = false;
    }

    // Called by the ceremony at the very start of its Awake
    private void Prepare(PowerUnlockCeremony ceremony)
    {
        if (ceremony.gameObject.scene.path != SessionState.GetString(SceneKey, "")) return;   // a real level: hands off

        _ceremony = ceremony;
        PowerUpType power = Powers[Index];

        ceremony.Profile = Find<CeremonyProfile>("Ceremony_" + Names[Index]);
        ceremony.Power = power;
        ceremony.ShowElementLook = true;
        ceremony.BackToBaseLook = power != PowerUpType.None;
        ceremony.HubLockToOpen = "";
        ceremony.Message = "";
        ceremony.Title = null;
        ceremony.BossFinale = null;
        ceremony.ExitSequence = null;
        if (ceremony.Profile != null && ceremony.Profile.Slate != null) ceremony.SlateHold = ceremony.Profile.Slate.TotalTime;

        // the portal of this power
        Material portal = Find<Material>(Portals[Index]);
        if (portal != null && ceremony.PortalRoot != null)
        {
            foreach (Renderer r in ceremony.PortalRoot.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer)) r.sharedMaterial = portal;
        }

        // Free mode: the game itself saves nothing (no power, no time, no chips)
        LevelLoadout loadout = LevelLoadout.Instance;
        if (loadout == null) loadout = gameObject.AddComponent<LevelLoadout>();
        loadout.Mode = LevelLoadout.LevelMode.Free;

        // the boss is not part of the test
        UnityEvent start = ceremony.OnCeremonyStart;
        for (int i = 0; start != null && i < start.GetPersistentEventCount(); i++)
            if (start.GetPersistentTarget(i) is HeatWave) start.SetPersistentListenerState(i, UnityEventCallState.Off);
        foreach (HeatWave wave in FindObjectsByType<HeatWave>(FindObjectsSortMode.None)) wave.gameObject.SetActive(false);
        // the end portal would stand in the picture, next to (or inside) the power portal
        foreach (LevelGoal goal in FindObjectsByType<LevelGoal>(FindObjectsSortMode.None)) goal.gameObject.SetActive(false);
        foreach (SystemAlertCard card in FindObjectsByType<SystemAlertCard>(FindObjectsSortMode.None)) card.gameObject.SetActive(false);
    }

    private void Update()
    {
        Keys();
        if (_loading || _ceremony == null) return;

        RespawnManager.DebugUntouchable = true;   // no fall and no hazard can interrupt the show
        _time += Time.deltaTime;

        if (!_placed && _time >= PlaceAt) PlacePlayer();
        if (_placed && _started < 0f && _time >= PlayAt) StartCeremony();
        if (_started >= 0f && _time >= _started + _length) Load(SessionState.GetBool(AllKey, true) ? Index + 1 : Index);
    }

    private void PlacePlayer()
    {
        CC_ELEMENTO player = FindFirstObjectByType<CC_ELEMENTO>();
        if (player == null) return;

        _placed = true;
        LevelHUD hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null) hud.SetGameplayHudHidden(true);

        // Base: like the end of the tutorial, the ball is still broken and becomes the true one
        BallVisuals ball = player.GetComponentInChildren<BallVisuals>();
        Material broken = Powers[Index] == PowerUpType.None ? Find<Material>("M_Ball_BrokenSpark") : null;
        if (ball != null && broken != null)
        {
            ball.Skins = null;
            ball.NoPowerMaterial = broken;
        }

        Vector3 place = _ceremony.transform.position + StartOffset;
        place.z = player.transform.position.z;
        place = OnGround(place);
        player.Respawn(place, player.transform.rotation, PowerUpType.None, true);
        if (ball != null) ball.RefreshSkin();
    }

    // The ball never starts in the void: on the ground of the scene, or on an invisible floor if there is none
    private static Vector3 OnGround(Vector3 place)
    {
        if (Physics.Raycast(place + Vector3.up, Vector3.down, out RaycastHit ground, 8f, ~0, QueryTriggerInteraction.Ignore))
            return ground.point + Vector3.up * 0.05f;

        BoxCollider floor = new GameObject("Tester Floor (temporary)").AddComponent<BoxCollider>();
        floor.size = new Vector3(4f, 1f, 4f);
        floor.transform.position = place + Vector3.down * 0.5f;
        return place + Vector3.up * 0.05f;
    }

    private void StartCeremony()
    {
        CeremonyProfile p = _ceremony.Profile;
        if (p == null)
        {
            Debug.LogWarning("Power Ceremonies: Ceremony_" + Names[Index] + " was not found in the project.");
            Load(Index + 1);
            return;
        }

        // rolling into the portal by yourself works too: then it has already started
        _ceremony.Play(FindFirstObjectByType<CC_ELEMENTO>());
        if (LevelManager.Instance == null || !LevelManager.Instance.IsFinished) return;   // not yet: try again next frame

        _started = _time;
        float slate = p.Slate != null ? _ceremony.SlateHold : 0f;
        float after = _ceremony.ClimaxTime + _ceremony.HoldTime;
        if (_ceremony.RevealView != null) after = Mathf.Max(after, _ceremony.RevealDelay + _ceremony.RevealMoveTime + _ceremony.RevealHoldTime);
        _length = _ceremony.GlideTime + _ceremony.AwakenTime + p.ChargeTime + p.BreathTime + slate + after + 0.5f;
    }

    private void Load(int index)
    {
        if (_loading) return;

        _loading = true;
        Freeze(false);
        Index = index;
        _ceremony = null;
        EditorSceneManager.LoadSceneInPlayMode(SessionState.GetString(SceneKey, ""), new LoadSceneParameters(LoadSceneMode.Single));
    }

    private void Keys()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null || DebugMenu.IsOpen) return;

        for (int i = 0; i < Powers.Length; i++)
            if (keys[Key.Digit1 + i].wasPressedThisFrame) Load(i);

        if (keys.nKey.wasPressedThisFrame) Load(Index + 1);
        if (keys.rKey.wasPressedThisFrame) Load(Index);
        if (keys.aKey.wasPressedThisFrame) SessionState.SetBool(AllKey, !SessionState.GetBool(AllKey, true));
        if (keys.fKey.wasPressedThisFrame) Freeze(!_frozen);
        if (keys.qKey.wasPressedThisFrame) Leave();
    }

    private void Freeze(bool on)
    {
        _frozen = on;
        Time.timeScale = on ? 0f : 1f;
    }

    private static T Find<T>(string assetName) where T : UnityEngine.Object
    {
        foreach (string id in AssetDatabase.FindAssets(assetName))
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(id));
            if (asset != null && asset.name == assetName) return asset;
        }

        return null;
    }

    private void OnGUI()
    {
        bool all = SessionState.GetBool(AllKey, true);
        GUI.Label(new Rect(12f, 8f, 900f, 24f), (Index + 1) + "  " + Names[Index] + (_frozen ? "   [FROZEN]" : "") + (all ? "   [ALL]" : "   [LOOP]"));
        GUI.Label(new Rect(12f, 28f, 900f, 24f), "1-6 choose    N next    R again    F freeze    A all / loop    Q back");
    }
}
#endif
