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
//   G        fly through walls (DebugPlayerTools)
//   H U O K L   hitboxes, hide UI, slow motion, freeze, next frame (DebugViewTools)
//            every key is in DebugKeys.cs
//   ]  [     warp to the next / previous checkpoint
//
// FOUR TABS: Player, Level, Progress, Go to. Another script can add its own tab with DebugMenu.AddTab: PowerCeremonyTester does it.
// To throw such a tab away, delete its script: this menu does not know it.
//
// NOTHING TO PLACE IN A SCENE: it creates itself when you press Play.
// It only exists in the Editor and in Development Builds. In a final build this script is empty.
//
// A time, chips, a trial or a race won after a cheat (can't die, fly, a jump, powers the level blocks) are NOT saved,
// until the scene is loaded again without cheats. The tab Progress writes in the save on purpose.
// The cheats write in the save file you are playing (Editor saves are separate from the saves of a build).
// The buttons are drawn and clicked by this script: the project uses the new Input System only, where the normal
// GUI.Button gets no click in Play mode.
public class DebugMenu : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private const float PanelWidth = 1360f;
    private const float Line = 42f;      // height of a row
    private const float ConfirmTime = 3f;

    // grows by itself when more levels are added to the Build Settings
    private float PanelHeight => 800f + Mathf.Max(0, Mathf.CeilToInt(_levels.Count / 10f) - 9) * Line;

    private static readonly string[] HubLocks = { "Fire", "Earth", "Air", "Water", "Core" };
    private static readonly PowerUpType[] Powers = { PowerUpType.Fire, PowerUpType.Earth, PowerUpType.Air, PowerUpType.Water, PowerUpType.Aether };

    private static readonly Color Back = new Color(0.01f, 0.03f, 0.05f, 0.96f);
    private static readonly Color Edge = new Color(0.35f, 0.95f, 1f, 1f);
    private static readonly Color ButtonColor = new Color(0.07f, 0.16f, 0.2f, 1f);
    private static readonly Color HoverColor = new Color(0.12f, 0.32f, 0.38f, 1f);
    private static readonly Color OnColor = new Color(0.1f, 0.5f, 0.3f, 1f);
    private static readonly Color AskColor = new Color(0.65f, 0.18f, 0.1f, 1f);

    private static DebugMenu s_instance;

    // ---- the tabs ----
    private struct Tab
    {
        public string Name;
        public Action<DebugMenu, float, float> Draw;   // the menu, x and y of the top left corner
    }

    private static readonly List<Tab> s_extraTabs = new List<Tab>();
    private static int s_tab;   // the last one used stays open
    private readonly List<Tab> _tabs = new List<Tab>();

    public static bool IsOpen => s_instance != null && s_instance._open;

    // Call it from a [RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]. In "draw", use Title, Label, Button, AskButton, Say and Close.
    public static void AddTab(string name, Action<DebugMenu, float, float> draw)
    {
        s_extraTabs.RemoveAll(tab => tab.Name == name);
        s_extraTabs.Add(new Tab { Name = name, Draw = draw });
    }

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
    private DebugPlayerTools _tools;
    private DebugViewTools _view;
    private DebugRespawnPoint _mySpot;      // the place saved with the menu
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
        SkinCatalog.DebugOwnAll = false;
        LevelManager.DebugCheated = false;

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
        _tabs.Add(new Tab { Name = "PLAYER", Draw = (menu, x, y) => DrawPlayer(x, y) });
        _tabs.Add(new Tab { Name = "LEVEL", Draw = (menu, x, y) => DrawLevel(x, y) });
        _tabs.Add(new Tab { Name = "PROGRESS", Draw = (menu, x, y) => DrawProgress(x, y) });
        _tabs.Add(new Tab { Name = "GO TO", Draw = (menu, x, y) => DrawGoTo(x, y) });
        _tabs.AddRange(s_extraTabs);

        _tools = gameObject.AddComponent<DebugPlayerTools>();
        _view = gameObject.AddComponent<DebugViewTools>();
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

        // a new scene is a new run: clean again, if no cheat stays on
        LevelManager.DebugCheated = CheatsOn;

        _mySpot = null;
        _points.Clear();
        _points.AddRange(FindObjectsByType<DebugRespawnPoint>(FindObjectsSortMode.None));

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

    public void Close()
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
        if (keyboard != null && keyboard[DebugKeys.Menu].wasPressedThisFrame) Toggle();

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
        if (Event.current.type != EventType.Repaint) return;

        if (_label == null) MakeStyles();
        if (!_open)
        {
            DrawReminder();
            return;
        }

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

        s_tab = Mathf.Clamp(s_tab, 0, _tabs.Count - 1);
        for (int i = 0; i < _tabs.Count; i++)
        {
            int tab = i;
            Button("tab" + i, 30f + i * 205f, 66f, 195f, _tabs[i].Name, i == s_tab, () => { s_tab = tab; _message = ""; });
        }

        _tabs[s_tab].Draw(this, 30f, 130f);

        Text(30f, PanelHeight - 44f, 1300f, _message, _title);

        GUI.matrix = before;
        GUI.depth = depth;
        _click = false;
    }

    // a small text in the corner while a cheat is on, so a strange test is never a mystery
    private void DrawReminder()
    {
        if (_view.UIHidden) return;   // a clean picture

        string on = (RespawnManager.DebugCantDie ? "CAN'T DIE   " : "")
                  + (DebugPlayerTools.IsFlying ? "FLYING (Jump = drop)   " : "")
                  + (s_ignoreLevelRules ? "ALL OWNED POWERS WORK   " : "")
                  + (_view.Frozen ? "FROZEN (" + DebugKeys.NextFrame + " = next frame)   " : _view.Speed < 1f ? "SPEED " + Mathf.RoundToInt(_view.Speed * 100f) + " %   " : "")
                  + (LevelManager.DebugCheated ? "TIME AND CHIPS NOT SAVED" : "");
        if (on.Length == 0) return;
        _title.Draw(new Rect(12f, Screen.height - 34f, 900f, 28f), on, false, false, false, false);
    }

    // ---------------- PLAYER ----------------
    private void DrawPlayer(float x, float y)
    {
        float right = x + 670f, top = y;

        Title(x, y, "POWERS YOU OWN");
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
        Button("pAll", x, y, 300f, "All of them", false, AllPowers);
        Button("pNone", x + 310f, y, 300f, "Clear all powers", false, ClearPowers);
        y += Line;
        Button("pRules", x, y, 610f, "Use them even where the level blocks them", s_ignoreLevelRules, ToggleLevelRules);

        y = top;
        Title(right, y, "TEST HELP");
        y += Line;
        Button("hDie", right, y, 622f, "Can't die  (a fall = back to the last solid ground)", RespawnManager.DebugCantDie, ToggleCantDie);
        y += Line;
        Button("hFly", right, y, 622f, "Fly through walls  (" + DebugKeys.Fly + ")", DebugPlayerTools.IsFlying, ToggleFly);
        y += Line;
        Button("hFps", right, y, 622f, "FPS and speed text  (F3)", _overlay != null && _overlay.Visible, ToggleOverlay);
        y += Line + 18f;
        Label(right, y, "Flying: stick or arrows = move, Shift or right trigger = fast, Jump = drop.");
        y += Line;
        Label(right, y, "In the hub: E = up, Q = down.");

        y = top + Line * 6f + 18f;
        Title(x, y, "SEE BETTER");
        y += Line;
        Button("vHit", x, y, 300f, "Hitboxes  (" + DebugKeys.Hitboxes + ")", _view.Hitboxes, _view.ToggleHitboxes);
        Button("vUI", x + 310f, y, 300f, "Hide the UI  (" + DebugKeys.HideUI + ")", _view.UIHidden, _view.ToggleUI);
        y += Line;
        Button("vSlow", x, y, 300f, "Speed " + Mathf.RoundToInt(_view.Speed * 100f) + " %  (" + DebugKeys.SlowMotion + ")", _view.Speed < 1f, _view.NextSpeed);
        Button("vFreeze", x + 310f, y, 300f, "Freeze  (" + DebugKeys.Freeze + "),  next frame  (" + DebugKeys.NextFrame + ")", _view.Frozen, FreezeFromMenu);
        y += Line;
        Label(x, y, "Hitboxes: red = kills, green = solid, yellow = trigger, blue = the ball.");
        y += Line + 18f;
        Button("sAll", x, y, 610f, "Own every skin  (not saved, the shop and the menu show them all)", SkinCatalog.DebugOwnAll, ToggleSkins);
    }

    // ---------------- LEVEL ----------------
    private void DrawLevel(float x, float y)
    {
        float right = x + 670f, top = y;

        Title(x, y, "JUMP TO");
        y += Line;
        Button("jPrev", x, y, 300f, "Checkpoint before  [", false, () => Warp(-1));
        Button("jNext", x + 310f, y, 300f, "Checkpoint after  ]", false, () => Warp(+1));
        y += Line;
        Button("jStart", x, y, 300f, "Start of the level", false, JumpToStart);
        Button("jEnd", x + 310f, y, 300f, "Just before the finish", false, JumpToFinish);
        y += Line;
        Button("jPower", x, y, 610f, "Just before the power portal (the end of a boss)", false, JumpToCeremony);
        y += Line + 18f;

        Title(x, y, "YOUR TEST SPOTS");
        y += Line;
        Button("sSave", x, y, 610f, _mySpot == null ? "Remember this place" : "Remember this place instead  (key " + KeyName(_mySpot) + ")", false, SaveSpot);
        y += Line;
        int shown = 0;
        foreach (DebugRespawnPoint point in _points)
        {
            if (point == null || !point.Active || shown == 3) continue;
            DebugRespawnPoint target = point;
            Button("sGo" + shown, x + shown * 207f, y, 196f, "Spot " + KeyName(point), false, () => JumpTo(target.transform.position));
            shown++;
        }
        if (shown == 0) Label(x, y, "None here. Remember a place, or put a DebugRespawnPoint in the level.");

        y = top;
        Title(right, y, "FINISH NOW  (real end card, nothing saved)");
        y += Line;
        for (int i = 0; i <= 3; i++)
        {
            int chips = i;
            Button("win" + i, right + i * 157f, y, 149f, i == 1 ? "1 chip" : i + " chips", false, () => FinishNow(chips));
        }
        y += Line + 18f;
        Title(right, y, "THIS SCENE");
        y += Line;
        Button("again", right, y, 307f, "Load it again", false, () => GoTo(SceneManager.GetActiveScene().name));
    }

    // ---------------- PROGRESS ----------------
    private void DrawProgress(float x, float y)
    {
        float right = x + 670f, top = y;

        Title(x, y, "CHIPS   (" + LevelManager.GetTotalSavedStars() + " in total)");
        y += Line;
        Button("c-1", x, y, 145f, "- 1", false, () => ChangeChips(-1));
        Button("c+1", x + 155f, y, 145f, "+ 1", false, () => ChangeChips(1));
        Button("c3", x + 310f, y, 300f, "Finish the next level", false, FinishNextLevel);
        y += Line;
        Button("cAll", x, y, 300f, "Finish ALL levels", false, FinishAllLevels);
        AskButton("cNone", x + 310f, y, 300f, "Forget all levels", ForgetLevels);
        y += Line + 12f;

        Title(x, y, "DIAMONDS   (" + ShopSave.Balance(SkinCatalog.CurrencyType.Diamonds) + " to spend)");
        y += Line;
        Button("d10", x, y, 145f, "+ 10", false, () => GiveDiamonds(10));
        Button("d100", x + 155f, y, 145f, "+ 100", false, () => GiveDiamonds(100));
        Button("d0", x + 310f, y, 300f, "Back to 0", false, EmptyPurse);
        y += Line;
        Button("dAll", x, y, 300f, "Find all, in every level", false, () => SetDiamonds(true));
        AskButton("dNone", x + 310f, y, 300f, "Forget the found ones", () => SetDiamonds(false));
        y += Line + 12f;

        Title(x, y, "ATOMS / NOTES   (" + NoteLibrary.RecoveredCount() + " of " + NoteLibrary.NoteCount + ")");
        y += Line;
        Button("n-1", x, y, 145f, "- 1", false, () => ChangeNotes(-1));
        Button("n+1", x + 155f, y, 145f, "+ 1", false, () => ChangeNotes(1));
        Button("nAll", x + 310f, y, 145f, "All", false, () => SetNotes(true));
        Button("nNone", x + 465f, y, 145f, "None", false, () => SetNotes(false));

        y = top;
        Title(right, y, "HUB WORLDS");
        y += Line;
        bool inHub = HubUnlockDirector.Instance != null;
        for (int i = 0; i < HubLocks.Length; i++)
        {
            string id = HubLocks[i];
            bool open = SaveFile.GetInt("HubOpen_" + id, 0) == 1;
            Button("w" + id, right + i * 126f, y, 118f, id, open, () => SetWorld(id, !open));
            if (inHub) Button("f" + id, right + i * 126f, y + Line, 118f, "Play film", false, () => PlayFilm(id));
        }
        if (!inHub) Label(right, y + Line, "Go to the HUB to replay the opening films.");
        y += Line * 2f + 12f;

        Title(right, y, "FIRST TIME AGAIN");
        y += Line;
        Button("rCards", right, y, 149f, "Power cards", false, ResetCards);
        Button("rFilms", right + 157f, y, 149f, "Cutscenes", false, ResetCutscenes);
        AskButton("rShop", right + 314f, y, 149f, "Shop", ResetShop);
        AskButton("rTrials", right + 471f, y, 149f, "Trials", ResetTrials);
        y += Line + 12f;

        Title(right, y, "READY-MADE SAVES  (they replace save file " + SaveFile.Current + ")");
        y += Line;
        AskButton("rFile", right, y, 307f, "New game", EraseFile);
        AskButton("preTuto", right + 315f, y, 307f, "Tutorial done", () => MakeSave(1));
        y += Line;
        AskButton("preW1", right, y, 307f, "World 1 done", () => MakeSave(2));
        AskButton("preAll", right + 315f, y, 307f, "Everything", () => MakeSave(3));
    }

    // ---------------- GO TO ----------------
    private void DrawGoTo(float x, float y)
    {
        Title(x, y, "PLACES");
        y += Line;
        y = SceneButtons(_otherScenes, x, y, 6, 217f);
        y += 18f;
        Title(x, y, "LEVELS");
        y += Line;
        SceneButtons(_levels, x, y, 10, 130f);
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

    public void Title(float x, float y, string text) { Text(x, y, 640f, text, _title); }
    public void Label(float x, float y, string text) { Text(x, y, 640f, text, _label); }
    public void Say(string message) { _message = message; }

    // x and y are inside the panel. on = green.
    public void Button(string id, float x, float y, float width, string text, bool on, Action action)
    {
        Draw(id, x, y, width, text, on ? OnColor : ButtonColor, action);
    }

    // it erases something: the first click asks, the second one (in the next 3 seconds) does it
    public void AskButton(string id, float x, float y, float width, string text, Action action)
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

    // chips live in the levels: + goes to the first level that misses one, - takes from the last that has one
    private void ChangeChips(int change)
    {
        for (int i = 0; i < _levels.Count; i++)
        {
            string level = _levels[change > 0 ? i : _levels.Count - 1 - i];
            int chips = LevelManager.GetSavedStars(level) + change;
            if (chips < 0 || chips > 3) continue;

            SaveFile.SetInt("Stars_" + level, chips);
            if (!SaveFile.HasKey("BestTime_" + level)) SaveFile.SetFloat("BestTime_" + level, 59.99f);
            SaveFile.Save();
            _message = level + " now has " + chips + (chips == 1 ? " chip." : " chips.");
            return;
        }
        _message = change > 0 ? "Every level already has its 3 chips." : "There is no chip to take.";
    }

    private void EmptyPurse()
    {
        SkinCatalog.CurrencyType money = SkinCatalog.CurrencyType.Diamonds;
        ShopSave.AddTestMoney(money, -ShopSave.Balance(money));
        _message = "No diamond left to spend. The ones found in the levels are still found.";
    }

    // the diamonds of the levels and of the hub, as if you had picked them up
    private void SetDiamonds(bool found)
    {
        foreach (string level in _levels) SetDiamonds(level, found);
        SetDiamonds(Diamond.HubScene, found);
        SaveFile.Save();
        _message = (found ? "Every diamond is found." : "No diamond is found any more.") + " You see it after loading the scene again.";
    }

    private static void SetDiamonds(string scene, bool found)
    {
        // in the hub only the diamonds already placed
        int count = found && scene == Diamond.HubScene ? Diamond.HubPlaced : Diamond.CountIn(scene);
        for (int id = 0; id < count; id++)
        {
            string key = "Diamond_" + scene + "_" + id;   // the same as in Diamond.cs
            if (found) SaveFile.SetInt(key, 1);
            else SaveFile.DeleteKey(key);
        }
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
            PowerSave.Set(power, true);
        RefreshPlayer();
        _message = "The wall jump and every power are owned.";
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
        if (s_ignoreLevelRules) LevelManager.DebugCheated = true;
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
        if (RespawnManager.DebugCantDie) LevelManager.DebugCheated = true;
        _message = RespawnManager.DebugCantDie
            ? "Nothing kills you. A fall brings you back to the last solid ground. Times and chips are not saved."
            : "You can die again.";
    }

    private void ToggleFly()
    {
        if (!_tools.ToggleFly())
        {
            _message = "There is no ball to fly with right now.";
            return;
        }
        if (DebugPlayerTools.IsFlying) Close();
        else _message = "The ball is dropped.";
    }

    private static bool CheatsOn => RespawnManager.DebugCantDie || s_ignoreLevelRules;

    // the menu itself stops the time: the freeze starts when it closes
    private void FreezeFromMenu()
    {
        bool on = !_view.Frozen;
        Close();
        _view.SetFrozen(on);
    }

    private void ToggleSkins()
    {
        SkinCatalog.DebugOwnAll = !SkinCatalog.DebugOwnAll;
        _message = SkinCatalog.DebugOwnAll ? "Every skin can be worn. Open the shop or the menu again to see them."
                                           : "You own only what you bought. Open the shop or the menu again.";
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
    // JUMPS AND FINISH
    // ------------------------------------------------------------------
    private readonly List<DebugRespawnPoint> _points = new List<DebugRespawnPoint>();

    // The ball is moved alone: no death, the checkpoint and the level stay as they are
    private void JumpTo(Vector3 place)
    {
        if (_player == null) { _message = "No player in this scene."; return; }
        if (LevelManager.Instance != null && LevelManager.Instance.IsFinished) { _message = "The level is already finished."; return; }

        if (DebugPlayerTools.IsFlying) _tools.ToggleFly();
        if (LevelManager.Instance != null) place.z = _player.transform.position.z;
        LevelManager.DebugCheated = true;   // this run is not ranked any more
        _player.Respawn(place, _player.transform.rotation, _player.CurrentPower, true);
        Close();
    }

    private void JumpToStart()
    {
        RespawnManager respawn = RespawnManager.Instance;
        if (respawn == null || respawn.SpawnPoint == null) { _message = "This scene has no start point."; return; }
        JumpTo(respawn.SpawnPoint.position);
    }

    private void JumpToFinish()
    {
        LevelGoal goal = FindFirstObjectByType<LevelGoal>();
        if (goal == null) { _message = "This scene has no finish."; return; }
        JumpTo(Before(goal.transform));
    }

    private void JumpToCeremony()
    {
        PowerUnlockCeremony ceremony = FindFirstObjectByType<PowerUnlockCeremony>();
        if (ceremony == null) { _message = "This scene has no power portal."; return; }
        JumpTo(Before(ceremony.transform));
    }

    // On the ground a few units to the left of a portal. No ground there: in the air, close to it.
    private static Vector3 Before(Transform portal)
    {
        Vector3 middle = portal.position;
        Collider trigger = portal.GetComponentInChildren<Collider>();
        float half = 1f;
        if (trigger != null)
        {
            middle = trigger.bounds.center;
            half = trigger.bounds.extents.x;
        }

        for (float away = 4f; away >= 1.5f; away -= 0.5f)
        {
            Vector3 from = new Vector3(middle.x - half - away, middle.y + 1f, middle.z);
            if (Physics.Raycast(from, Vector3.down, out RaycastHit ground, 12f, ~0, QueryTriggerInteraction.Ignore))
                return ground.point + Vector3.up * 0.05f;
        }
        return new Vector3(middle.x - half - 1.5f, middle.y, middle.z);
    }

    // It uses your DebugRespawnPoint: its key works at once, without this menu
    private void SaveSpot()
    {
        if (_player == null) { _message = "No player in this scene."; return; }

        if (_mySpot == null)
        {
            // the first of the 3 keys that no other spot of the level uses
            Key[] keys = { Key.Digit8, Key.Digit9, Key.Digit0 };
            Key free = Key.None;
            foreach (Key key in keys)
            {
                if (_points.Exists(p => p != null && p.Active && p.HotKey == key)) continue;
                free = key;
                break;
            }
            if (free == Key.None) { _message = "The 3 spots of this level are already used (keys 8, 9 and 0)."; return; }

            _mySpot = new GameObject("DebugRespawnPoint (menu)").AddComponent<DebugRespawnPoint>();
            _mySpot.HotKey = free;
            _mySpot.Player = _player;
            _points.Add(_mySpot);
        }

        _mySpot.transform.SetPositionAndRotation(_player.transform.position, _player.transform.rotation);
        _message = "Place remembered. Press " + KeyName(_mySpot) + " to come back, until the scene changes.";
    }

    private static string KeyName(DebugRespawnPoint point)
    {
        return point.HotKey.ToString().Replace("Digit", "");
    }

    private void FinishNow(int chips)
    {
        LevelManager level = LevelManager.Instance;
        if (level == null) { _message = "This scene is not a level."; return; }
        if (DebugPlayerTools.IsFlying) _tools.ToggleFly();

        Close();
        if (!level.DebugFinish(chips)) Debug.Log("Debug Menu: the level could not be finished now (already finished, or the ball is dead).");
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

    // the intro and ending videos that play only once (CutsceneVideo)
    private void ResetCutscenes()
    {
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            SaveFile.DeleteKey("CutsceneSeen_" + System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)));
        SaveFile.Save();
        _message = "The cutscenes that play once will play again.";
    }

    private void ChangeNotes(int change)
    {
        for (int i = 1; i <= NoteLibrary.NoteCount; i++)
        {
            int note = change > 0 ? i : NoteLibrary.NoteCount + 1 - i;
            if (NoteLibrary.IsRecovered(note) == change > 0) continue;

            if (change > 0) NoteLibrary.Recover(note);
            else NoteLibrary.Forget(note);
            SaveFile.Save();
            _message = "Note " + note + (change > 0 ? " is found." : " is forgotten.");
            return;
        }
        _message = change > 0 ? "Every note is already found." : "There is no note to forget.";
    }

    // ------------------------------------------------------------------
    // READY-MADE SAVES: 1 = tutorial done, 2 = world 1 done, 3 = everything
    // ------------------------------------------------------------------
    private void MakeSave(int stage)
    {
        SaveFile.Erase(SaveFile.Current);
        SaveFile.SetInt("Save_Started", 1);   // the same as in MainMenu.cs: the file is not empty
        ElectricitySave.Set(true);

        if (stage == 2)
        {
            foreach (string level in _levels)
                if (level.StartsWith("W1_", StringComparison.Ordinal)) Finish(level);
            PowerSave.Set(PowerUpType.Fire, true);
            SaveFile.SetInt("HubOpen_Fire", 1);
            SaveFile.SetInt("HubReached_W1_L", 1);
        }

        if (stage == 3)
        {
            foreach (string level in _levels)
            {
                Finish(level);
                SetDiamonds(level, true);
            }
            SetDiamonds(Diamond.HubScene, true);
            foreach (PowerUpType power in Powers) PowerSave.Set(power, true);
            foreach (string id in HubLocks) SaveFile.SetInt("HubOpen_" + id, 1);
            for (int world = 1; world <= 5; world++) SaveFile.SetInt("HubReached_W" + world + "_L", 1);
            for (int i = 1; i <= NoteLibrary.NoteCount; i++) NoteLibrary.Recover(i);
        }

        SaveFile.Save();
        GoTo(Diamond.HubScene);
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
