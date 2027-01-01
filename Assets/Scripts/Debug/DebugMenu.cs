using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
#endif

// DEBUG MENU: every test cheat in one place, in every scene (hub, levels, tutorial, title).
//
//   F1       open / close (the game is frozen while it is open)
//   F3       FPS and state text (the DebugOverlay, this menu also adds it to scenes that have none, like the hub)
//   ]  [     warp to the next / previous checkpoint
//
// NOTHING TO PLACE IN A SCENE: it creates itself when you press Play.
// It only exists in the Editor and in Development Builds. In a final build this script is empty.
//
// The cheats write in the save file you are playing (Editor saves are separate from the saves of a build).
// The buttons are drawn and clicked by this script: the project uses the new Input System only, where the normal
// GUI.Button gets no click in Play mode.
public class DebugMenu : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // the key that opens the menu. Change it here if F1 bothers you.
    private const Key OpenKey = Key.F1;

    private const float PanelWidth = 1360f;
    private const float Line = 42f;      // height of a row
    private const float ConfirmTime = 3f;

    // grows by itself when more levels are added to the Build Settings
    private float PanelHeight => 780f + Mathf.Max(0, Mathf.CeilToInt(_levels.Count / 6f) - 4) * Line;

    private static readonly string[] HubLocks = { "Fire", "Earth", "Air", "Water", "Core" };
    private static readonly PowerUpType[] Powers = { PowerUpType.Fire, PowerUpType.Earth, PowerUpType.Air, PowerUpType.Water, PowerUpType.Aether };

    private static readonly Color Back = new Color(0.01f, 0.03f, 0.05f, 0.96f);
    private static readonly Color Edge = new Color(0.35f, 0.95f, 1f, 1f);
    private static readonly Color ButtonColor = new Color(0.07f, 0.16f, 0.2f, 1f);
    private static readonly Color HoverColor = new Color(0.12f, 0.32f, 0.38f, 1f);
    private static readonly Color OnColor = new Color(0.1f, 0.5f, 0.3f, 1f);
    private static readonly Color AskColor = new Color(0.65f, 0.18f, 0.1f, 1f);

    private static DebugMenu s_instance;

    // on: a power you own works even where the level does not allow it
    private static bool s_ignoreLevelRules;

    private bool _open;
    private bool _froze;                // this menu stopped the time (not a pause menu that was already open)
    private CursorLockMode _oldLock;
    private bool _oldCursor;
    private EventSystem _events;        // switched off while open: a click must not press a button of the game behind

    private bool _click;                // the mouse was pressed this frame
    private Action _todo;               // what the clicked button does, run in the next Update
    private string _askId;              // a button waiting for its second click
    private float _askUntil;
    private string _message = "";

    private CC_ELEMENTO _player;
    private DebugOverlay _overlay;
    private readonly List<string> _levels = new List<string>();        // W1_L01...
    private readonly List<string> _otherScenes = new List<string>();   // HUB, tutorial...

    private GUIStyle _label;
    private GUIStyle _button;
    private GUIStyle _title;
    private float _scale = 1f;
    private Vector2 _origin;

    // ------------------------------------------------------------------
    // IT CREATES ITSELF
    // ------------------------------------------------------------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        RespawnManager.DebugCantDie = false;
        s_ignoreLevelRules = false;

        GameObject go = new GameObject("DebugMenu (auto)");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<DebugMenu>();
    }

    // For the Tools Window: the same as the key
    public static void Toggle()
    {
        if (s_instance == null) return;
        if (s_instance._open) s_instance.Close();
        else s_instance.Open();
    }

    private void Awake()
    {
        ReadBuildScenes();
        SceneManager.sceneLoaded += OnSceneLoaded;
        PrepareScene();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (s_instance == this) s_instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) PrepareScene();
    }

    private void ReadBuildScenes()
    {
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string scene = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
            if (IsLevel(scene)) _levels.Add(scene);
            else _otherScenes.Add(scene);
        }
    }

    // W1_L01: a W, a digit, _L, two digits
    private static bool IsLevel(string scene)
    {
        return scene.Length == 6 && scene[0] == 'W' && char.IsDigit(scene[1]) && scene[1] != '0'
               && scene[2] == '_' && scene[3] == 'L' && char.IsDigit(scene[4]) && char.IsDigit(scene[5]);
    }

    private void PrepareScene()
    {
        _player = FindFirstObjectByType<CC_ELEMENTO>();
        _overlay = FindFirstObjectByType<DebugOverlay>(FindObjectsInactive.Include);

        // the hub has no LevelCore, so no overlay: add one, hidden until F3
        if (_overlay == null && _player != null)
        {
            _overlay = new GameObject("DebugOverlay (auto)").AddComponent<DebugOverlay>();
            _overlay.Player = _player;
            _overlay.StartVisible = false;
        }

        if (s_ignoreLevelRules) ApplyLevelRules();
    }

    // ------------------------------------------------------------------
    // OPEN / CLOSE
    // ------------------------------------------------------------------
    private void Open()
    {
        if (_open) return;
        _open = true;
        _message = "";
        _askId = null;

        _froze = Time.timeScale > 0f;
        if (_froze) Time.timeScale = 0f;

        _oldLock = Cursor.lockState;
        _oldCursor = Cursor.visible;

        _events = EventSystem.current;
        if (_events != null) _events.enabled = false;
    }

    private void Close()
    {
        if (!_open) return;
        _open = false;
        _todo = null;

        if (_froze) Time.timeScale = 1f;
        _froze = false;

        Cursor.lockState = _oldLock;
        Cursor.visible = _oldCursor;

        if (_events != null) _events.enabled = true;
        _events = null;
    }

    private void Update()
    {
        _click = false;

        // the button clicked in the last frame
        if (_todo != null)
        {
            Action todo = _todo;
            _todo = null;
            todo();
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard[OpenKey].wasPressedThisFrame) Toggle();

        if (!_open) return;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        _click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        if (_askId != null && Time.unscaledTime > _askUntil) _askId = null;
    }

    // ------------------------------------------------------------------
    // THE PANEL
    // ------------------------------------------------------------------
    private void OnGUI()
    {
        if (!_open || Event.current.type != EventType.Repaint) return;

        if (_label == null) MakeStyles();

        // the panel keeps the same look on every screen size
        _scale = Mathf.Min(Screen.width / (PanelWidth + 40f), Screen.height / (PanelHeight + 40f));
        _origin = new Vector2((Screen.width / _scale - PanelWidth) * 0.5f, (Screen.height / _scale - PanelHeight) * 0.5f);

        Matrix4x4 before = GUI.matrix;
        int depth = GUI.depth;
        GUI.depth = -1000;
        GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));

        Fill(new Rect(_origin.x - 2f, _origin.y - 2f, PanelWidth + 4f, PanelHeight + 4f), Edge);
        Fill(new Rect(_origin.x, _origin.y, PanelWidth, PanelHeight), Back);

        Text(30f, 16f, 900f, "DEBUG MENU     save file " + SaveFile.Current + "     " + SceneManager.GetActiveScene().name, _title);
        Button("close", 1210f, 16f, 120f, "CLOSE", false, Close);

        DrawLeft(30f, 75f);
        DrawRight(700f, 75f);

        Text(30f, PanelHeight - 44f, 1300f, _message, _title);

        GUI.matrix = before;
        GUI.depth = depth;
        _click = false;
    }

    private void DrawLeft(float x, float y)
    {
        // ---- money ----
        Text(x, y, 600f, "MONEY   (shop: " + ShopSave.Balance(SkinCatalog.CurrencyType.Diamonds) + " diamonds)", _title);
        y += Line;
        Button("d10", x, y, 145f, "+ 10", false, () => GiveDiamonds(10));
        Button("d100", x + 155f, y, 145f, "+ 100", false, () => GiveDiamonds(100));
        y += Line + 18f;

        // ---- chips ----
        Text(x, y, 600f, "CHIPS   (" + LevelManager.GetTotalSavedStars() + " in total)", _title);
        y += Line;
        Button("c3", x, y, 300f, "+ 3: finish the next level", false, FinishNextLevel);
        Button("cAll", x + 310f, y, 300f, "Finish ALL levels", false, FinishAllLevels);
        y += Line;
        AskButton("cNone", x, y, 610f, "Forget every finished level (times and chips)", ForgetLevels);
        y += Line + 18f;

        // ---- powers ----
        Text(x, y, 600f, "POWERS YOU OWN", _title);
        y += Line;
        bool wall = ElectricitySave.Has();
        Button("pWall", x, y, 196f, "Wall jump", wall, () => SetElectricity(!wall));
        for (int i = 0; i < Powers.Length; i++)
        {
            PowerUpType power = Powers[i];
            bool owned = PowerSave.Has(power);
            int cell = i + 1;
            Button("p" + power, x + cell % 3 * 207f, y + cell / 3 * Line, 196f, power.ToString(), owned, () => SetPower(power, !owned));
        }
        y += Line * 2f;
        Button("pAll", x, y, 300f, "All four", false, AllPowers);
        Button("pNone", x + 310f, y, 300f, "Clear all powers", false, ClearPowers);
        y += Line;
        Button("pRules", x, y, 610f, "Use them even where the level blocks them", s_ignoreLevelRules, ToggleLevelRules);
        y += Line + 18f;

        // ---- help ----
        Text(x, y, 600f, "TEST HELP", _title);
        y += Line;
        Button("hDie", x, y, 300f, "Can't die", RespawnManager.DebugCantDie, ToggleCantDie);
        Button("hFps", x + 310f, y, 300f, "FPS text (F3)", _overlay != null && _overlay.Visible, ToggleOverlay);
        y += Line;
        Button("hPrev", x, y, 300f, "Checkpoint before  [", false, () => Warp(-1));
        Button("hNext", x + 310f, y, 300f, "Checkpoint after  ]", false, () => Warp(+1));
    }

    private void DrawRight(float x, float y)
    {
        // ---- hub ----
        Text(x, y, 630f, "HUB WORLDS", _title);
        y += Line;
        bool inHub = HubUnlockDirector.Instance != null;
        for (int i = 0; i < HubLocks.Length; i++)
        {
            string id = HubLocks[i];
            bool open = SaveFile.GetInt("HubOpen_" + id, 0) == 1;
            Button("w" + id, x + i * 126f, y, 118f, id, open, () => SetWorld(id, !open));
            if (inHub) Button("f" + id, x + i * 126f, y + Line, 118f, "Play film", false, () => PlayFilm(id));
        }
        if (!inHub) Text(x, y + Line, 630f, "Go to the HUB to replay the opening films.", _label);
        y += Line * 2f + 18f;

        // ---- go to ----
        Text(x, y, 630f, "GO TO", _title);
        y += Line;
        y = SceneButtons(_otherScenes, x, y, 3, 210f);
        y = SceneButtons(_levels, x, y, 6, 105f);
        y += 18f;

        // ---- first time ----
        Text(x, y, 630f, "FIRST TIME AGAIN", _title);
        y += Line;
        Button("rCards", x, y, 202f, "Power cards", false, ResetCards);
        AskButton("rShop", x + 210f, y, 202f, "Shop", ResetShop);
        AskButton("rTrials", x + 420f, y, 202f, "Trials", ResetTrials);
        y += Line;
        Button("nAll", x, y, 307f, "Notes: find all (" + NoteLibrary.RecoveredCount() + ")", false, () => SetNotes(true));
        AskButton("nNone", x + 315f, y, 307f, "Notes: forget all", () => SetNotes(false));
        y += Line;
        AskButton("rFile", x, y, 622f, "ERASE save file " + SaveFile.Current + " and restart the game", EraseFile);
    }

    private float SceneButtons(List<string> scenes, float x, float y, int columns, float step)
    {
        string here = SceneManager.GetActiveScene().name;
        for (int i = 0; i < scenes.Count; i++)
        {
            string scene = scenes[i];
            Button("s" + scene, x + i % columns * step, y + i / columns * Line, step - 8f, scene, scene == here, () => GoTo(scene));
        }
        return y + Mathf.CeilToInt(scenes.Count / (float)columns) * Line;
    }

    // ------------------------------------------------------------------
    // DRAWING
    // ------------------------------------------------------------------
    private void MakeStyles()
    {
        _label = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleLeft, wordWrap = false };
        _label.normal.textColor = Color.white;
        _button = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
        _title = new GUIStyle(_label) { fontSize = 20, fontStyle = FontStyle.Bold };
        _title.normal.textColor = Edge;
    }

    private static void Fill(Rect rect, Color color)
    {
        Color before = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = before;
    }

    private void Text(float x, float y, float width, string text, GUIStyle style)
    {
        style.Draw(new Rect(_origin.x + x, _origin.y + y, width, Line - 6f), text, false, false, false, false);
    }

    // x and y are inside the panel. on = green.
    private void Button(string id, float x, float y, float width, string text, bool on, Action action)
    {
        Draw(id, x, y, width, text, on ? OnColor : ButtonColor, action);
    }

    // it erases something: the first click asks, the second one (in the next 3 seconds) does it
    private void AskButton(string id, float x, float y, float width, string text, Action action)
    {
        bool asking = _askId == id;
        Draw(id, x, y, width, asking ? "Sure? Click again" : text, asking ? AskColor : ButtonColor, () =>
        {
            if (_askId == id)
            {
                _askId = null;
                action();
                return;
            }
            _askId = id;
            _askUntil = Time.unscaledTime + ConfirmTime;
        });
    }

    private void Draw(string id, float x, float y, float width, string text, Color color, Action action)
    {
        Rect rect = new Rect(_origin.x + x, _origin.y + y, width, Line - 6f);
        bool hover = rect.Contains(MousePoint());

        Fill(rect, hover && color == ButtonColor ? HoverColor : color);
        _button.Draw(rect, text, false, false, false, false);

        if (hover && _click) _todo = action;
    }

    // the Input System counts from the bottom of the screen, the GUI from the top
    private Vector2 MousePoint()
    {
        if (Mouse.current == null) return new Vector2(-1f, -1f);
        Vector2 mouse = Mouse.current.position.ReadValue();
        return new Vector2(mouse.x / _scale, (Screen.height - mouse.y) / _scale);
    }

    // ------------------------------------------------------------------
    // MONEY AND CHIPS
    // ------------------------------------------------------------------
    private void GiveDiamonds(int amount)
    {
        ShopSave.AddTestMoney(SkinCatalog.CurrencyType.Diamonds, amount);
        _message = "+" + amount + " diamonds to spend. An open shop shows them when you open it again.";
    }

    // Chips are not a number in the save: they are the chips of each finished level
    private void FinishNextLevel()
    {
        foreach (string level in _levels)
        {
            if (LevelManager.GetSavedStars(level) >= 3 && SaveFile.HasKey("BestTime_" + level)) continue;
            Finish(level);
            SaveFile.Save();
            _message = level + " is finished with 3 chips.";
            return;
        }
        _message = "Every level already has its 3 chips.";
    }

    private void FinishAllLevels()
    {
        foreach (string level in _levels) Finish(level);
        SaveFile.Save();
        _message = _levels.Count + " levels are finished with 3 chips.";
    }

    // a real best time is kept
    private static void Finish(string level)
    {
        SaveFile.SetInt("Stars_" + level, 3);
        if (!SaveFile.HasKey("BestTime_" + level)) SaveFile.SetFloat("BestTime_" + level, 59.99f);
    }

    private void ForgetLevels()
    {
        foreach (string level in _levels)
        {
            SaveFile.DeleteKey("Stars_" + level);
            SaveFile.DeleteKey("BestTime_" + level);
        }
        SaveFile.Save();
        _message = "No level is finished any more.";
    }

    // ------------------------------------------------------------------
    // POWERS
    // ------------------------------------------------------------------
    private void SetElectricity(bool owned)
    {
        ElectricitySave.Set(owned);
        RefreshPlayer();
        _message = "Wall jump: " + (owned ? "owned" : "not owned");
    }

    private void SetPower(PowerUpType power, bool owned)
    {
        PowerSave.Set(power, owned);
        RefreshPlayer();
        _message = power + ": " + (owned ? "owned" : "not owned");
        if (owned && power != PowerUpType.Aether && _player != null && !_player.OwnsPower(power)) _message += ", but this level blocks it.";
    }

    private void AllPowers()
    {
        ElectricitySave.Set(true);
        foreach (PowerUpType power in Powers)
            if (power != PowerUpType.Aether) PowerSave.Set(power, true);
        RefreshPlayer();
        _message = "Wall jump and the four powers are owned.";
    }

    private void ClearPowers()
    {
        PowerSave.Clear();   // the wall jump too
        RefreshPlayer();
        _message = "No power left, not even the wall jump.";
    }

    private void RefreshPlayer()
    {
        if (_player != null) _player.RefreshPowers();
    }

    private void ToggleLevelRules()
    {
        s_ignoreLevelRules = !s_ignoreLevelRules;
        ApplyLevelRules();
        _message = s_ignoreLevelRules ? "The powers you own work in every level." : "Each level decides again which powers work.";
    }

    // Only where a LevelLoadout decides: in the hub the gravity shafts and the races set their own rules
    private void ApplyLevelRules()
    {
        LevelLoadout loadout = LevelLoadout.Instance;
        if (loadout == null || _player == null || HubRace.Instance != null) return;

        PowerMask allowed = s_ignoreLevelRules
            ? PowerMask.Fire | PowerMask.Air | PowerMask.Earth | PowerMask.Water | PowerMask.Aether
            : loadout.AllowedPowers;
        _player.SetLoadout(allowed, loadout.IsFreeMode, loadout.DebugUnlockAll);
    }

    // ------------------------------------------------------------------
    // TEST HELP
    // ------------------------------------------------------------------
    private void ToggleCantDie()
    {
        RespawnManager.DebugCantDie = !RespawnManager.DebugCantDie;
        _message = RespawnManager.DebugCantDie
            ? "Nothing kills you. A fall brings you back to the last checkpoint. Best times still count!"
            : "You can die again.";
    }

    private void ToggleOverlay()
    {
        if (_overlay != null) _overlay.Visible = !_overlay.Visible;
    }

    private void Warp(int direction)
    {
        if (_overlay == null) { _message = "No player in this scene."; return; }
        _message = _overlay.Warp(direction) ? "Warped. Close the menu to play." : "No checkpoint to go to here.";
    }

    // ------------------------------------------------------------------
    // HUB AND SCENES
    // ------------------------------------------------------------------
    private void SetWorld(string id, bool open)
    {
        if (open) SaveFile.SetInt("HubOpen_" + id, 1);
        else SaveFile.DeleteKey("HubOpen_" + id);
        SaveFile.Save();

        // the hub reads its doors when it loads
        if (HubUnlockDirector.Instance != null) GoTo(SceneManager.GetActiveScene().name);
        else _message = "The " + id + " world is " + (open ? "open" : "closed") + " in the hub.";
    }

    // the Test Shot of HubUnlockDirector: nothing is saved, everything is put back at the end
    private void PlayFilm(string id)
    {
        HubUnlockDirector director = HubUnlockDirector.Instance;
        if (director == null || director.Shots == null) return;

        foreach (HubUnlockShot shot in director.Shots)
        {
            if (shot == null || shot.Lock == null || shot.Lock.Id != id) continue;
            Close();
            director.TestShot = shot;
            director.PlayTestShot();
            return;
        }
        _message = "The " + id + " world has no opening film.";
    }

    private void GoTo(string scene)
    {
        Close();
        Elemento.Audio.ElementoMusicEngine.LoadSceneWithFade(scene, true);
    }

    // ------------------------------------------------------------------
    // FIRST TIME AGAIN
    // ------------------------------------------------------------------
    private void ResetCards()
    {
        PowerCardSave.ResetAll();
        _message = "Each power card shows again at the next power gate.";
    }

    private void ResetShop()
    {
        // the list of skins is held by the ball
        BallVisuals ball = FindFirstObjectByType<BallVisuals>(FindObjectsInactive.Include);
        SkinCatalog catalog = ball != null ? ball.Skins : null;
        if (catalog == null)
        {
            _message = "No skin list found in this scene. Try it in the hub.";
            return;
        }

        ShopSave.Reset(catalog);
        _message = "Purchases and test diamonds are gone. The ball changes at the next scene.";
    }

    private void ResetTrials()
    {
#if UNITY_EDITOR
        if (Trials.Catalog != null)
        {
            Trials.TestForgetAll();
            _message = "The trials are forgotten (the ones you already deserve come back).";
            return;
        }
        _message = "No trials in this scene. Try it in the hub.";
#else
        _message = "The trials can only be reset inside Unity.";
#endif
    }

    private void SetNotes(bool found)
    {
        for (int i = 1; i <= NoteLibrary.NoteCount; i++)
        {
            if (found) NoteLibrary.Recover(i);
            else NoteLibrary.Forget(i);
        }
        SaveFile.Save();
        _message = found ? "Every note is found." : "Every note is forgotten.";
    }

    private void EraseFile()
    {
        SaveFile.Erase(SaveFile.Current);
        GoTo(_otherScenes.Count > 0 ? _otherScenes[0] : SceneManager.GetActiveScene().name);   // Boot, the first scene of the build
    }
#endif
}
