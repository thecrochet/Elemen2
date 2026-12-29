#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Elemento.Audio;

// EDITOR ONLY. Menu: Elemento > Build Level From Table
//
// WHAT IT DOES
//   SINGLE LEVEL tab
//   You paste a level table (from the Level Sketcher, Gemini, a markdown table, CSV or tab-separated text).
//   1. CHECK reads the table and lists what it WILL do. Nothing in the scene changes.
//   2. BUILD asks once more, then places the prefabs, sets sizes and Inspector values, and leaves the scene
//      UNSAVED so you can look at it and press Ctrl+Z (one undo removes the whole build).
//   "New scene from template" names the scene after the table (LevelCore Notes) and opens the matching world folder.
//
//   BATCH tab (many levels)
//   Reads every .md / .txt table in the inbox folder.
//   - Batch Check changes nothing. It opens LEVEL_TEMPLATE only to read it, and closes it without saving.
//   - Guided Queue: Build Next -> you look -> Save & Next.
//   - Build & Save All Valid: one confirmation that lists every scene, then builds and saves them all.
//
// WHAT IT NEVER DOES
//   It never edits a prefab or material asset, never commits, and never changes LEVEL_TEMPLATE.unity.
//   It refuses to build inside the Templates folder.
//   It only deletes objects when you ask: Update mode leftovers (listed by Check, confirmed by Build) or Clear level.
//   It only saves scenes in the Batch tab (Save & Next, Build & Save All), after you confirmed the list.
//   It only touches Build Settings if you tick "Add saved scenes to Build Settings" (off by default).
//   Overwriting an existing scene first copies the old file to <project>/SceneBackups/ (outside Assets).
//
// WHERE THE SCENE NAME COMES FROM (first match wins)
//   1. a line "Scene: W1_L01" anywhere in the text (optional override)
//   2. the Notes cell of the "@existing | LevelCore" row (the Level Sketcher writes the Scene Name there).
//      Only used if it is a clean file name: letters, numbers, _ and - (no spaces or brackets).
//   3. Batch only: the .md file name, if it is a clean file name.
//   Optional lines "Folder: Assets/..." and "SizeMode: Boxes" / "SizeMode: Units" override the folder and size mode.
//
// MUSIC (optional line "Music: W1_Stage1")
//   The name of a MusicTrackAsset (the file name, or its Track Name), or just its start up to a "_":
//   "Music: W1_Stage1" finds W1_Stage1_Cold_Filament_104bpm. If several tracks start like that, the one
//   without "_Alt_" in its name wins ("W1_Stage2" = French Circuit, not Alt Ignition).
//   After the build, the track goes into the Track field of the music engine of the scene (LevelCore > Music),
//   like dragging it there by hand. Check tells you which track it found. No Music line = the music is not touched.
//   Lines like these are never read as table rows.
//
// TEMPLATE (optional line "Template: LEVEL_TEMPLATE_BOSS")
//   Which scene "New scene from template" (and the Batch tab) copies. A plain name means
//   Assets/Scenes/Templates/<name>.unity; a full "Assets/....unity" path also works.
//   No Template line: a scene name ending in _BOSS (W1_BOSS, FIRE_BOSS...) uses LEVEL_TEMPLATE_BOSS if it exists,
//   every other scene uses LEVEL_TEMPLATE. The Level Sketcher writes the line when its "Boss" button is on.
//
// BOSS SYSTEMS
//   A root object named "BossSystems" (the boss template's container for the alert card, the ceremony, the heat
//   wave, the melter...) is NEVER cleared, never searched for leftovers, even if a table uses it as a Parent.
//   LOCK: a table can only MOVE an object that is inside BossSystems, and write the fields listed for it in
//   "BossDesignFields" (HeatWave: its speeds, zones, gaps, start and end). Any other field is ignored, with a grey line in the
//   report: size, colors, melt, glow, sounds and the finale are set in Unity only.
//   The Speed Zones of the table replace the whole list. A HeatWave row with no zone = no zones (not the ones of the prefab).
//
// TABLE COLUMNS (names are not case sensitive; extra columns are ignored)
//   Step      a label, e.g. 1.4         (used in the object name only when the row has no Name)
//   Prefab    exact prefab name, e.g. Ground_20x1. Type Interactables/DashWall to pick one of two same-named prefabs.
//             Write @existing to move an object that is ALREADY in the scene (StartPortal, End_Portal, LevelCore...).
//   Name      e.g. Ground_20x1_37. This is the object's name in the scene, and how a rebuild finds the object again.
//             Older builds wrote the step in front ("1.37 Ground_20x1_37"): those objects are recognised and replaced.
//   Parent    container, e.g. Environment (created if missing). Empty = Environment. Use A/B for a sub-group.
//   Pos       (x, y, z) pivot position. z may be left out.  Several positions "(1,2,0) (5,2,0)" = several copies.
//             (Or separate X, Y, Z columns.)
//   Rot       (x, y, z) degrees, optional
//   Size      (x, y, z) for a NeonBlock. Optional. Only used on NeonBlock prefabs (ignored, with a warning, on others).
//             - checkbox "Size is in WORLD UNITS" OFF: BOXES, whole numbers.
//             - checkbox ON: world units. The builder divides by the prefab's CellSize. A value that does not fit
//               but is a multiple of 0.25 (0.25, 0.5, 0.75...) switches that block to CellSize 0.25.
//             Sketcher tables always export BOXES, so they switch the checkbox OFF by themselves (can be turned off).
//   Material  name of an existing material, put on the NeonBlock's visual, or on the shape of a NeonShapeMesh prefab
//             (Slope_45 gets the world material like the ground). Optional. Not found = the prefab keeps its own.
//   Set       Field=value; Field=value   (Inspector values on the object, e.g. Travel=(10,0,0); Speed=4.5)
//             Component.Field=value picks a component. Scale=(1,1,1) sets the scale. Objects are not supported.
//             CellSize=0.25 on a NeonBlock row forces that cell size (Size is then divided by it).
//             NeonShapeMesh.Radius=1.2 / NeonShapeMesh.Height=2 / NeonShapeMesh.WedgeSize=(4,4,2) resize Spike, Saw
//             and Slope_45 without touching Scale; the shape is rebuilt right after the values are set.
//   Notes     free text. On the LevelCore row it is the scene name.
//
// ERRORS vs WARNINGS
//   A bad ROW never blocks the build: it is skipped or fixed (yellow warning that starts with SKIPPED or FIXED).
//   Red errors are kept only for things that would break the scene or the batch: building inside Templates,
//   a table with no readable rows, a batch table with no scene name, or two tables for the same scene.
//
// DIAMONDS
//   Every level has exactly 3 diamonds. Do not write an Id: the builder numbers them 0, 1, 2 in table order
//   (the save system needs a different number for each). Check warns when a level does not have 3.
//
// UPDATING A LEVEL YOU ALREADY BUILT (no new scene needed)
//   Edit the table, Check, Build again in the same scene:
//   - a row whose object already exists (same Name + Parent) REPLACES that object with the new values
//   - a new row is added
//   - "Update mode" ON: objects in the builder's containers that are NO LONGER in the table (row deleted or
//     renamed) are LEFTOVERS. Check lists them, Build removes them (same Ctrl+Z as the build).
//   Hand changes you made in the scene to a built object are lost when its row is rebuilt.
//   "Clear level" deletes the builder's containers (Environment and every Parent in the table; PROPS too, but only
//   when "Keep PROPS untouched" is off) and all
//   their children. It only deletes plain empty roots (Transform only, not a prefab), so template objects like
//   LevelCore, StartPortal, End_Portal, LevelFrame are never deleted. It asks first and does not save.
//
// KEEP PROPS ("Keep PROPS untouched" checkbox, ON by default)
//   Unity owns the background, not the table:
//   - every prop row of the table is IGNORED, in a new scene too. Props left in, moved in or deleted from the sketch
//     change nothing in Unity
//   - Update mode never lists or removes anything in PROPS, nor prop prefabs placed by hand in other containers
//   - Clear level keeps PROPS
//   - "Overwrite from template" (Single and Batch) moves the old scene's PROPS into the fresh copy
//   Untick it for a build when the sketch must drive the props again: Build then replaces and removes them.
//
// PROPS (prefabs in Assets/Prefabs/Props/): decoration only. They are the one exception to "Z = 0":
//   give them the Z of their depth band (FG -4..-10, Frame +3..+6, Mid +6..+20, Far +20..+48, Floor below KillY).
//   An empty Parent puts them in "PROPS" (not Environment). A prop left at Z = 0 gets a warning.
//
// THE PREFAB DECIDES Z ("Prefab decides Z" checkbox, ON by default)
//   Every row that is not a prop is placed at the Z saved in its own prefab (0 for most, 0.05 for CheckPoint, Cache_Block...),
//   and an @existing object keeps the Z it has in the scene. The Z written in the table is ignored.
//   To change the depth of an object everywhere: change Position Z on the root of its prefab.
//
// CHILDREN OF A PREFAB (Set column)
//   Child/Field=value sets a value on one child of the prefab, found by its name:
//   Portal_B/Pos=(10,4)   Portal_B/Rot=90   Portal_B/ComesOut=AlongArrow   Portal_B/Exit=none
//   Pos and Rot are relative to the root of the prefab (Pos without Z keeps the child's Z). "none" empties an object field.
//
// SWITCHES (PowerSwitch and SwitchBlock)
//   They are linked by name, so a rebuild never breaks them: PowerSwitch  Set  Group=A
//                                                            SwitchBlock  Set  Group=A; WhenHit=Appear   (or Disappear)
//   Check warns about a switch with no block, and a block with no switch.
//
// GAMEPLAY Z OFFSETS (only when "Prefab decides Z" is OFF; everything that is NOT a prop)
//   Gameplay objects live at Z = 0. The Sketcher can push a block slightly back (+0.05, +0.10...) so two
//   overlapping solid blocks stop z-fighting (flickering edges). The builder accepts that small offset.
//   The limit is "Max gameplay Z" in the window (default 0.5, both directions).
//   A row past the limit is placed AT the limit and gets a warning. Keep it at 0.5 or less: block colliders
//   are 2 units deep, so a small offset still puts them under the ball at Z = 0.
//   Count, DX, DY   optional: repeat an object Count times, moving DX, DY each time.
//
// FOR OTHER TOOLS
//   ElementoLevelTableBuilder.OpenWithTable(tableText, autoCheck) opens this window with a table and checks it.
public class ElementoLevelTableBuilder : EditorWindow
{
    private const string TemplatePath = "Assets/Scenes/Templates/LEVEL_TEMPLATE.unity";
    private const string TemplateFolder = "Assets/Scenes/Templates";
    private const string BossTemplatePath = "Assets/Scenes/Templates/LEVEL_TEMPLATE_BOSS.unity";
    private const string BossSuffix = "_BOSS";
    private static readonly string[] ProtectedRoots = { "BossSystems" };

    // The only fields a table may write on an object inside BossSystems. An object that is not here can only be moved.
    // A new boss (DEFENDER, FAN...): add one line with its name and its gameplay fields.
    private static readonly Dictionary<string, string[]> BossDesignFields = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        { "HeatWave", new[] { "StartDelay", "DefaultSpeed", "DefaultIntensity", "SpeedZones", "CatchUpGap", "CatchUpSpeed", "RestartGap", "EndX" } }
    };
    private const string DefaultParent = "Environment";
    private const string PropsParent = "PROPS";
    private const string PrefKey = "Elemento.LevelTable.LastFolder";
    private const string UnitsKey = "Elemento.LevelTable.SizeInUnits";
    private const string AutoBoxesKey = "Elemento.LevelTable.SketcherBoxes";
    private const string InboxKey = "Elemento.LevelTable.Inbox";
    private const string BuildSettingsKey = "Elemento.LevelTable.AddToBuildSettings";
    private const string LeftoversKey = "Elemento.LevelTable.RemoveLeftovers";
    private const string KeepPropsKey = "Elemento.LevelTable.KeepProps";
    private const string CarryScenePath = "Assets/__PropsCarry_TEMP.unity";   // exists only while PROPS is moved over
    private const string PrefabZKey = "Elemento.LevelTable.PrefabZ";
    private const string MaxZKey = "Elemento.LevelTable.MaxGameplayZ";
    private const string MapKey = "Elemento.LevelTable.FolderMap";
    private const string DefaultInbox = "Assets/LevelTables";
    private const string BackupFolderName = "SceneBackups";
    private const float FineCell = 0.25f;

    private static readonly string[] DefaultMap =
    {
        "W1=Assets/Scenes/Levels/World1_Fire",
        "W2=Assets/Scenes/Levels/World2_Earth",
        "W3=Assets/Scenes/Levels/World3_Air",
        "W4=Assets/Scenes/Levels/World4_Water",
        "W5=Assets/Scenes/Levels/World5_Aether",
        "T=Assets/Scenes/Levels/Tutorial"
    };

    // ---------- data ----------

    private class Msg
    {
        public int Level; // 0 info, 1 warning, 2 error
        public string Text;
    }

    private class Item
    {
        public int Line;
        public string Label;
        public string Prefab;
        public string Parent;
        public string Material;
        public string Set;
        public Vector3 Pos;
        public Vector3 Rot;
        public bool HasSize;
        public Vector3 SizeV;       // as written in the table (-1 = not given on that axis)
        public Vector3 Cells;       // final number of boxes per axis (-1 = keep the prefab's), filled by Check
        public float CellOverride;  // 0 = keep the prefab's CellSize, otherwise set it on the block
        public bool Existing;
        public bool ParentGiven;    // the table wrote a Parent (false = the default was used)
        public bool Skip;           // set by Check: this row has a problem and is left out of the build
        public string AssetPath;
        public GameObject Asset;
    }

    // What the text says about itself (scene name, folder, size mode), read before the table.
    private class TableMeta
    {
        public string SceneName;     // null = none found
        public string SceneSource;   // "LevelCore Notes" or "Scene: line"
        public string Folder;        // from a "Folder:" line, or null
        public bool? InUnits;        // from a "SizeMode:" line, or null
        public bool FromSketcher;    // LevelCore row with a clean scene name and the star times
        public string IgnoredNote;   // LevelCore Notes that was not a clean file name
        public string Music;         // from a "Music:" line, or null (the track is not touched)
        public string Template;      // from a "Template:" line, as written, or null
    }

    private class CheckResult
    {
        public List<Msg> Report = new List<Msg>();
        public List<Item> Items = new List<Item>();
        public int ToCreate, ToReplace, ToMove, NewContainers;
        public int PropsIgnored;     // prop rows left out because "Keep PROPS untouched" is on
        public List<int> NoteNumbers = new List<int>();
        public bool Ok;
    }

    [Serializable]
    private class BatchEntry
    {
        public string File;          // full path of the .md
        public string FileName;
        public string Scene;
        public string TargetPath;    // Assets/.../W1_L01.unity
        public bool Exists;          // scene file existed when checked
        public bool Valid;
        public bool InUnits;
        public bool FromSketcher;
        public string Summary = "";
        public List<string> Errors = new List<string>();
        public List<string> Warnings = new List<string>();
        public List<int> Notes = new List<int>();
        public string Status = "";   // queue / build status
        public bool CreatedByQueue;  // the queue copied the template to TargetPath
        public string Template = TemplatePath;   // the scene this entry is copied from
        public string BackupPath = ""; // where the old scene was copied before overwrite
        public bool Open;            // foldout in the list
    }

    private string _text = "";      // keep this name: ElementoVisualLevelSketcher writes it by reflection
    private Vector2 _tableScroll;
    private Vector2 _reportScroll;
    private Vector2 _batchScroll;
    private List<Msg> _report = new List<Msg>();
    private List<Item> _items = new List<Item>();
    private int _checkedHash;
    private string _checkedScene = "";
    private bool _checkOk;
    private int _toCreate, _toReplace, _toMove, _newContainers, _propsIgnored;
    private bool _linkSpawn = true;
    private bool _movePlayer = true;
    private bool _sizeInUnits;
    private bool _autoSketcherBoxes = true;
    private bool _addToBuildSettings;
    private bool _removeLeftovers = true;   // Update mode
    private bool _keepProps = true;         // PROPS belongs to Unity: the builder never touches it
    private bool _prefabZ = true;           // non-prop rows use the Z of their prefab, not the Z of the table
    private float _maxGameplayZ = 0.5f;     // how far a non-prop may sit from Z = 0 (Sketcher z-fight offsets)
    private string _inbox = DefaultInbox;

    [SerializeField] private int _tab;
    [SerializeField] private List<string> _mapPrefix = new List<string>();
    [SerializeField] private List<string> _mapFolder = new List<string>();
    [SerializeField] private List<BatchEntry> _batch = new List<BatchEntry>();
    [SerializeField] private bool _batchChecked;

    // guided queue (serialized so it survives a script recompile)
    [SerializeField] private List<int> _queue = new List<int>();
    [SerializeField] private int _queuePos;
    [SerializeField] private int _queueState;      // 0 off, 1 waiting for Build Next, 2 built and waiting for Save & Next
    [SerializeField] private bool _queueOverwrite;

    private bool _dropFocus;        // clear text-box focus on the next GUI pass, so new text shows up

    private int _metaHash = int.MinValue;
    private TableMeta _meta;

    private Dictionary<string, List<string>> _index;
    private List<string> _unused;

    [MenuItem("Elemento/Build Level From Table")]
    private static void Open()
    {
        ElementoLevelTableBuilder w = GetWindow<ElementoLevelTableBuilder>("Level Table");
        w.minSize = new Vector2(560f, 560f);
    }

    // Entry point for other editor tools (for example ElementoVisualLevelSketcher "Send to Builder").
    // Opens the window on the Single level tab with this table. autoCheck runs Check (it never builds).
    public static void OpenWithTable(string tableText, bool autoCheck = true)
    {
        ElementoLevelTableBuilder w = GetWindow<ElementoLevelTableBuilder>("Level Table");
        w.minSize = new Vector2(560f, 560f);
        w._tab = 0;
        w._text = tableText ?? "";
        w._checkOk = false;
        w._dropFocus = true;
        List<Msg> pre = new List<Msg>();
        w.ApplyAutoSize(ReadMeta(w._text), pre);
        if (autoCheck) w.Check();
        else w._report = pre;
        w.Focus();
        w.Repaint();
    }

    private void OnEnable()
    {
        _sizeInUnits = EditorPrefs.GetBool(UnitsKey, false);
        _autoSketcherBoxes = EditorPrefs.GetBool(AutoBoxesKey, true);
        _addToBuildSettings = EditorPrefs.GetBool(BuildSettingsKey, false);
        _removeLeftovers = EditorPrefs.GetBool(LeftoversKey, true);
        _keepProps = EditorPrefs.GetBool(KeepPropsKey, true);
        _prefabZ = EditorPrefs.GetBool(PrefabZKey, true);
        _maxGameplayZ = EditorPrefs.GetFloat(MaxZKey, 0.5f);
        _inbox = EditorPrefs.GetString(InboxKey, DefaultInbox);
        LoadMap();
        if (_queueState != 0 && QueueEntry() == null) _queueState = 0;   // queue lost (for example after a recompile)
    }

    // ---------- window ----------

    private void OnGUI()
    {
        if (_dropFocus) { GUI.FocusControl(null); _dropFocus = false; }

        Scene scene = SceneManager.GetActiveScene();
        bool inTemplate = IsTemplatePath(scene.path);

        if (_queueState != 0) DrawQueueBanner(scene);

        _tab = GUILayout.Toolbar(_tab, new[] { "Single level", "Batch (inbox)", "World folders" }, GUILayout.Height(22f));
        EditorGUILayout.Space(2f);

        if (_tab == 1) { DrawBatchTab(); return; }
        if (_tab == 2) { DrawFoldersTab(); return; }

        EditorGUILayout.HelpBox(
            "Scene: " + (string.IsNullOrEmpty(scene.name) ? "(none)" : scene.name) +
            "\n1) Paste the table. 2) New scene from template (named after the table). 3) Check. 4) Build. 5) Look, then save (Ctrl+S)." +
            "\nTweaking a level already built? Skip step 2: paste the new table here, Check, Build (Update mode replaces and cleans).",
            inTemplate ? MessageType.Error : MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Paste from clipboard + Check", GUILayout.Height(24f))) PasteAndCheck();
            if (GUILayout.Button("New scene from template...", GUILayout.Height(24f))) NewSceneFromTemplate();
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Load table from file...")) LoadFile();
            if (GUILayout.Button("Save table to inbox")) SaveTableToInbox();
            if (GUILayout.Button("Copy prefab list for Gemini")) CopyPrefabList();
        }

        EditorGUILayout.LabelField("Table (paste it here)", EditorStyles.boldLabel);
        _tableScroll = EditorGUILayout.BeginScrollView(_tableScroll, GUILayout.Height(170f));
        _text = EditorGUILayout.TextArea(_text, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();

        DrawMetaLine();

        using (new EditorGUILayout.HorizontalScope())
        {
            _linkSpawn = EditorGUILayout.ToggleLeft("Link RespawnManager spawn point if empty", _linkSpawn);
            _movePlayer = EditorGUILayout.ToggleLeft("Move Player to StartPortal/SpawnPoint", _movePlayer);
        }

        EditorGUI.BeginChangeCheck();
        _sizeInUnits = EditorGUILayout.ToggleLeft(
            "Size column is in WORLD UNITS (0.25 steps allowed). Off = Size is a number of boxes (whole numbers).", _sizeInUnits);
        _autoSketcherBoxes = EditorGUILayout.ToggleLeft(
            "Sketcher tables (LevelCore Notes = scene name) always read Size as BOXES", _autoSketcherBoxes);
        if (EditorGUI.EndChangeCheck())
        {
            EditorPrefs.SetBool(UnitsKey, _sizeInUnits);
            EditorPrefs.SetBool(AutoBoxesKey, _autoSketcherBoxes);
            _checkOk = false;   // the table must be checked again with the new meaning
        }

        EditorGUI.BeginChangeCheck();
        _removeLeftovers = EditorGUILayout.ToggleLeft(
            "Update mode: Build also removes LEFTOVERS (objects in the builder's containers that are no longer in the table)", _removeLeftovers);
        if (EditorGUI.EndChangeCheck())
        {
            EditorPrefs.SetBool(LeftoversKey, _removeLeftovers);
            _checkOk = false;
        }

        DrawKeepPropsToggle();
        DrawPrefabZToggle();

        EditorGUI.BeginChangeCheck();
        using (new EditorGUI.DisabledScope(_prefabZ))
            _maxGameplayZ = EditorGUILayout.Slider(new GUIContent("Max gameplay Z (±)",
            "How far a NON-prop row may sit from Z = 0. The Sketcher uses small offsets (+0.05...) to stop overlapping blocks " +
            "from flickering. Rows past this are placed at the limit, with a warning. Props are not affected."), _maxGameplayZ, 0f, 1f);
        if (EditorGUI.EndChangeCheck())
        {
            EditorPrefs.SetFloat(MaxZKey, _maxGameplayZ);
            _checkOk = false;   // the table must be checked again with the new limit
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("1. Check table (changes nothing)", GUILayout.Height(28f))) Check();

            bool fresh = _checkOk && _checkedHash == _text.GetHashCode() && _checkedScene == scene.path && !inTemplate;
            using (new EditorGUI.DisabledScope(!fresh))
            {
                if (GUILayout.Button("2. Build in this scene", GUILayout.Height(28f))) Build();
            }
        }

        using (new EditorGUI.DisabledScope(inTemplate))
        {
            if (GUILayout.Button("Clear level (deletes Environment" + (_keepProps ? "" : ", PROPS") + " and the table's containers; keeps " +
                                 (_keepProps ? "PROPS and " : "") + "template objects)...", GUILayout.Height(20f)))
                Defer(ClearLevel);
        }

        DrawReport();
    }

    private void DrawPrefabZToggle()
    {
        EditorGUI.BeginChangeCheck();
        _prefabZ = EditorGUILayout.ToggleLeft(new GUIContent(
            "Prefab decides Z (the Z written in the table is ignored; props are not concerned)",
            "ON: each object is placed at the Position Z saved on the root of its prefab. StartPortal, End_Portal... keep the Z they have in the scene.\n" +
            "OFF: the Z of the table is used, up to Max gameplay Z."), _prefabZ);
        if (!EditorGUI.EndChangeCheck()) return;
        EditorPrefs.SetBool(PrefabZKey, _prefabZ);
        _checkOk = false;   // the table must be checked again
    }

    // Same checkbox in the Single and Batch tabs.
    private void DrawKeepPropsToggle()
    {
        EditorGUI.BeginChangeCheck();
        _keepProps = EditorGUILayout.ToggleLeft(new GUIContent(
            "Keep PROPS untouched (props are decorated in Unity; the table's prop rows are ignored)",
            "ON: Build, Update mode, Clear level and Overwrite from template leave PROPS alone, " +
            "and every prop row of the table is ignored.\nOFF: the table drives the props again. Hand-placed props are removed by Update mode."), _keepProps);
        if (!EditorGUI.EndChangeCheck()) return;
        EditorPrefs.SetBool(KeepPropsKey, _keepProps);
        _checkOk = false;   // the table must be checked again
    }

    private void DrawMetaLine()
    {
        TableMeta m = CurrentMeta();
        if (string.IsNullOrWhiteSpace(_text)) return;
        StringBuilder sb = new StringBuilder();
        if (m.SceneName != null)
        {
            sb.Append("Table scene: " + m.SceneName + "  (from " + m.SceneSource + ")");
            sb.Append("\nNew scene goes to: " + TargetPathFor(m) + (File.Exists(TargetPathFor(m)) ? "   [ALREADY EXISTS]" : ""));
        }
        else
        {
            sb.Append("Table scene: none found (LevelCore Notes empty or not a clean name). New scene will ask for a name.");
        }
        if (m.IgnoredNote != null) sb.Append("\nLevelCore Notes \"" + m.IgnoredNote + "\" is not a file name, so it is ignored.");
        string tplWhy;
        string tpl = TemplateFor(m, m.SceneName, out tplWhy);
        sb.Append("\nTemplate: " + Path.GetFileNameWithoutExtension(tpl) + (tplWhy == "default" ? "" : "  (" + tplWhy + ")") +
                  (File.Exists(tpl) ? "" : "   [NOT FOUND: make it in " + TemplateFolder + "]"));
        sb.Append("\nSize read as: " + (EffectiveUnits(m) ? "WORLD UNITS" : "BOXES") +
                  (m.InUnits.HasValue ? " (SizeMode line)" : (m.FromSketcher && _autoSketcherBoxes ? " (sketcher table)" : " (checkbox)")));
        EditorGUILayout.HelpBox(sb.ToString(), MessageType.None);
    }

    private void DrawReport()
    {
        EditorGUILayout.LabelField("Report", EditorStyles.boldLabel);
        _reportScroll = EditorGUILayout.BeginScrollView(_reportScroll);
        StringBuilder info = new StringBuilder();
        int shown = 0;
        foreach (Msg m in _report)
        {
            if (m.Level == 0) { info.AppendLine(m.Text); continue; }
            if (shown++ > 60) continue;
            EditorGUILayout.HelpBox(m.Text, m.Level == 2 ? MessageType.Error : MessageType.Warning);
        }
        if (shown > 61) EditorGUILayout.HelpBox((shown - 61) + " more messages not shown.", MessageType.None);
        if (info.Length > 0)
        {
            string s = info.ToString();
            EditorGUILayout.SelectableLabel(s, EditorStyles.textArea,
                GUILayout.Height(Mathf.Max(40f, 15f * (s.Split('\n').Length + 1))));
        }
        EditorGUILayout.EndScrollView();
    }

    // ---------- table meta (scene name, folder, size mode) ----------

    private static bool ValidSceneName(string s)
    {
        return !string.IsNullOrEmpty(s) && Regex.IsMatch(s, @"^[A-Za-z0-9_-]+$");
    }

    private TableMeta CurrentMeta()
    {
        int h = (_text ?? "").GetHashCode();
        if (_meta == null || h != _metaHash) { _meta = ReadMeta(_text); _metaHash = h; }
        return _meta;
    }

    // Reads "Scene:", "Folder:", "SizeMode:", "Music:", "Template:" lines and the LevelCore row's Notes. Changes nothing.
    private static TableMeta ReadMeta(string text)
    {
        TableMeta meta = new TableMeta();
        string lineScene = null;
        Dictionary<string, int> col = null;

        foreach (string rawLine in (text ?? "").Replace("\r", "").Split('\n'))
        {
            string t = rawLine.Trim();
            if (t.Length == 0) continue;

            if (!t.Contains("|"))
            {
                Match mm = Regex.Match(t, @"^(scene|folder|sizemode|music|template)\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                if (mm.Success)
                {
                    string key = mm.Groups[1].Value.ToLowerInvariant();
                    string val = Clean(mm.Groups[2].Value);
                    if (key == "scene" && ValidSceneName(val)) lineScene = val;
                    else if (key == "music" && val.Length > 0) meta.Music = val;
                    else if (key == "template" && val.Length > 0) meta.Template = val;
                    else if (key == "folder" && val.Replace('\\', '/').StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                        meta.Folder = val.Replace('\\', '/').TrimEnd('/');
                    else if (key == "sizemode")
                    {
                        string v = val.ToLowerInvariant();
                        if (v.StartsWith("unit", StringComparison.Ordinal)) meta.InUnits = true;
                        else if (v.StartsWith("box", StringComparison.Ordinal)) meta.InUnits = false;
                    }
                    continue;
                }
            }

            List<string> raw = SplitCells(rawLine);
            if (raw == null) continue;
            List<string> cells = raw.Select(Clean).ToList();
            if (cells.All(c => Regex.IsMatch(c, @"^:?-{2,}:?$") || c.Length == 0)) continue;

            Dictionary<string, int> map = new Dictionary<string, int>();
            for (int k = 0; k < cells.Count; k++)
            {
                string key = ColumnKey(cells[k]);
                if (key != null && !map.ContainsKey(key)) map[key] = k;
            }
            if (map.ContainsKey("prefab") && (map.ContainsKey("pos") || map.ContainsKey("x")) &&
                cells.Count(c => Regex.IsMatch(c, @"\d")) == 0)
            {
                col = map;
                continue;
            }
            if (col == null || meta.SceneName != null || meta.IgnoredNote != null) continue;

            Func<string, string> get = key =>
                col.TryGetValue(key, out int idx) && idx < cells.Count ? cells[idx] : "";

            if (!get("prefab").StartsWith("@", StringComparison.Ordinal)) continue;
            if (!string.Equals(get("name"), "LevelCore", StringComparison.OrdinalIgnoreCase)) continue;

            string note = get("notes");
            if (ValidSceneName(note))
            {
                meta.SceneName = note;
                meta.SceneSource = "LevelCore Notes";
                meta.FromSketcher = Regex.IsMatch(get("set"), @"ThreeStarTime\s*=", RegexOptions.IgnoreCase);
            }
            else if (note.Length > 0) meta.IgnoredNote = note;
        }

        if (lineScene != null)
        {
            meta.SceneName = lineScene;
            meta.SceneSource = "Scene: line";
        }
        return meta;
    }

    // Size mode for a table: SizeMode line > sketcher table (boxes) > checkbox
    private bool EffectiveUnits(TableMeta meta)
    {
        if (meta.InUnits.HasValue) return meta.InUnits.Value;
        if (meta.FromSketcher && _autoSketcherBoxes) return false;
        return _sizeInUnits;
    }

    // Single tab: makes the checkbox match the table, and says so in the report.
    private void ApplyAutoSize(TableMeta meta, List<Msg> msgs)
    {
        bool want = EffectiveUnits(meta);
        if (want == _sizeInUnits) return;
        _sizeInUnits = want;
        EditorPrefs.SetBool(UnitsKey, _sizeInUnits);
        _checkOk = false;
        if (msgs != null)
            msgs.Add(new Msg
            {
                Level = 0,
                Text = (meta.InUnits.HasValue ? "SizeMode line found" : "Level Sketcher table detected") +
                       ": the Size checkbox was switched to " + (want ? "WORLD UNITS." : "BOXES.")
            });
    }

    // ---------- world folders ----------

    private void LoadMap()
    {
        _mapPrefix = new List<string>();
        _mapFolder = new List<string>();
        string saved = EditorPrefs.GetString(MapKey, "");
        IEnumerable<string> lines = string.IsNullOrEmpty(saved) ? DefaultMap : saved.Split('\n');
        foreach (string l in lines)
        {
            int eq = l.IndexOf('=');
            if (eq <= 0) continue;
            _mapPrefix.Add(l.Substring(0, eq).Trim());
            _mapFolder.Add(l.Substring(eq + 1).Trim());
        }
    }

    private void SaveMap()
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < _mapPrefix.Count; i++)
        {
            if (i > 0) sb.Append('\n');
            sb.Append(_mapPrefix[i].Trim() + "=" + _mapFolder[i].Trim());
        }
        EditorPrefs.SetString(MapKey, sb.ToString());
    }

    // Longest prefix wins. "W1" matches W1_L01 (needs the underscore, so W1 never matches W10_L01).
    private string FolderFor(string sceneName)
    {
        string best = null;
        int bestLen = -1;
        for (int i = 0; i < _mapPrefix.Count; i++)
        {
            string p = (_mapPrefix[i] ?? "").Trim();
            if (p.Length == 0 || p.Length <= bestLen) continue;
            if (sceneName.StartsWith(p + "_", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sceneName, p, StringComparison.OrdinalIgnoreCase))
            {
                best = (_mapFolder[i] ?? "").Replace('\\', '/').TrimEnd('/');
                bestLen = p.Length;
            }
        }
        return best ?? EditorPrefs.GetString(PrefKey, "Assets/Scenes/Levels");
    }

    private string TargetPathFor(TableMeta meta)
    {
        if (meta.SceneName == null) return null;
        return (meta.Folder ?? FolderFor(meta.SceneName)) + "/" + meta.SceneName + ".unity";
    }

    private static bool IsTemplatePath(string path)
    {
        string p = (path ?? "").Replace('\\', '/');
        return p.Contains("/Templates/") || string.Equals(p, TemplatePath, StringComparison.OrdinalIgnoreCase);
    }

    // The template a table is copied from: "Template:" line > scene name ending in _BOSS > LEVEL_TEMPLATE.
    // "why" says which rule won (shown under the table and in Check).
    private static string TemplateFor(TableMeta meta, string sceneName, out string why)
    {
        if (meta != null && !string.IsNullOrEmpty(meta.Template))
        {
            string t = meta.Template.Replace('\\', '/').Trim();
            if (!t.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) t = TemplateFolder + "/" + t;
            if (!t.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) t += ".unity";
            why = "Template line";
            return t;
        }
        if (!string.IsNullOrEmpty(sceneName) && sceneName.EndsWith(BossSuffix, StringComparison.OrdinalIgnoreCase) && File.Exists(BossTemplatePath))
        {
            why = "scene name ends with " + BossSuffix;
            return BossTemplatePath;
        }
        why = "default";
        return TemplatePath;
    }

    // Inside BossSystems: removes from the row every field that is not a design field of this object.
    private static void KeepBossDesignFields(Item it, GameObject found, string who, List<Msg> report)
    {
        if (string.IsNullOrEmpty(it.Set) || !IsProtectedRoot(found.transform.root.name)) return;

        BossDesignFields.TryGetValue(found.name, out string[] allowed);
        List<string> kept = new List<string>();
        List<string> ignored = new List<string>();

        foreach (string pair in SplitPairs(it.Set))
        {
            int eq = pair.IndexOf('=');
            string key = (eq > 0 ? pair.Substring(0, eq) : pair).Trim();

            // "HeatWave.EndX" is EndX, "SpeedZones[0].FromX" is SpeedZones. "HeatWaveLook.Active" stays as it is: not in the list.
            string field = key;
            if (field.StartsWith(found.name + ".", StringComparison.OrdinalIgnoreCase)) field = field.Substring(found.name.Length + 1);
            int bracket = field.IndexOf('[');
            if (bracket > 0) field = field.Substring(0, bracket).Trim();

            if (allowed != null && allowed.Contains(field, StringComparer.OrdinalIgnoreCase)) kept.Add(pair);
            else ignored.Add(key);
        }

        if (ignored.Count == 0) return;

        it.Set = string.Join("; ", kept);
        report.Add(new Msg { Level = 0, Text = who + ": " + string.Join(", ", ignored) + " ignored. This part of the boss is set in Unity only." });
    }

    // The table is the whole list of zones: a HeatWave row that sets values but has no zone empties the list
    // (without this, the zones saved in the prefab would stay active in a new boss level).
    private static void ClearUnusedSpeedZones(GameObject found, string set)
    {
        if (string.IsNullOrEmpty(set) || !IsProtectedRoot(found.transform.root.name)) return;
        if (set.IndexOf("SpeedZones", StringComparison.OrdinalIgnoreCase) >= 0) return;
        if (!found.TryGetComponent(out HeatWave wave)) return;

        SerializedObject so = new SerializedObject(wave);
        SerializedProperty zones = so.FindProperty("SpeedZones");
        if (zones == null || zones.arraySize == 0) return;

        zones.arraySize = 0;
        so.ApplyModifiedProperties();
    }

    private static bool IsProtectedRoot(string name)
    {
        foreach (string n in ProtectedRoots)
            if (string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private void DrawFoldersTab()
    {
        EditorGUILayout.HelpBox(
            "Where new scenes go. A scene named W1_L01 goes into the folder of the longest matching prefix (W1).\n" +
            "The prefix must be followed by _ in the name, so W1 never matches W10_L01.\n" +
            "No match = the last folder you used. A \"Folder: Assets/...\" line in a table overrides this.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        int remove = -1;
        for (int i = 0; i < _mapPrefix.Count; i++)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                _mapPrefix[i] = EditorGUILayout.TextField(_mapPrefix[i], GUILayout.Width(60f));
                _mapFolder[i] = EditorGUILayout.TextField(_mapFolder[i]);
                bool exists = AssetDatabase.IsValidFolder(_mapFolder[i]);
                GUILayout.Label(exists ? "ok" : "missing", GUILayout.Width(50f));
                if (GUILayout.Button("Pick", GUILayout.Width(44f)))
                {
                    string picked = PickProjectFolder(_mapFolder[i]);
                    if (picked != null) _mapFolder[i] = picked;
                }
                if (GUILayout.Button("x", GUILayout.Width(22f))) remove = i;
            }
        }
        if (remove >= 0) { _mapPrefix.RemoveAt(remove); _mapFolder.RemoveAt(remove); }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("+ Add prefix")) { _mapPrefix.Add("W6"); _mapFolder.Add("Assets/Scenes/Levels"); }
            if (GUILayout.Button("Reset to defaults") &&
                EditorUtility.DisplayDialog("Reset world folders?", "Replace the list with the default W1..W5 and T folders?", "Reset", "Cancel"))
            {
                EditorPrefs.DeleteKey(MapKey);
                LoadMap();
                GUI.FocusControl(null);
            }
        }
        if (EditorGUI.EndChangeCheck()) SaveMap();
    }

    private static string ProjectRoot()
    {
        return Directory.GetParent(Application.dataPath).FullName.Replace('\\', '/');
    }

    // Returns "Assets/..." for a folder inside the project, or null.
    private static string PickProjectFolder(string start)
    {
        string full = EditorUtility.OpenFolderPanel("Pick a folder inside Assets", string.IsNullOrEmpty(start) ? "Assets" : start, "");
        if (string.IsNullOrEmpty(full)) return null;
        full = full.Replace('\\', '/');
        string root = ProjectRoot() + "/";
        if (!full.StartsWith(root + "Assets", StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog("Not inside Assets", "Pick a folder inside this project's Assets folder.", "OK");
            return null;
        }
        return full.Substring(root.Length);
    }

    // ---------- helpers for the buttons ----------

    private void PasteAndCheck()
    {
        string clip = EditorGUIUtility.systemCopyBuffer;
        if (string.IsNullOrWhiteSpace(clip))
        {
            EditorUtility.DisplayDialog("Clipboard is empty", "Copy the table in the Level Sketcher first (Export Table > Copy to Clipboard).", "OK");
            return;
        }
        _text = clip;
        GUI.FocusControl(null);   // otherwise the text box keeps showing the old text
        Check();
    }

    private void NewSceneFromTemplate()
    {
        TableMeta meta = CurrentMeta();
        string template = TemplateFor(meta, meta.SceneName, out string _);
        string tplName = Path.GetFileName(template);
        if (!File.Exists(template))
        {
            EditorUtility.DisplayDialog("Template not found", template + " does not exist." +
                (template != TemplatePath ? "\n\nMake it first: duplicate LEVEL_TEMPLATE.unity in " + TemplateFolder + " and rename the copy." : ""), "OK");
            return;
        }

        string defaultName = meta.SceneName ?? "W1_L01";
        string start = meta.SceneName != null ? (meta.Folder ?? FolderFor(meta.SceneName)) : EditorPrefs.GetString(PrefKey, "Assets/Scenes/Levels");
        if (!AssetDatabase.IsValidFolder(start)) start = EditorPrefs.GetString(PrefKey, "Assets/Scenes/Levels");

        string path = EditorUtility.SaveFilePanelInProject("New level scene (copy of " + tplName + ")", defaultName, "unity",
            "This copies " + tplName + " to the name you choose and opens it. The template is not changed.", start);
        if (string.IsNullOrEmpty(path)) return;
        path = path.Replace('\\', '/');
        if (IsTemplatePath(path))
        {
            EditorUtility.DisplayDialog("Not in Templates", "Pick a folder outside Templates, so the template is never changed.", "OK");
            return;
        }

        bool overwrite = false;
        if (File.Exists(path))
        {
            int c = EditorUtility.DisplayDialogComplex("\"" + Path.GetFileName(path) + "\" already exists",
                "Open it: opens the scene as it is (Build then replaces objects with the same names).\n\n" +
                "Overwrite from template: the old scene is copied to " + BackupFolderName + "/ (outside Assets), " +
                "then the file is replaced by a fresh copy of " + tplName + ". Links to it (Build Settings, Hub) keep working." +
                (_keepProps ? "\nIts PROPS are moved into the new copy (\"Keep PROPS untouched\" is on)." : "\nIts PROPS are NOT kept (\"Keep PROPS untouched\" is off)."),
                "Open it", "Cancel", "Overwrite from template");
            if (c == 1) return;
            overwrite = c == 2;
            if (!overwrite)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                _checkOk = false;
                Repaint();
                return;
            }
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorPrefs.SetString(PrefKey, Path.GetDirectoryName(path).Replace('\\', '/'));

        if (!PrepareScene(path, template, overwrite, null, out bool _, out string err))
        {
            EditorUtility.DisplayDialog("Could not make the scene", err, "OK");
            return;
        }
        _checkOk = false;
        Repaint();
    }

    private void LoadFile()
    {
        string path = EditorUtility.OpenFilePanel("Level table (.md, .csv, .txt)", InboxFull(), "");
        if (string.IsNullOrEmpty(path)) return;
        _text = File.ReadAllText(path);
        _checkOk = false;
        GUI.FocusControl(null);
        List<Msg> pre = new List<Msg>();
        ApplyAutoSize(ReadMeta(_text), pre);
        _report = pre;
    }

    private string InboxFull()
    {
        string p = (_inbox ?? DefaultInbox).Replace('\\', '/');
        if (Path.IsPathRooted(p)) return p;
        return ProjectRoot() + "/" + p;
    }

    private void SaveTableToInbox()
    {
        if (string.IsNullOrWhiteSpace(_text))
        {
            EditorUtility.DisplayDialog("Nothing to save", "Paste a table first.", "OK");
            return;
        }
        string dir = InboxFull();
        TableMeta meta = CurrentMeta();
        string file;
        if (meta.SceneName != null)
        {
            file = dir + "/" + meta.SceneName + ".md";
            if (File.Exists(file) &&
                !EditorUtility.DisplayDialog("Replace " + meta.SceneName + ".md?", "The inbox already has " + file + ". Replace it with this table?", "Replace", "Cancel"))
                return;
        }
        else
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            file = EditorUtility.SaveFilePanel("Save table to inbox (no scene name found in the table)", dir, "W1_L01", "md");
            if (string.IsNullOrEmpty(file)) return;
        }

        string folder = Path.GetDirectoryName(file);
        if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder)) Directory.CreateDirectory(folder);
        File.WriteAllText(file, _text);
        string rel = ToProjectRelative(file);
        if (rel != null && rel.StartsWith("Assets/", StringComparison.Ordinal)) AssetDatabase.ImportAsset(rel);
        _report = new List<Msg> { new Msg { Level = 0, Text = "Saved to inbox: " + file } };
        Repaint();
    }

    private static string ToProjectRelative(string full)
    {
        string f = (full ?? "").Replace('\\', '/');
        string root = ProjectRoot() + "/";
        return f.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? f.Substring(root.Length) : null;
    }


    // Puts every level prefab name, folder and Inspector field name on the clipboard, so Gemini uses real names.
    private void CopyPrefabList()
    {
        EnsureIndex();
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("PREFAB LIST (from the project, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")");
        sb.AppendLine("Format: Prefab | folder | Z of the prefab | Component: field=default value [enum options]. These fields may go in the Set column.");
        sb.AppendLine("Child/Field = a field on a child of the prefab. Props, managers and pure look or sound fields are left out: they are set in Unity.");
        sb.AppendLine();

        List<string> paths = _index.Values.SelectMany(v => v).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(p => p.IndexOf("/Level/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        p.EndsWith("/LevelCameraBounds.prefab", StringComparison.OrdinalIgnoreCase) ||
                        p.EndsWith("/DebugRespawn.prefab", StringComparison.OrdinalIgnoreCase))
            .Where(p => p.IndexOf("/VFX/", StringComparison.OrdinalIgnoreCase) < 0 && !IsPropPath(p))
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();

        foreach (string p in paths)
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) continue;
            string folder = Path.GetDirectoryName(p).Replace('\\', '/').Replace("Assets/", "");
            sb.AppendLine(Path.GetFileNameWithoutExtension(p) + " | " + folder + " | " +
                          go.transform.localPosition.z.ToString("0.###", CultureInfo.InvariantCulture) + " |" + DesignerFieldsText(go));
        }

        GUIUtility.systemCopyBuffer = sb.ToString();
        EditorUtility.DisplayDialog("Copied", paths.Count + " level prefabs copied to the clipboard (" + sb.Length / 1024 + " KB). Paste them into Gemini.\n\nProps and managers are left out on purpose.", "OK");
    }

    private static readonly string[] ListSkipTypes = { "TextMeshPro", "MusicLayerCue", "PhysicsMover", "ElectricCableNode", "NeonPortalTunnel", "LevelExitSequence", "HeatWaveMouth", "HeatWaveShardWall" };

    // What a level designer can use: each component once, no look, sound or link fields.
    // Children only count when they carry a gameplay script the root does not have (the two portals of TeleportPortals).
    private static string DesignerFieldsText(GameObject go)
    {
        StringBuilder text = new StringBuilder();
        HashSet<string> onRoot = new HashSet<string>(go.GetComponents<MonoBehaviour>().Where(c => c != null).Select(c => c.GetType().Name));
        HashSet<string> done = new HashSet<string>();
        foreach (MonoBehaviour c in go.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (c == null) continue;
            string type = c.GetType().Name;
            bool child = c.gameObject != go;
            if (ListSkipTypes.Contains(type) || (child && onRoot.Contains(type))) continue;
            // one shape is enough: it is the one Set writes to
            string prefix = child && type != "NeonShapeMesh" && type != "NeonBlock" ? c.gameObject.name + "/" : "";
            if (!done.Add(prefix + type)) continue;

            List<string> names = new List<string>();
            SerializedProperty it = new SerializedObject(c).GetIterator();
            bool enter = true;
            while (it.NextVisible(enter))
            {
                enter = false;
                if (it.name.StartsWith("m_", StringComparison.Ordinal) || it.propertyType == SerializedPropertyType.ObjectReference) continue;
                if (it.propertyType == SerializedPropertyType.Enum && it.enumNames.Length > 10) continue;   // sound and effect lists
                if (it.propertyType == SerializedPropertyType.Vector3Int)
                    names.Add(it.name + "=(" + it.vector3IntValue.x + "," + it.vector3IntValue.y + "," + it.vector3IntValue.z + ")");
                else if (it.isArray && it.propertyType != SerializedPropertyType.String)
                    names.Add(it.name + "[" + it.arraySize + "]");
                else
                {
                    string v = ValueText(it);
                    if (v.Length > 0) names.Add(it.name + v);
                }
            }
            if (names.Count > 0) text.Append(" " + prefix + type + ": " + string.Join(", ", names) + ".");
        }
        return text.Length > 0 ? text.ToString() : " -";
    }

    // " = default" text for the prefab list, so Gemini sees sensible starting values and the enum options
    private static string ValueText(SerializedProperty p)
    {
        switch (p.propertyType)
        {
            case SerializedPropertyType.Integer: return "=" + p.intValue;
            case SerializedPropertyType.Float: return "=" + p.floatValue.ToString("0.###", CultureInfo.InvariantCulture);
            case SerializedPropertyType.Boolean: return "=" + (p.boolValue ? "true" : "false");
            case SerializedPropertyType.String: return "=\"" + p.stringValue.Replace("\n", " ") + "\"";
            case SerializedPropertyType.Enum:
                return p.enumValueIndex >= 0 && p.enumValueIndex < p.enumNames.Length
                    ? "=" + p.enumNames[p.enumValueIndex] + " [" + string.Join("/", p.enumNames) + "]" : "";
            case SerializedPropertyType.Vector3:
                Vector3 v = p.vector3Value;
                return "=(" + v.x.ToString("0.##", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.##", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.##", CultureInfo.InvariantCulture) + ")";
            case SerializedPropertyType.Vector2:
                Vector2 w = p.vector2Value;
                return "=(" + w.x.ToString("0.##", CultureInfo.InvariantCulture) + "," + w.y.ToString("0.##", CultureInfo.InvariantCulture) + ")";
            default: return "";
        }
    }

    // True for decoration prefabs in Assets/Prefabs/Props/ (and its world subfolders)
    private static bool IsPropPath(string path)
    {
        return (path ?? "").Replace('\\', '/').IndexOf("/Props/", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // ---------- prefab index ----------

    private static string Norm(string s)
    {
        return Regex.Replace(s ?? "", "[^A-Za-z0-9]", "").ToLowerInvariant();
    }

    private void EnsureIndex()
    {
        _index = new Dictionary<string, List<string>>();
        _unused = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.Contains("/New Folder/") || p.Contains("/ThirdParty/") || p.Contains("/KCC/")) continue;
            if (p.IndexOf("/Unused/", StringComparison.OrdinalIgnoreCase) >= 0) { _unused.Add(p); continue; }
            string key = Norm(Path.GetFileNameWithoutExtension(p));
            if (!_index.TryGetValue(key, out List<string> list)) { list = new List<string>(); _index[key] = list; }
            list.Add(p);
        }
    }

    private string ResolvePrefab(string cell, out string error)
    {
        error = null;
        string name = cell.Replace('\\', '/');
        string folderHint = null;
        int slash = name.LastIndexOf('/');
        if (slash >= 0) { folderHint = name; name = name.Substring(slash + 1); }
        if (name.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 7);

        if (!_index.TryGetValue(Norm(name), out List<string> found))
        {
            string hint = _unused.Any(u => Norm(Path.GetFileNameWithoutExtension(u)) == Norm(name))
                ? " It exists only in an Unused folder: move it in Unity first."
                : " Check the spelling against the prefab list.";
            error = "Prefab not found: \"" + cell + "\"." + hint;
            return null;
        }

        List<string> c = found.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (folderHint != null)
        {
            string tail = "/" + folderHint + ".prefab";
            if (folderHint.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) tail = "/" + folderHint;
            c = c.Where(p => p.EndsWith(tail, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (c.Count > 1)
        {
            List<string> exact = c.Where(p => string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (exact.Count >= 1) c = exact;
        }
        if (c.Count == 1) return c[0];
        if (c.Count == 0) { error = "No prefab matches \"" + cell + "\"."; return null; }
        error = "More than one prefab is called \"" + name + "\": " + string.Join("  |  ", c) +
                ". Write the last folder in front, e.g. Interactables/" + name + ".";
        return null;
    }

    // ---------- table reading ----------

    private static List<string> SplitCsv(string line)
    {
        List<string> cells = new List<string>();
        StringBuilder cur = new StringBuilder();
        int depth = 0;
        bool quote = false;
        foreach (char ch in line)
        {
            if (ch == '"') { quote = !quote; continue; }
            if (!quote)
            {
                if (ch == '(' || ch == '[') depth++;
                else if (ch == ')' || ch == ']') depth = Mathf.Max(0, depth - 1);
                else if (ch == ',' && depth == 0) { cells.Add(cur.ToString().Trim()); cur.Length = 0; continue; }
            }
            cur.Append(ch);
        }
        cells.Add(cur.ToString().Trim());
        return cells;
    }

    private static List<string> SplitCells(string line)
    {
        string t = line.Trim();
        if (t.Length == 0) return null;
        if (t.Count(ch => ch == '|') >= 2)
        {
            if (t.StartsWith("|", StringComparison.Ordinal)) t = t.Substring(1);
            if (t.EndsWith("|", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 1);
            return t.Split('|').Select(x => x.Trim()).ToList();
        }
        if (t.Contains("\t")) return t.Split('\t').Select(x => x.Trim()).ToList();
        if (t.Contains(",")) return SplitCsv(t);
        return null;
    }

    private static string Clean(string s)
    {
        return (s ?? "").Replace("**", "").Replace("`", "").Trim();
    }

    private static string ColumnKey(string header)
    {
        string n = Regex.Replace(header ?? "", "[^A-Za-z]", "").ToLowerInvariant();
        switch (n)
        {
            case "step": case "id": case "no": return "step";
            case "name": case "label": return "name";
            case "parent": case "container": return "parent";
            case "x": case "y": case "z": return n;
            case "rotx": case "roty": case "rotz": return n;
            case "sizex": case "sizey": case "sizez": return n;
            case "set": case "settings": case "values": return "set";
            case "count": case "dx": case "dy": return n;
            case "mat": return "material";
            case "notes": case "note": case "comment": case "comments": return "notes";
        }
        if (n.StartsWith("prefab", StringComparison.Ordinal)) return "prefab";
        if (n.StartsWith("pos", StringComparison.Ordinal)) return "pos";
        if (n.StartsWith("rot", StringComparison.Ordinal)) return "rot";
        if (n.StartsWith("size", StringComparison.Ordinal)) return "size";
        if (n.StartsWith("material", StringComparison.Ordinal)) return "material";
        return null;
    }

    private static List<float> Numbers(string s)
    {
        List<float> r = new List<float>();
        foreach (Match m in Regex.Matches(s ?? "", @"-?\d+(?:\.\d+)?"))
            r.Add(float.Parse(m.Value, CultureInfo.InvariantCulture));
        return r;
    }

    private static bool Whole(float v)
    {
        return Mathf.Abs(v - Mathf.Round(v)) < 0.0001f;
    }

    private static void ReadTable(string text, List<Msg> report, List<Item> items)
    {
        Dictionary<string, int> col = null;
        string[] lines = (text ?? "").Replace("\r", "").Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNo = i + 1;
            List<string> raw = SplitCells(lines[i]);
            if (raw == null) continue;
            List<string> cells = raw.Select(Clean).ToList();
            if (cells.All(c => Regex.IsMatch(c, @"^:?-{2,}:?$") || c.Length == 0)) continue; // |---|---|

            // a header line?
            Dictionary<string, int> map = new Dictionary<string, int>();
            for (int k = 0; k < cells.Count; k++)
            {
                string key = ColumnKey(cells[k]);
                if (key != null && !map.ContainsKey(key)) map[key] = k;
            }
            if (map.ContainsKey("prefab") && (map.ContainsKey("pos") || map.ContainsKey("x")) &&
                cells.Count(c => Regex.IsMatch(c, @"\d")) == 0)
            {
                col = map;
                continue;
            }
            if (col == null) continue; // text before any header

            Func<string, string> get = key =>
                col.TryGetValue(key, out int idx) && idx < cells.Count ? cells[idx] : "";

            string prefabCell = get("prefab");
            if (prefabCell.Length == 0 || prefabCell == "-" || prefabCell == "—") continue;

            // number columns must hold numbers only, so prose can never be read as a position or size
            string badCol = null;
            foreach (string k in new[] { "pos", "x", "y", "z", "rot", "rotx", "roty", "rotz", "size", "sizex", "sizey", "sizez", "count", "dx", "dy" })
                if (col.ContainsKey(k) && !Regex.IsMatch(get(k), @"^[\s\(\)\[\],;\-\d\.uU]*$")) { badCol = k; break; }
            if (badCol != null)
            {
                report.Add(new Msg { Level = 1, Text = "SKIPPED line " + lineNo + " (" + prefabCell + "): the " + badCol + " column has text (\"" + get(badCol) + "\"). Numbers only, like (12, 3, 0). Put words in Notes." });
                continue;
            }

            string label = get("name");
            Match paren = Regex.Match(prefabCell, @"^(.*?)\s*\((.*)\)\s*$");
            if (paren.Success && paren.Groups[1].Value.Length > 0)
            {
                prefabCell = paren.Groups[1].Value.Trim();
                if (label.Length == 0) label = paren.Groups[2].Value.Trim();
            }

            // positions
            List<Vector3> positions = new List<Vector3>();
            if (col.ContainsKey("pos"))
            {
                List<float> n = Numbers(get("pos"));
                if (n.Count == 2) positions.Add(new Vector3(n[0], n[1], 0f));
                else if (n.Count >= 3 && n.Count % 3 == 0)
                    for (int k = 0; k < n.Count; k += 3) positions.Add(new Vector3(n[k], n[k + 1], n[k + 2]));
            }
            else if (col.ContainsKey("x") && col.ContainsKey("y"))
            {
                List<float> x = Numbers(get("x")), y = Numbers(get("y")), z = Numbers(get("z"));
                if (x.Count == 1 && y.Count == 1) positions.Add(new Vector3(x[0], y[0], z.Count > 0 ? z[0] : 0f));
            }
            if (positions.Count == 0)
            {
                report.Add(new Msg { Level = 1, Text = "SKIPPED line " + lineNo + " (" + prefabCell + "): position missing or not readable. Use Pos like (12, 3, 0)." });
                continue;
            }

            Vector3 rot = Vector3.zero;
            if (col.ContainsKey("rot"))
            {
                List<float> n = Numbers(get("rot"));
                if (n.Count == 1) rot = new Vector3(0f, n[0], 0f);
                else if (n.Count >= 3) rot = new Vector3(n[0], n[1], n[2]);
            }
            else
            {
                List<float> rx = Numbers(get("rotx")), ry = Numbers(get("roty")), rz = Numbers(get("rotz"));
                rot = new Vector3(rx.Count > 0 ? rx[0] : 0f, ry.Count > 0 ? ry[0] : 0f, rz.Count > 0 ? rz[0] : 0f);
            }

            // Size is only read here. Whether it is valid depends on the prefab, so Check() decides that.
            bool hasSize = false;
            Vector3 sizeV = new Vector3(-1f, -1f, -1f);
            if (col.ContainsKey("size"))
            {
                List<float> n = Numbers(get("size"));
                if (n.Count >= 1) { hasSize = true; sizeV.x = n[0]; }
                if (n.Count >= 2) sizeV.y = n[1];
                if (n.Count >= 3) sizeV.z = n[2];
            }
            else
            {
                List<float> sx = Numbers(get("sizex")), sy = Numbers(get("sizey")), sz = Numbers(get("sizez"));
                if (sx.Count > 0 || sy.Count > 0 || sz.Count > 0)
                {
                    hasSize = true;
                    if (sx.Count > 0) sizeV.x = sx[0];
                    if (sy.Count > 0) sizeV.y = sy[0];
                    if (sz.Count > 0) sizeV.z = sz[0];
                }
            }

            int count = 1;
            List<float> cn = Numbers(get("count"));
            if (cn.Count > 0) count = Mathf.Clamp(Mathf.RoundToInt(cn[0]), 1, 200);
            List<float> ddx = Numbers(get("dx")), ddy = Numbers(get("dy"));
            Vector3 step = new Vector3(ddx.Count > 0 ? ddx[0] : 0f, ddy.Count > 0 ? ddy[0] : 0f, 0f);

            string stepName = get("step");
            bool existing = prefabCell.StartsWith("@", StringComparison.Ordinal);
            string baseName = existing ? (label.Length > 0 ? label : "") : (label.Length > 0 ? label : prefabCell);
            if (existing && baseName.Length == 0)
            {
                report.Add(new Msg { Level = 1, Text = "SKIPPED line " + lineNo + ": @existing needs the object's name in the Name column." });
                continue;
            }
            int total = positions.Count * count;
            int serial = 0;

            foreach (Vector3 basePos in positions)
            {
                for (int c = 0; c < count; c++)
                {
                    serial++;
                    string finalName = existing ? baseName
                        : ((stepName.Length > 0 && label.Length == 0 ? stepName + " " : "") + baseName + (total > 1 ? " #" + serial : ""));
                    items.Add(new Item
                    {
                        Line = lineNo,
                        Label = finalName,
                        Prefab = prefabCell,
                        Parent = get("parent").Length > 0 ? get("parent") : DefaultParent,
                        ParentGiven = get("parent").Length > 0,
                        Material = get("material"),
                        Set = get("set"),
                        Pos = basePos + step * c,
                        Rot = rot,
                        HasSize = hasSize,
                        SizeV = sizeV,
                        Cells = new Vector3(-1f, -1f, -1f),
                        CellOverride = 0f,
                        Existing = existing
                    });
                }
            }
        }
    }

    // ---------- Size -> number of boxes ----------

    // True when every given axis is a whole number of cells. "cells" gets -1 for axes that were not given.
    private static bool TryCells(Vector3 size, float cell, bool inUnits, out Vector3 cells)
    {
        cells = new Vector3(-1f, -1f, -1f);
        for (int a = 0; a < 3; a++)
        {
            float v = size[a];
            if (v < 0f) continue;                       // not given: keep the prefab's value
            float q = inUnits ? v / cell : v;
            if (!Whole(q) || Mathf.RoundToInt(q) < 1) return false;
            cells[a] = Mathf.RoundToInt(q);
        }
        return true;
    }

    // Works out the final boxes (and a CellSize override if needed) for one NeonBlock row.
    private static void ResolveSize(Item it, NeonBlock nb, string who, List<Msg> report, bool inUnits)
    {
        // a CellSize written in Set always wins
        float setCell = 0f;
        Match m = Regex.Match(it.Set ?? "", @"\bCellSize\s*=\s*(-?\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
        if (m.Success) setCell = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        if (m.Success && setCell <= 0f)
        {
            report.Add(new Msg { Level = 1, Text = "FIXED " + who + ": CellSize must be above 0, so it is ignored (the prefab's CellSize is kept)." });
            it.Set = Regex.Replace(it.Set, @"\bCellSize\s*=\s*-?\d+(?:\.\d+)?\s*;?", "", RegexOptions.IgnoreCase);
            setCell = 0f;
        }

        float cell = setCell > 0f ? setCell : nb.CellSize;

        if (!inUnits)
        {
            if (TryCells(it.SizeV, 1f, false, out Vector3 boxes))
            {
                it.Cells = boxes;
            }
            else
            {
                it.Cells = RoundCells(it.SizeV, 1f);
                report.Add(new Msg
                {
                    Level = 1,
                    Text = "FIXED " + who + ": Size " + Fmt(it.SizeV) + " is not whole boxes, so it was rounded to " + Fmt(it.Cells) +
                           ". If the table is in world units, tick \"Size column is in WORLD UNITS\" in this window."
                });
            }
            return;
        }

        // world units: divide by the cell size of this block
        if (TryCells(it.SizeV, cell, true, out Vector3 c1))
        {
            it.Cells = c1;
            return;
        }

        // not a whole number of boxes: try the fine cell (0.25), unless the table forced a CellSize
        if (setCell <= 0f && TryCells(it.SizeV, FineCell, true, out Vector3 c2))
        {
            it.Cells = c2;
            it.CellOverride = FineCell;
            report.Add(new Msg
            {
                Level = 1,
                Text = who + ": Size " + Fmt(it.SizeV) + " does not fit CellSize " + cell.ToString("0.##", CultureInfo.InvariantCulture) +
                       ". This block gets CellSize 0.25 (its material grid lines will be finer than the neighbours)."
            });
            return;
        }

        // still no fit: round to the nearest box of the CellSize the table set, or of 0.25
        float roundCell = setCell > 0f ? setCell : FineCell;
        it.Cells = RoundCells(it.SizeV, roundCell);
        if (setCell <= 0f) it.CellOverride = FineCell;
        report.Add(new Msg
        {
            Level = 1,
            Text = "FIXED " + who + ": Size " + Fmt(it.SizeV) + " is not a multiple of " + roundCell.ToString("0.##", CultureInfo.InvariantCulture) +
                   ", so it was rounded to the nearest " + roundCell.ToString("0.##", CultureInfo.InvariantCulture) + "u."
        });
    }

    // Nearest whole number of cells per given axis (at least 1). -1 stays -1 (axis not given).
    private static Vector3 RoundCells(Vector3 size, float cell)
    {
        Vector3 c = new Vector3(-1f, -1f, -1f);
        for (int a = 0; a < 3; a++)
            if (size[a] >= 0f) c[a] = Mathf.Max(1, Mathf.RoundToInt(size[a] / cell));
        return c;
    }

    // ---------- Inspector values ----------

    private static List<string> SplitPairs(string set)
    {
        List<string> parts = new List<string>();
        StringBuilder cur = new StringBuilder();
        int depth = 0;
        foreach (char ch in set ?? "")
        {
            if (ch == '(') depth++;
            else if (ch == ')') depth = Mathf.Max(0, depth - 1);
            if (ch == ';' && depth == 0) { parts.Add(cur.ToString().Trim()); cur.Length = 0; continue; }
            cur.Append(ch);
        }
        if (cur.Length > 0) parts.Add(cur.ToString().Trim());
        return parts.Where(p => p.Length > 0).ToList();
    }

    // Finds a field by name (any case). Also reads paths into lists and structs, like
    // SpeedZones[0].FromX: the list grows to fit the number in [ ] if it is too short.
    private static SerializedProperty FindProp(SerializedObject so, string field)
    {
        if (field.IndexOf('.') >= 0 || field.IndexOf('[') >= 0) return FindPath(so, field);
        return FindTopProp(so, field);
    }

    private static SerializedProperty FindPath(SerializedObject so, string path)
    {
        SerializedProperty cur = null;
        foreach (string raw in path.Split('.'))
        {
            string seg = raw.Trim();
            string name = seg;
            int index = -1;
            Match m = Regex.Match(seg, @"^(\w+)\s*\[\s*(\d+)\s*\]$");
            if (m.Success) { name = m.Groups[1].Value; index = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture); }
            else if (!Regex.IsMatch(seg, @"^\w+$")) return null;

            SerializedProperty next = cur == null ? FindTopProp(so, name) : FindChildProp(cur, name);
            if (next == null) return null;

            if (index >= 0)
            {
                if (!next.isArray || next.propertyType == SerializedPropertyType.String || index > 999) return null;
                if (next.arraySize <= index) next.arraySize = index + 1;
                next = next.GetArrayElementAtIndex(index);
            }
            cur = next;
        }
        return cur;
    }

    private static SerializedProperty FindChildProp(SerializedProperty parent, string name)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p != null) return p;
        SerializedProperty it = parent.Copy();
        SerializedProperty end = parent.GetEndProperty();
        bool enter = true;
        while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
        {
            enter = false;
            if (string.Equals(it.name, name, StringComparison.OrdinalIgnoreCase)) return parent.FindPropertyRelative(it.name);
        }
        return null;
    }

    private static SerializedProperty FindTopProp(SerializedObject so, string field)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p != null) return p;
        SerializedProperty it = so.GetIterator();
        bool enter = true;
        while (it.NextVisible(enter))
        {
            enter = false;
            if (string.Equals(it.name, field, StringComparison.OrdinalIgnoreCase)) return so.FindProperty(it.name);
        }
        return null;
    }

    private static bool WriteProp(SerializedProperty p, string v, out string err)
    {
        err = null;
        v = v.Trim().Trim('"');
        List<float> n = Numbers(v);
        switch (p.propertyType)
        {
            case SerializedPropertyType.Integer:
                if (n.Count < 1) { err = "needs a number"; return false; }
                p.intValue = Mathf.RoundToInt(n[0]); return true;
            case SerializedPropertyType.Float:
                if (n.Count < 1) { err = "needs a number"; return false; }
                p.floatValue = n[0]; return true;
            case SerializedPropertyType.Boolean:
                string b = v.ToLowerInvariant();
                if (b == "true" || b == "1" || b == "yes" || b == "on") { p.boolValue = true; return true; }
                if (b == "false" || b == "0" || b == "no" || b == "off") { p.boolValue = false; return true; }
                err = "needs true or false"; return false;
            case SerializedPropertyType.String:
                p.stringValue = v; return true;
            case SerializedPropertyType.Enum:
                int idx = Array.FindIndex(p.enumNames, e => string.Equals(e, v, StringComparison.OrdinalIgnoreCase));
                if (idx < 0 && n.Count == 1 && n[0] >= 0 && n[0] < p.enumNames.Length) idx = (int)n[0];
                if (idx < 0) { err = "options are: " + string.Join(", ", p.enumNames); return false; }
                p.enumValueIndex = idx; return true;
            case SerializedPropertyType.Vector3:
                if (n.Count != 3) { err = "needs 3 numbers like (1,0,0)"; return false; }
                p.vector3Value = new Vector3(n[0], n[1], n[2]); return true;
            case SerializedPropertyType.Vector2:
                if (n.Count != 2) { err = "needs 2 numbers like (1,0)"; return false; }
                p.vector2Value = new Vector2(n[0], n[1]); return true;
            case SerializedPropertyType.Vector3Int:
                if (n.Count != 3) { err = "needs 3 whole numbers"; return false; }
                p.vector3IntValue = new Vector3Int(Mathf.RoundToInt(n[0]), Mathf.RoundToInt(n[1]), Mathf.RoundToInt(n[2])); return true;
            case SerializedPropertyType.ObjectReference:
                if (!string.Equals(v, "none", StringComparison.OrdinalIgnoreCase)) { err = "can only be \"none\" (a table cannot link objects)"; return false; }
                p.objectReferenceValue = null; return true;
            default:
                err = "type " + p.propertyType + " cannot be set from a table"; return false;
        }
    }

    // "Portal_B/Pos=(10,4)": one value on one child of the prefab, found by its name.
    private static void SetOnChild(GameObject target, string childName, string key, string val, bool apply, string who, List<Msg> report)
    {
        Transform child = null;
        foreach (Transform t in target.GetComponentsInChildren<Transform>(true))
            if (t != target.transform && string.Equals(t.name, childName, StringComparison.OrdinalIgnoreCase)) { child = t; break; }
        if (child == null)
        {
            report.Add(new Msg { Level = 1, Text = who + ": " + childName + "/" + key + " was NOT set. This prefab has no child called \"" + childName + "\"." });
            return;
        }

        bool pos = string.Equals(key, "Pos", StringComparison.OrdinalIgnoreCase);
        bool rot = string.Equals(key, "Rot", StringComparison.OrdinalIgnoreCase);
        if (!pos && !rot)
        {
            ApplySet(child.gameObject, key + "=" + val, apply, who + " " + childName, report);
            return;
        }

        List<float> n = Numbers(val);
        if (pos ? n.Count != 2 && n.Count != 3 : n.Count != 1)
        {
            report.Add(new Msg { Level = 1, Text = who + ": " + childName + "/" + key + "=" + val + " was NOT set. It needs " + (pos ? "2 numbers like (10,4)." : "1 number (degrees).") });
            return;
        }
        if (!apply) return;
        Undo.RecordObject(child, "Child " + key);
        if (pos) child.localPosition = new Vector3(n[0], n[1], n.Count == 3 ? n[2] : child.localPosition.z);
        else child.localRotation = Quaternion.Euler(0f, 0f, n[0]);
        PrefabUtility.RecordPrefabInstancePropertyModifications(child);
    }

    // apply = false: only test that every field exists and every value can be read (nothing is written).
    private static void ApplySet(GameObject target, string set, bool apply, string who, List<Msg> report)
    {
        Component[] comps = target.GetComponentsInChildren<Component>(true);

        // Lists filled by index (SpeedZones[0].FromX, SpeedZones[1].Speed...) end up with exactly the
        // number of entries the table gives, so leftover entries from the prefab do not stay active.
        Dictionary<string, int> listSizes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (string pair in SplitPairs(set))
        {
            int eq = pair.IndexOf('=');
            if (eq <= 0) { report.Add(new Msg { Level = 1, Text = who + ": \"" + pair + "\" is not Field=value." }); continue; }
            string key = pair.Substring(0, eq).Trim();
            string val = pair.Substring(eq + 1).Trim();

            int slash = key.IndexOf('/');
            if (slash > 0)
            {
                SetOnChild(target, key.Substring(0, slash).Trim(), key.Substring(slash + 1).Trim(), val, apply, who, report);
                continue;
            }

            if (string.Equals(key, "Scale", StringComparison.OrdinalIgnoreCase))
            {
                List<float> n = Numbers(val);
                if (n.Count != 3) { report.Add(new Msg { Level = 1, Text = who + ": Scale needs 3 numbers." }); continue; }
                if (apply) { Undo.RecordObject(target.transform, "Scale"); target.transform.localScale = new Vector3(n[0], n[1], n[2]); }
                continue;
            }

            Match lm = Regex.Match(key, @"^([\w\.]*?\w+)\s*\[\s*(\d+)\s*\]");
            if (lm.Success)
            {
                string listKey = lm.Groups[1].Value;
                int size = int.Parse(lm.Groups[2].Value, CultureInfo.InvariantCulture) + 1;
                if (!listSizes.TryGetValue(listKey, out int had) || size > had) listSizes[listKey] = size;
            }

            SplitKey(comps, key, out string compName, out string field);

            bool done = false;
            string lastErr = null;
            foreach (Component c in comps)
            {
                if (c == null || c is Transform) continue;
                if (compName != null && !string.Equals(c.GetType().Name, compName, StringComparison.OrdinalIgnoreCase)) continue;
                SerializedObject so = new SerializedObject(c);
                SerializedProperty p = FindProp(so, field);
                if (p == null) continue;
                if (WriteProp(p, val, out string err))
                {
                    if (apply) so.ApplyModifiedProperties();
                    done = true;
                }
                else lastErr = err;
                break;
            }
            if (!done)
                report.Add(new Msg
                {
                    Level = 1,
                    Text = who + ": " + key + "=" + val + " was NOT set. " +
                           (lastErr != null ? "Value " + lastErr + "." : "No field with that name on this prefab (check the prefab list).")
                });
        }

        if (!apply) return;
        foreach (KeyValuePair<string, int> kv in listSizes)
        {
            SplitKey(comps, kv.Key, out string compName, out string field);
            foreach (Component c in comps)
            {
                if (c == null || c is Transform) continue;
                if (compName != null && !string.Equals(c.GetType().Name, compName, StringComparison.OrdinalIgnoreCase)) continue;
                SerializedObject so = new SerializedObject(c);
                SerializedProperty p = FindProp(so, field);
                if (p == null) continue;
                if (p.isArray && p.propertyType != SerializedPropertyType.String && p.arraySize != kv.Value)
                {
                    p.arraySize = kv.Value;
                    so.ApplyModifiedProperties();
                }
                break;
            }
        }
    }

    // "HeatWave.Speed" = component HeatWave, field Speed. But in "SpeedZones[0].FromX" the part before the
    // dot is a list, not a component: when no component has that name, the whole key is the field path.
    private static void SplitKey(Component[] comps, string key, out string compName, out string field)
    {
        compName = null;
        field = key;
        int dot = key.IndexOf('.');
        int bracket = key.IndexOf('[');
        if (dot <= 0 || (bracket >= 0 && bracket < dot)) return;
        string name = key.Substring(0, dot);
        if (comps.Any(c => c != null && string.Equals(c.GetType().Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            compName = name;
            field = key.Substring(dot + 1);
        }
    }

    // ---------- scene helpers ----------

    private static GameObject FindInScene(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        return null;
    }

    private static Transform FindContainer(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        GameObject root = null;
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == parts[0]) { root = r; break; }
        if (root == null) return null;
        Transform t = root.transform;
        for (int i = 1; i < parts.Length; i++)
        {
            t = t.Find(parts[i]);
            if (t == null) return null;
        }
        return t;
    }

    private static Transform GetOrCreateContainer(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        Transform t = FindContainer(scene, parts[0]);
        if (t == null)
        {
            GameObject g = new GameObject(parts[0]);
            SceneManager.MoveGameObjectToScene(g, scene);
            Undo.RegisterCreatedObjectUndo(g, "Create container");
            t = g.transform;
        }
        for (int i = 1; i < parts.Length; i++)
        {
            Transform child = t.Find(parts[i]);
            if (child == null)
            {
                GameObject g = new GameObject(parts[i]);
                Undo.RegisterCreatedObjectUndo(g, "Create group");
                g.transform.SetParent(t, false);
                child = g.transform;
            }
            t = child;
        }
        return t;
    }

    private static Material FindMaterial(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Material " + name))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<Material>(p);
        }
        // The Sketcher calls the Earth materials M_Level_Earth_Green...; in the project they are M_Level_Earth...
        if (name.EndsWith("_Earth_Green", StringComparison.OrdinalIgnoreCase))
            return FindMaterial(name.Substring(0, name.Length - "_Green".Length));
        return null;
    }

    // ---------- CHECK (changes nothing) ----------

    // Single tab: checks the pasted table against the open scene.
    private void Check()
    {
        Scene scene = SceneManager.GetActiveScene();
        TableMeta meta = ReadMeta(_text);
        List<Msg> pre = new List<Msg>();
        ApplyAutoSize(meta, pre);

        CheckResult r = RunCheck(_text, scene, _sizeInUnits, false, true, true);

        if (meta.IgnoredNote != null)
            pre.Add(new Msg { Level = 0, Text = "LevelCore Notes \"" + meta.IgnoredNote + "\" is not a clean file name, so it is not used as the scene name." });
        if (meta.SceneName != null && !string.Equals(meta.SceneName, scene.name, StringComparison.OrdinalIgnoreCase))
            r.Report.Insert(Mathf.Min(1, r.Report.Count), new Msg
            {
                Level = 1,
                Text = "This table is for \"" + meta.SceneName + "\" but the open scene is \"" + scene.name +
                       "\". If that is a mistake, use \"New scene from template...\" (it is named after the table)."
            });
        AddMusicMessage(meta, pre);
        r.Report.InsertRange(Mathf.Min(1, r.Report.Count), pre);

        if (r.Ok)
        {
            List<GameObject> left = FindLeftovers(scene, r.Items, _keepProps);
            if (left.Count > 0)
                r.Report.Insert(Mathf.Min(1, r.Report.Count), new Msg
                {
                    Level = _removeLeftovers ? 1 : 0,
                    Text = "LEFTOVERS: " + left.Count + " object(s) in the scene are no longer in the table" +
                           (_removeLeftovers ? " and WILL BE REMOVED by Build (Update mode is on): " : " and will stay (Update mode is off): ") +
                           ListNames(left, 12)
                });
        }

        _report = r.Report;
        _items = r.Items;
        _toCreate = r.ToCreate; _toReplace = r.ToReplace; _toMove = r.ToMove; _newContainers = r.NewContainers;
        _propsIgnored = r.PropsIgnored;
        _checkedScene = scene.path;
        _checkedHash = _text.GetHashCode();
        _checkOk = r.Ok;
        Repaint();
    }

    private static void UsePrefabZ(Item it, float z, ref int changed)
    {
        if (Mathf.Abs(it.Pos.z - z) > 0.0005f) changed++;
        it.Pos = new Vector3(it.Pos.x, it.Pos.y, z);
    }

    // Reads the table and tests every row against "scene". Writes nothing.
    // referenceOnly = the scene is only a stand-in (LEVEL_TEMPLATE during Batch Check), so the
    // "open scene is in Templates" error is skipped.
    // Non-prop rows: a small Z offset (Sketcher z-fight fix) is fine. Past "Max gameplay Z" the row is clamped to the limit.
    private void CheckGameplayZ(Item it, string who, List<Msg> report)
    {
        float z = it.Pos.z;
        if (Mathf.Abs(z) < 0.001f) return;

        float max = Mathf.Max(0f, _maxGameplayZ);
        string zs = z.ToString("0.###", CultureInfo.InvariantCulture);

        if (Mathf.Abs(z) <= max + 0.0001f)
        {
            report.Add(new Msg { Level = 0, Text = who + ": Z offset " + zs + " (inside ±" + max.ToString("0.##", CultureInfo.InvariantCulture) + ", kept: stops overlapping blocks from flickering)." });
            return;
        }

        float clamped = Mathf.Sign(z) * max;
        it.Pos = new Vector3(it.Pos.x, it.Pos.y, clamped);
        report.Add(new Msg
        {
            Level = 1,
            Text = who + ": Z is " + zs + ", past the gameplay limit ±" + max.ToString("0.##", CultureInfo.InvariantCulture) +
                                              ". It will be placed at Z = " + clamped.ToString("0.###", CultureInfo.InvariantCulture) +
                                              ". Only props may sit far from Z = 0 (raise \"Max gameplay Z\" if you really need more)."
        });
    }

    private CheckResult RunCheck(string text, Scene scene, bool inUnits, bool referenceOnly, bool refreshIndex, bool forWindow)
    {
        CheckResult r = new CheckResult();
        List<Msg> report = r.Report;

        if (!referenceOnly && IsTemplatePath(scene.path))
            report.Add(new Msg { Level = 2, Text = "The open scene is in Templates. Use \"New scene from template...\" first, so the template is never changed." });
        if (!referenceOnly && (!scene.isLoaded || string.IsNullOrEmpty(scene.path)))
            report.Add(new Msg { Level = 1, Text = "The open scene has never been saved. Building works, but save it with a name soon." });

        if (refreshIndex || _index == null) EnsureIndex();
        ReadTable(text, report, r.Items);

        if (r.Items.Count == 0 && !report.Any(m => m.Level == 2))
            report.Add(new Msg { Level = 2, Text = "No rows found. The table needs a header line with at least Prefab and Pos columns." });

        Dictionary<string, GameObject> assets = new Dictionary<string, GameObject>();
        HashSet<string> seenNames = new HashSet<string>();
        HashSet<string> newContainers = new HashSet<string>();
        int diamonds = 0;
        List<Item> switches = new List<Item>();
        List<Item> switchBlocks = new List<Item>();
        Dictionary<string, int> perParent = new Dictionary<string, int>();
        StringBuilder detail = new StringBuilder();
        bool propsLocked = _keepProps;   // Unity owns PROPS: prop rows are left out
        int zIgnored = 0;
        HashSet<string> sizeMessages = new HashSet<string>();   // the same size problem is only reported once per row

        foreach (Item it in r.Items)
        {
            string who = "Line " + it.Line + " " + it.Label;

            if (it.Existing)
            {
                string objName = it.Label;
                GameObject found = FindInScene(scene, objName);
                if (found == null)
                {
                    report.Add(new Msg { Level = 1, Text = "SKIPPED " + who + ": no object called \"" + objName + "\" in " + (referenceOnly ? "LEVEL_TEMPLATE" : "the open scene") + " to move." });
                    it.Skip = true;
                    continue;
                }
                it.Asset = null;
                if (_prefabZ) UsePrefabZ(it, found.transform.position.z, ref zIgnored);
                else CheckGameplayZ(it, who, report);
                KeepBossDesignFields(it, found, who, report);
                ApplySet(found, it.Set, false, who, report);
                r.ToMove++;
                detail.AppendLine("MOVE   " + objName + " -> " + Fmt(it.Pos));
                continue;
            }

            if (!assets.TryGetValue(it.Prefab, out GameObject asset))
            {
                string path = ResolvePrefab(it.Prefab, out string err);
                if (path == null) { report.Add(new Msg { Level = 1, Text = "SKIPPED " + who + ": " + err }); assets[it.Prefab] = null; it.Skip = true; continue; }
                asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                assets[it.Prefab] = asset;
                report.Add(new Msg { Level = 0, Text = "Prefab \"" + it.Prefab + "\" = " + path });
            }
            if (asset == null)
            {
                // same missing prefab as an earlier row (the reason is reported there)
                it.Skip = true;
                report.Add(new Msg { Level = 1, Text = "SKIPPED " + who + ": prefab \"" + it.Prefab + "\" not found (see above)." });
                continue;
            }
            it.Asset = asset;
            it.AssetPath = AssetDatabase.GetAssetPath(asset);

            // Props sit in front of or behind the play plane, so Z = 0 is the odd case for them
            bool isProp = IsPropPath(it.AssetPath);
            if (isProp)
            {
                if (!it.ParentGiven) it.Parent = PropsParent;
                if (propsLocked)
                {
                    it.Skip = true;
                    r.PropsIgnored++;
                    continue;
                }
                if (Mathf.Abs(it.Pos.z) < 0.001f)
                    report.Add(new Msg { Level = 1, Text = who + ": " + it.Prefab + " is a prop at Z = 0 (the play plane). Give it the Z of its band (FG -4..-10, Mid +6..+20, Far +20..+48)." });
            }
            else if (_prefabZ)
                UsePrefabZ(it, asset.transform.localPosition.z, ref zIgnored);
            else
                CheckGameplayZ(it, who, report);

            string parentKey = it.Parent + "/" + it.Label;
            if (!seenNames.Add(parentKey))
            {
                // two rows with the same name: this one gets " (2)", " (3)"... instead of replacing the first one
                string baseLabel = it.Label;
                int n = 2;
                while (!seenNames.Add(it.Parent + "/" + baseLabel + " (" + n + ")")) n++;
                it.Label = baseLabel + " (" + n + ")";
                report.Add(new Msg { Level = 1, Text = "FIXED " + who + ": another row has the same name in " + it.Parent + ", so this one is called \"" + it.Label + "\"." });
            }

            Transform existingParent = FindContainer(scene, it.Parent);
            if (existingParent == null) newContainers.Add(it.Parent.Split('/')[0]);
            if (existingParent != null && FindBuilt(existingParent, it.Label) != null) r.ToReplace++;
            r.ToCreate++;
            perParent[it.Parent] = perParent.TryGetValue(it.Parent, out int cnt) ? cnt + 1 : 1;

            NeonBlock assetBlock = asset.GetComponent<NeonBlock>();

            if (it.HasSize)
            {
                if (assetBlock == null)
                {
                    // not a NeonBlock: Size means nothing here, so it is only a warning (never an error)
                    report.Add(new Msg { Level = 1, Text = who + ": Size given, but " + it.Prefab + " is not a NeonBlock. Size ignored." });
                }
                else
                {
                    // the same row repeated by Count / several positions is only reported once
                    List<Msg> sizeReport = new List<Msg>();
                    ResolveSize(it, assetBlock, who, sizeReport, inUnits);
                    foreach (Msg sm in sizeReport)
                    {
                        string key = it.Line + "|" + sm.Level + "|" + Regex.Replace(sm.Text, @"^Line \d+ .*?: ", "");
                        if (sizeMessages.Add(key)) report.Add(sm);
                    }
                }
            }

            if (it.Material.Length > 0)
            {
                // NeonBlock -> its visual. Shapes (Slope_45...) -> the renderers of their NeonShapeMesh. Anything else: ignored.
                if (assetBlock == null && asset.GetComponentInChildren<NeonShapeMesh>(true) == null)
                {
                    report.Add(new Msg { Level = 1, Text = who + ": Material only works on NeonBlock and shape (NeonShapeMesh) prefabs. Ignored." });
                    it.Material = "";
                }
                else if (FindMaterial(it.Material) == null)
                {
                    report.Add(new Msg { Level = 1, Text = "FIXED " + who + ": material \"" + it.Material + "\" not found, so the prefab keeps its own material." });
                    it.Material = "";
                }
            }

            ApplySet(asset, it.Set, false, who, report);

            string pn = Path.GetFileNameWithoutExtension(it.AssetPath).ToLowerInvariant();
            if (pn.StartsWith("atom", StringComparison.Ordinal))
            {
                Match m = Regex.Match(it.Set ?? "", @"NoteNumber\s*=\s*(\d+)", RegexOptions.IgnoreCase);
                int note = m.Success ? int.Parse(m.Groups[1].Value) : 0;
                if (note < 1 || note > 30) report.Add(new Msg { Level = 1, Text = who + ": Atom needs NoteNumber=1..30 (unique in the whole game)." });
                else if (r.NoteNumbers.Contains(note)) report.Add(new Msg { Level = 1, Text = who + ": NoteNumber " + note + " is used twice in this table (each number should be unique in the whole game)." });
                else r.NoteNumbers.Add(note);
            }
            if (asset.GetComponentInChildren<Diamond>(true) != null) diamonds++;
            if (asset.GetComponent<PowerSwitch>() != null) switches.Add(it);
            if (asset.GetComponent<SwitchBlock>() != null) switchBlocks.Add(it);
        }

        CheckSwitches(switches, switchBlocks, report);

        r.NewContainers = newContainers.Count;
        if (diamonds != 3)
            report.Add(new Msg
            {
                Level = 1,
                Text = "This level has " + diamonds + " diamond" + (diamonds == 1 ? "" : "s") + ". Every level should have exactly 3 " +
                       "(no Id needed: the builder numbers them 0, 1, 2 itself)."
            });
        int skipped = report.Count(m => m.Text.StartsWith("SKIPPED", StringComparison.Ordinal));
        int fixedRows = report.Count(m => m.Text.StartsWith("FIXED", StringComparison.Ordinal));

        bool errors = report.Any(m => m.Level == 2);
        report.Insert(0, new Msg
        {
            Level = 0,
            Text = "TABLE RESULT: " + r.ToCreate + " prefabs to place (" + r.ToReplace + " replace objects of the same name), " +
                   r.ToMove + " existing objects to move, " + r.NewContainers + " new containers (" + string.Join(", ", newContainers) + ")." +
                   "\nDiamonds: " + diamonds + (diamonds == 3 ? " (ok)" : " (should be 3)") +
                   (skipped + fixedRows > 0 ? "\nRows skipped: " + skipped + "   Rows fixed automatically: " + fixedRows + "   (yellow messages below)" : "") +
                   "\nSize column read as: " + (inUnits ? "WORLD UNITS" : "BOXES (whole numbers)") + "." +
                   (propsLocked ? "\nPROPS kept as it is in Unity (\"Keep PROPS untouched\" is on). Prop rows ignored: " + r.PropsIgnored + "." : "") +
                   (zIgnored > 0 ? "\nZ taken from the prefab instead of the table on " + zIgnored + " rows (\"Prefab decides Z\" is on)." : "") +
                   "\nPer parent: " + string.Join(", ", perParent.Select(kv => kv.Key + " " + kv.Value)) +
                   (forWindow ? "\nNothing has been changed yet. Cross-level checks (Atom numbers used in other levels) run in the Batch tab." : "")
        });
        if (errors && forWindow) report.Insert(1, new Msg { Level = 2, Text = "Build is locked by the red error(s) below. Yellow messages never block the build." });
        if (detail.Length > 0 && forWindow) report.Add(new Msg { Level = 0, Text = detail.ToString() });

        r.Ok = !errors && (r.ToCreate + r.ToMove) > 0;
        return r;
    }

    // A switch and its blocks are linked by their Group: warn when one side is missing
    private static void CheckSwitches(List<Item> switches, List<Item> blocks, List<Msg> report)
    {
        foreach (Item it in switches)
            if (!blocks.Any(b => PowerSwitch.SameGroup(GroupOf(b), GroupOf(it))))
                report.Add(new Msg { Level = 1, Text = "Line " + it.Line + " " + it.Label + ": no SwitchBlock in this table has Group=" + GroupOf(it) + ", so this switch does nothing." });

        foreach (Item it in blocks)
            if (!switches.Any(s => PowerSwitch.SameGroup(GroupOf(s), GroupOf(it))))
                report.Add(new Msg { Level = 1, Text = "Line " + it.Line + " " + it.Label + ": no PowerSwitch in this table has Group=" + GroupOf(it) + ", so this block never changes." });
    }

    // The Group written in Set, or the one of the prefab
    private static string GroupOf(Item it)
    {
        Match m = Regex.Match(it.Set ?? "", @"(?:^|;)\s*(?:\w+\.)?Group\s*=\s*([^;]*)", RegexOptions.IgnoreCase);
        if (m.Success) return m.Groups[1].Value.Trim().Trim('"');

        PowerSwitch powerSwitch = it.Asset.GetComponent<PowerSwitch>();
        if (powerSwitch != null) return powerSwitch.Group;
        return it.Asset.GetComponent<SwitchBlock>().Group;
    }

    private static string Fmt(Vector3 v)
    {
        return "(" + v.x.ToString("0.##", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.##", CultureInfo.InvariantCulture) + ", " +
               v.z.ToString("0.##", CultureInfo.InvariantCulture) + ")";
    }


    // ---------- BUILD ----------

    private void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        List<GameObject> leftovers = _removeLeftovers ? FindLeftovers(scene, _items, _keepProps) : new List<GameObject>();
        if (!EditorUtility.DisplayDialog("Build into \"" + scene.name + "\"?",
                "This will:\n\n- place " + _toCreate + " prefabs (" + _toReplace + " replace objects with the same name)\n- move " + _toMove +
                " existing objects\n- create " + _newContainers + " empty containers if missing" +
                (leftovers.Count > 0 ? "\n- REMOVE " + leftovers.Count + " leftovers (no longer in the table): " + ListNames(leftovers, 8) : "") +
                (_propsIgnored > 0 ? "\n- keep PROPS as it is (" + _propsIgnored + " prop rows of the table are ignored)" : "") +
                (_linkSpawn ? "\n- link the respawn spawn point if it is empty" : "") +
                (_movePlayer ? "\n- move the Player to StartPortal/SpawnPoint" : "") +
                MusicDialogLine(ReadMeta(_text)) +
                "\n\nIt does NOT save. One Ctrl+Z undoes the whole build.",
                "Build", "Cancel"))
            return;

        List<Msg> log = new List<Msg>();
        BuildItemsAsOneUndo(scene, _items, log, true, out int placed, out int moved, ReadMeta(_text).Music, leftovers);

        _report = log;
        _report.Insert(0, new Msg
        {
            Level = 0,
            Text = "BUILT: " + placed + " prefabs placed, " + moved + " objects moved" +
                   (leftovers.Count > 0 ? ", " + leftovers.Count + " leftovers removed" : "") + ". The scene is NOT saved. " +
                   "Look at it, run Elemento > Validate Current Level, then save with Ctrl+S."
        });
        _checkOk = false;
        Repaint();
    }

    // Places the checked items into "scene" as ONE undo step (one Ctrl+Z removes the whole build). Does not save.
    private void BuildItemsAsOneUndo(Scene scene, List<Item> items, List<Msg> log, bool showProgress, out int placed, out int moved,
                                     string music = null, List<GameObject> removeFirst = null)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build level from table");

        // Update mode: leftovers go first, in the same undo step as the build
        if (removeFirst != null)
            foreach (GameObject g in removeFirst)
                if (g != null) Undo.DestroyObjectImmediate(g);

        placed = 0;
        moved = 0;
        int diamondId = 0;      // every level has 3 diamonds: they get Id 0, 1, 2 in table order

        try
        {
            for (int i = 0; i < items.Count; i++)
            {
                Item it = items[i];
                if (showProgress && i % 10 == 0)
                    EditorUtility.DisplayProgressBar("Building level", it.Label, (float)i / items.Count);

                string who = "Line " + it.Line + " " + it.Label;
                if (it.Skip || (!it.Existing && it.Asset == null)) continue;   // reported by Check

                if (it.Existing)
                {
                    GameObject found = FindInScene(scene, it.Label);
                    if (found == null) { log.Add(new Msg { Level = 1, Text = who + ": object not found, skipped." }); continue; }
                    Undo.RecordObject(found.transform, "Move");
                    found.transform.position = it.Pos;
                    if (it.Rot != Vector3.zero) found.transform.rotation = Quaternion.Euler(it.Rot);
                    ApplySet(found, it.Set, true, who, log);
                    ClearUnusedSpeedZones(found, it.Set);
                    RebuildShapes(found);
                    moved++;
                    continue;
                }

                Transform parent = GetOrCreateContainer(scene, it.Parent);
                Transform old;
                while ((old = FindBuilt(parent, it.Label)) != null) Undo.DestroyObjectImmediate(old.gameObject);

                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(it.Asset, scene);
                Undo.RegisterCreatedObjectUndo(go, "Place " + it.Label);
                go.transform.SetParent(parent, true);
                go.name = it.Label;
                go.transform.SetPositionAndRotation(it.Pos, Quaternion.Euler(it.Rot));

                NeonBlock nb = go.GetComponent<NeonBlock>();
                if (nb != null)
                {
                    if (it.CellOverride > 0f) nb.CellSize = it.CellOverride;

                    if (it.HasSize)
                    {
                        Vector3Int s = nb.Size;
                        if (it.Cells.x >= 0f) s.x = Mathf.RoundToInt(it.Cells.x);
                        if (it.Cells.y >= 0f) s.y = Mathf.RoundToInt(it.Cells.y);
                        if (it.Cells.z >= 0f) s.z = Mathf.RoundToInt(it.Cells.z);
                        nb.Size = s;
                    }
                    if (it.Material.Length > 0)
                    {
                        Material mat = FindMaterial(it.Material);
                        Renderer rend = nb.Visual != null ? nb.Visual.GetComponent<Renderer>() : null;
                        if (mat != null && rend != null) rend.sharedMaterial = mat;
                        else log.Add(new Msg { Level = 1, Text = who + ": material not applied (no visual renderer found)." });
                    }
                    nb.Apply();
                    EditorUtility.SetDirty(nb);
                }

                // shapes (Slope_45...): the table material goes on every renderer that carries a NeonShapeMesh
                if (nb == null && it.Material.Length > 0)
                {
                    Material mat = FindMaterial(it.Material);
                    int painted = 0;
                    if (mat != null)
                        foreach (NeonShapeMesh shape in go.GetComponentsInChildren<NeonShapeMesh>(true))
                        {
                            Renderer rend = shape.GetComponent<Renderer>();
                            if (rend == null) continue;
                            Undo.RecordObject(rend, "Material");
                            rend.sharedMaterial = mat;
                            painted++;
                        }
                    if (painted == 0) log.Add(new Msg { Level = 1, Text = who + ": material not applied (no shape renderer found)." });
                }

                ApplySet(go, it.Set, true, who, log);
                RebuildShapes(go);

                Diamond diamond = go.GetComponentInChildren<Diamond>(true);
                if (diamond != null)
                {
                    diamond.Id = diamondId++;
                    EditorUtility.SetDirty(diamond);
                }
                placed++;
            }

            FinishTouches(scene, log);
            SetSceneMusic(scene, music, log);
        }
        finally
        {
            if (showProgress) EditorUtility.ClearProgressBar();
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // ---------- UPDATE MODE / CLEAR LEVEL ----------

    // A container the builder can own: a root object with only a Transform that is not a prefab instance
    // (Environment, PROPS...). Template objects (LevelCore, StartPortal, End_Portal, LevelFrame...) are prefabs,
    // so they never pass this test and are never cleared.
    private static bool IsPlainContainer(GameObject g)
    {
        if (g == null) return false;
        if (PrefabUtility.IsPartOfPrefabInstance(g)) return false;
        return g.GetComponents<Component>().Length == 1;   // Transform only
    }

    // True when the PROPS root holds something else than empty groups.
    private static bool SceneHasProps(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == PropsParent && HasContent(root)) return true;
        return false;
    }

    private static bool HasContent(GameObject g)
    {
        if (!IsPlainContainer(g)) return true;
        foreach (Transform c in g.transform)
            if (HasContent(c.gameObject)) return true;
        return false;
    }

    // An instance of a prefab from Assets/Prefabs/Props/
    private static bool IsPropInstance(GameObject g)
    {
        return PrefabUtility.IsPartOfPrefabInstance(g) && IsPropPath(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g));
    }

    // Root names the builder may own for this table: Environment, PROPS (unless it is kept), and the first part of every Parent.
    private static HashSet<string> ContainerRoots(List<Item> items, bool keepProps)
    {
        HashSet<string> roots = new HashSet<string> { DefaultParent, PropsParent };
        if (items != null)
            foreach (Item it in items)
                if (!it.Existing && !string.IsNullOrEmpty(it.Parent)) roots.Add(it.Parent.Split('/')[0]);
        roots.RemoveWhere(IsProtectedRoot);   // BossSystems is never the builder's
        if (keepProps) roots.Remove(PropsParent);
        return roots;
    }

    // "1.37 Ground_20x1_37" (name written by older builds) -> "Ground_20x1_37"
    private static string WithoutStep(string name)
    {
        return Regex.Replace(name ?? "", @"^\d+(?:\.\w+)*\s+(?=\S)", "");
    }

    // The object of a table row in this container: exact name first, then the old name with the step in front.
    private static Transform FindBuilt(Transform parent, string label)
    {
        Transform old = null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform c = parent.GetChild(i);
            if (c.name == label) return c;
            if (old == null && WithoutStep(c.name) == label) old = c;
        }
        return old;
    }

    // Objects inside the builder's containers that the table does not mention anymore.
    // Plain empty groups (A/B sub-groups) are walked into, never removed themselves.
    // Rows that were SKIPPED still protect their old object, and @existing names are always kept.
    // keepProps: PROPS is not searched, and prop prefabs placed by hand in other containers are not leftovers.
    private static List<GameObject> FindLeftovers(Scene scene, List<Item> items, bool keepProps)
    {
        List<GameObject> result = new List<GameObject>();
        HashSet<string> expected = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> keepNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (Item it in items)
        {
            if (it.Existing) keepNames.Add(it.Label);
            else expected.Add(it.Parent + "/" + it.Label);
        }

        HashSet<string> roots = ContainerRoots(items, keepProps);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (!roots.Contains(root.name) || !IsPlainContainer(root)) continue;
            CollectLeftovers(root.transform, root.name, expected, keepNames, result);
        }
        if (keepProps) result.RemoveAll(IsPropInstance);
        return result;
    }

    private static void CollectLeftovers(Transform parent, string path, HashSet<string> expected, HashSet<string> keepNames, List<GameObject> result)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform c = parent.GetChild(i);
            string p = path + "/" + c.name;
            if (expected.Contains(p) || expected.Contains(path + "/" + WithoutStep(c.name)) || keepNames.Contains(c.name)) continue;
            if (IsPlainContainer(c.gameObject)) { CollectLeftovers(c, p, expected, keepNames, result); continue; }
            result.Add(c.gameObject);
        }
    }

    private static string ListNames(List<GameObject> list, int max)
    {
        string s = string.Join(", ", list.Take(max).Select(g => g.name));
        return list.Count > max ? s + " ... (+" + (list.Count - max) + " more)" : s;
    }

    // Deletes the builder's containers and everything in them. Asks first, one Ctrl+Z, does not save.
    private void ClearLevel()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (IsTemplatePath(scene.path))
        {
            EditorUtility.DisplayDialog("Clear level", "The open scene is in Templates. Clear level never touches the template.", "OK");
            return;
        }

        // the table (if any) adds its own Parent names; reading it changes nothing
        List<Item> items = new List<Item>();
        if (!string.IsNullOrWhiteSpace(_text)) ReadTable(_text, new List<Msg>(), items);
        HashSet<string> names = ContainerRoots(items, _keepProps);

        List<GameObject> toDelete = new List<GameObject>();
        List<string> kept = new List<string>();
        int objects = 0, propsInside = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (names.Contains(root.name) && IsPlainContainer(root))
            {
                toDelete.Add(root);
                Transform[] all = root.GetComponentsInChildren<Transform>(true);
                objects += all.Length - 1;
                propsInside += all.Count(t => PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject) && IsPropInstance(t.gameObject));
            }
            else kept.Add(root.name);
        }

        if (toDelete.Count == 0)
        {
            EditorUtility.DisplayDialog("Clear level", "Nothing to clear: no " + string.Join(" / ", names) +
                                        " container in \"" + scene.name + "\".", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Clear \"" + scene.name + "\"?",
                "This will DELETE these containers and the " + objects + " objects inside them:\n  " + ListNames(toDelete, 10) +
                (propsInside > 0 ? "\n\nWARNING: " + propsInside + " decoration props are inside these containers and will be deleted too." : "") +
                "\n\nKept (template and other objects):\n  " + (kept.Count > 0 ? string.Join(", ", kept.Take(12)) + (kept.Count > 12 ? " ..." : "") : "(none)") +
                "\n\nObjects moved by @existing rows (StartPortal, End_Portal...) stay where they are; the next Build moves them again." +
                "\n\nIt does NOT save. One Ctrl+Z brings everything back.",
                "Clear", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Clear level");
        foreach (GameObject g in toDelete) Undo.DestroyObjectImmediate(g);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);

        _checkOk = false;   // counts changed: Check again before building
        _report = new List<Msg>
        {
            new Msg
            {
                Level = 0,
                Text = "CLEARED: " + toDelete.Count + " containers, " + objects + " objects. The scene is NOT saved (Ctrl+Z brings it back). " +
                       "Press Check, then Build to place the table again."
            }
        };
        Repaint();
    }

    // NeonShapeMesh (Slope_45 WedgeSize, Spike Radius/Height, Saw blade Radius) only rebuilds one editor step after
    // a value changes. Rebuild now, so the Scene view and the saved colliders match the table right away
    // (same idea as nb.Apply() for NeonBlock). Scale stays (1, 1, 1).
    private static void RebuildShapes(GameObject root)
    {
        foreach (NeonShapeMesh shape in root.GetComponentsInChildren<NeonShapeMesh>(true))
        {
            shape.Build();
            EditorUtility.SetDirty(shape);
        }
    }

    // Checks "text" against the OPEN scene and builds it if there are no errors. Does not save.
    // Used by the Batch tab after the scene was made from the template.
    private bool CheckAndBuildIntoActiveScene(string text, List<Msg> log, out int placed)
    {
        placed = 0;
        Scene scene = SceneManager.GetActiveScene();
        TableMeta meta = ReadMeta(text);
        bool inUnits = EffectiveUnits(meta);
        CheckResult r = RunCheck(text, scene, inUnits, false, false, false);
        log.AddRange(r.Report.Where(m => m.Level > 0));
        if (!r.Ok)
        {
            if (!r.Report.Any(m => m.Level == 2)) log.Add(new Msg { Level = 2, Text = "Nothing to build in this table." });
            return false;
        }
        BuildItemsAsOneUndo(scene, r.Items, log, false, out placed, out int _, meta.Music);
        return true;
    }

    // ---------- scenes from the template ----------

    // Makes "target" a fresh copy of LEVEL_TEMPLATE and opens it.
    // - target missing: copies the template (new file).
    // - target exists and overwrite: copies the old file to SceneBackups/ (once per entry), then replaces the file
    //   content and keeps its .meta, so Build Settings and Hub links still point at it.
    // The template itself is only read.
    private bool PrepareScene(string target, string template, bool overwrite, BatchEntry entry, out bool created, out string err)
    {
        if (string.IsNullOrEmpty(template)) template = TemplatePath;
        created = false;
        err = null;
        target = target.Replace('\\', '/');

        if (IsTemplatePath(target)) { err = "The target is inside Templates. Pick another folder."; return false; }
        if (!target.StartsWith("Assets/", StringComparison.Ordinal)) { err = "The scene must be inside Assets/: " + target; return false; }
        if (!File.Exists(template)) { err = template + " does not exist."; return false; }

        string oldScene = null;   // backup of the scene being replaced: its PROPS is moved into the new copy
        if (File.Exists(target))
        {
            if (!overwrite) { err = target + " already exists (choose Overwrite to replace it)."; return false; }

            // the file must not be open while it is replaced
            if (string.Equals(SceneManager.GetActiveScene().path, target, StringComparison.OrdinalIgnoreCase))
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            bool needBackup = entry == null || (!entry.CreatedByQueue && string.IsNullOrEmpty(entry.BackupPath));
            if (needBackup)
            {
                string backup = BackupScene(target);
                if (entry != null) entry.BackupPath = backup;
                oldScene = backup;
            }
            else if (entry != null) oldScene = entry.BackupPath;   // queue retry: the first backup still has the props
            File.Copy(ProjectRoot() + "/" + template, ProjectRoot() + "/" + target, true);
            AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceUpdate);
        }
        else
        {
            string dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
                AssetDatabase.Refresh();
            }
            if (!AssetDatabase.CopyAsset(template, target)) { err = "Could not copy " + Path.GetFileName(template) + " to " + target; return false; }
            created = true;
        }

        Scene fresh = EditorSceneManager.OpenScene(target, OpenSceneMode.Single);
        if (_keepProps && !string.IsNullOrEmpty(oldScene) && !CarryPropsOver(oldScene, fresh, out string carryErr))
        {
            RestoreBackup(target, oldScene);
            EditorSceneManager.OpenScene(target, OpenSceneMode.Single);
            err = "PROPS could not be moved to the new copy, so the old scene was put back. " + carryErr;
            return false;
        }
        return true;
    }

    // Moves the PROPS root of a backed-up scene into "fresh" (a new copy of the template, already open).
    // The backup is outside Assets, so a temporary copy is opened next to "fresh", then deleted. The backup is only read.
    private static bool CarryPropsOver(string backup, Scene fresh, out string err)
    {
        err = null;
        if (!File.Exists(backup)) { err = "Backup not found: " + backup; return false; }
        Scene old = default;
        try
        {
            File.Copy(backup, ProjectRoot() + "/" + CarryScenePath, true);
            AssetDatabase.ImportAsset(CarryScenePath, ImportAssetOptions.ForceUpdate);
            old = EditorSceneManager.OpenScene(CarryScenePath, OpenSceneMode.Additive);

            if (SceneHasProps(old))
            {
                // the template's own PROPS (if it ever gets one) gives way to the hand-made one
                foreach (GameObject root in fresh.GetRootGameObjects())
                    if (root.name == PropsParent) DestroyImmediate(root);
                foreach (GameObject root in old.GetRootGameObjects())
                    if (root.name == PropsParent) SceneManager.MoveGameObjectToScene(root, fresh);
                EditorSceneManager.MarkSceneDirty(fresh);
            }
            return true;
        }
        catch (Exception ex)
        {
            err = ex.Message;
            return false;
        }
        finally
        {
            if (old.IsValid() && old.isLoaded) EditorSceneManager.CloseScene(old, true);
            AssetDatabase.DeleteAsset(CarryScenePath);
            SceneManager.SetActiveScene(fresh);
        }
    }

    // Copies a scene file to <project>/SceneBackups/Name_yyyyMMdd-HHmmss.unity (outside Assets, so Unity ignores it).
    private static string BackupScene(string target)
    {
        string dir = ProjectRoot() + "/" + BackupFolderName;
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        string backup = dir + "/" + Path.GetFileNameWithoutExtension(target) + "_" +
                        DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".unity";
        File.Copy(ProjectRoot() + "/" + target, backup, true);
        return backup;
    }

    private static void RestoreBackup(string target, string backup)
    {
        if (string.IsNullOrEmpty(backup) || !File.Exists(backup)) return;
        File.Copy(backup, ProjectRoot() + "/" + target, true);
        AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceUpdate);
    }

    private static void AddToBuildSettings(string path)
    {
        List<EditorBuildSettingsScene> list = EditorBuildSettings.scenes.ToList();
        if (list.Any(s => string.Equals(s.path, path, StringComparison.OrdinalIgnoreCase))) return;
        list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    // ---------- BATCH tab ----------

    private void DrawBatchTab()
    {
        EditorGUILayout.HelpBox(
            "1) Put one table per level (.md or .txt) in the inbox. The scene name comes from LevelCore Notes (or the file name).\n" +
            "2) Batch Check reads them all and changes nothing.\n" +
            "3) Guided Queue (look at each level) or Build & Save All Valid (one confirmation, then everything is saved).",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            _inbox = EditorGUILayout.TextField("Inbox folder", _inbox);
            if (EditorGUI.EndChangeCheck()) { EditorPrefs.SetString(InboxKey, _inbox); _batchChecked = false; }
            if (GUILayout.Button("Pick", GUILayout.Width(44f)))
            {
                string full = EditorUtility.OpenFolderPanel("Inbox folder (tables)", InboxFull(), "");
                if (!string.IsNullOrEmpty(full))
                {
                    _inbox = ToProjectRelative(full) ?? full.Replace('\\', '/');
                    EditorPrefs.SetString(InboxKey, _inbox);
                    _batchChecked = false;
                    GUI.FocusControl(null);
                }
            }
            if (GUILayout.Button("Show", GUILayout.Width(48f)))
            {
                if (!Directory.Exists(InboxFull())) Directory.CreateDirectory(InboxFull());
                EditorUtility.RevealInFinder(InboxFull());
            }
        }

        EditorGUI.BeginChangeCheck();
        _addToBuildSettings = EditorGUILayout.ToggleLeft("Add saved scenes to Build Settings (Save & Next, Build & Save All)", _addToBuildSettings);
        _linkSpawn = EditorGUILayout.ToggleLeft("Link RespawnManager spawn point if empty", _linkSpawn);
        _movePlayer = EditorGUILayout.ToggleLeft("Move Player to StartPortal/SpawnPoint", _movePlayer);
        if (EditorGUI.EndChangeCheck()) EditorPrefs.SetBool(BuildSettingsKey, _addToBuildSettings);
        DrawKeepPropsToggle();
        DrawPrefabZToggle();

        using (new EditorGUI.DisabledScope(_queueState != 0))
        {
            if (GUILayout.Button("1. Batch Check (changes nothing)", GUILayout.Height(28f))) Defer(BatchCheck);
        }

        if (_batchChecked && _batch.Count > 0)
        {
            int valid = _batch.Count(e => e.Valid);
            int exists = _batch.Count(e => e.Valid && e.Exists);
            EditorGUILayout.LabelField(_batch.Count + " tables: " + valid + " ready, " + (_batch.Count - valid) + " with errors, " +
                                       exists + " ready ones already have a scene.", EditorStyles.boldLabel);

            _batchScroll = EditorGUILayout.BeginScrollView(_batchScroll, GUILayout.Height(200f));
            foreach (BatchEntry e in _batch)
            {
                string icon = !e.Valid ? "[X]" : (e.Warnings.Count > 0 ? "[!]" : "[OK]");
                string status = string.IsNullOrEmpty(e.Status) ? "" : "   [" + e.Status + "]";
                string head = icon + "  " + e.FileName + "  ->  " + (e.TargetPath ?? "(no scene name)") +
                              (e.Exists ? "  (EXISTS)" : "  (NEW)") + status;
                e.Open = EditorGUILayout.Foldout(e.Open, head, true);
                if (!e.Open) continue;
                EditorGUI.indentLevel++;
                EditorGUILayout.LabelField(e.Summary, EditorStyles.wordWrappedMiniLabel);
                foreach (string s in e.Errors.Take(20)) EditorGUILayout.HelpBox(s, MessageType.Error);
                foreach (string s in e.Warnings.Take(20)) EditorGUILayout.HelpBox(s, MessageType.Warning);
                if (e.Errors.Count + e.Warnings.Count > 40) EditorGUILayout.LabelField("(more messages not shown)");
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(16f);
                    if (GUILayout.Button("Open table in Single tab", GUILayout.Width(170f)))
                    {
                        _text = File.Exists(e.File) ? File.ReadAllText(e.File) : "";
                        _checkOk = false;
                        _tab = 0;
                        GUI.FocusControl(null);
                    }
                }
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.EndScrollView();

            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(valid == 0 || _queueState != 0))
            {
                if (GUILayout.Button("2a. Start Guided Queue", GUILayout.Height(28f))) Defer(StartQueue);
                if (GUILayout.Button("2b. Build & Save All Valid", GUILayout.Height(28f))) Defer(BuildAllValid);
            }
        }
        else if (_batchChecked)
        {
            EditorGUILayout.HelpBox("No .md or .txt tables in " + InboxFull(), MessageType.Warning);
        }

        DrawReport();
    }

    private void BatchCheck()
    {
        _batch = new List<BatchEntry>();
        _batchChecked = false;
        _report = new List<Msg>();

        string dir = InboxFull();
        if (!Directory.Exists(dir))
        {
            _report.Add(new Msg { Level = 2, Text = "Inbox folder not found: " + dir + ". Use Pick, or Show to create it." });
            _batchChecked = true;
            return;
        }
        List<string> files = Directory.GetFiles(dir)
            .Where(f => f.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToList();
        if (files.Count == 0) { _batchChecked = true; return; }
        if (!File.Exists(TemplatePath))
        {
            _report.Add(new Msg { Level = 2, Text = TemplatePath + " does not exist." });
            _batchChecked = true;
            return;
        }

        EnsureIndex();

        // Each table's template (LEVEL_TEMPLATE, or LEVEL_TEMPLATE_BOSS...) is opened next to the current scene
        // ONLY to look up @existing objects, then closed unsaved.
        Dictionary<string, Scene> templates = new Dictionary<string, Scene>(StringComparer.OrdinalIgnoreCase);
        List<Scene> openedTemplates = new List<Scene>();
        Func<string, Scene> templateScene = path =>
        {
            if (templates.TryGetValue(path, out Scene found)) return found;
            Scene sc = default(Scene);
            for (int k = 0; k < SceneManager.sceneCount; k++)
            {
                Scene s = SceneManager.GetSceneAt(k);
                if (string.Equals(s.path, path, StringComparison.OrdinalIgnoreCase)) sc = s;
            }
            if (!sc.IsValid())
            {
                sc = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                openedTemplates.Add(sc);
            }
            templates[path] = sc;
            return sc;
        };

        try
        {

            for (int i = 0; i < files.Count; i++)
            {
                string file = files[i].Replace('\\', '/');
                EditorUtility.DisplayProgressBar("Batch Check (changes nothing)", Path.GetFileName(file), (float)i / files.Count);

                BatchEntry e = new BatchEntry { File = file, FileName = Path.GetFileName(file) };
                _batch.Add(e);

                string text = File.ReadAllText(file);
                TableMeta meta = ReadMeta(text);
                e.FromSketcher = meta.FromSketcher;
                e.InUnits = EffectiveUnits(meta);

                string scene = meta.SceneName;
                if (scene == null)
                {
                    string fn = Path.GetFileNameWithoutExtension(file);
                    if (ValidSceneName(fn))
                    {
                        scene = fn;
                        e.Warnings.Add("No scene name in the table (LevelCore Notes). The file name \"" + fn + "\" is used.");
                    }
                    else e.Errors.Add("No scene name: LevelCore Notes is empty or not a clean name, and the file name has spaces or symbols.");
                }
                if (meta.IgnoredNote != null) e.Warnings.Add("LevelCore Notes \"" + meta.IgnoredNote + "\" is not a clean file name, so it is ignored.");
                if (meta.Music != null && FindTrack(meta.Music, out string musicProblem) == null) e.Warnings.Add(musicProblem);

                if (scene != null)
                {
                    e.Scene = scene;
                    e.TargetPath = (meta.Folder ?? FolderFor(scene)) + "/" + scene + ".unity";
                    if (IsTemplatePath(e.TargetPath)) e.Errors.Add("The target scene is inside Templates. Change the world folder.");
                    else if (!e.TargetPath.StartsWith("Assets/", StringComparison.Ordinal)) e.Errors.Add("The target folder must be inside Assets/: " + e.TargetPath);
                    e.Exists = File.Exists(e.TargetPath);
                }

                e.Template = TemplateFor(meta, scene, out string tplWhy);
                if (!File.Exists(e.Template))
                {
                    e.Errors.Add("Template " + e.Template + " does not exist (" + tplWhy + "). Duplicate LEVEL_TEMPLATE.unity and rename it.");
                    continue;
                }
                if (tplWhy != "default") e.Warnings.Add("Uses " + Path.GetFileNameWithoutExtension(e.Template) + " (" + tplWhy + ").");

                CheckResult r = RunCheck(text, templateScene(e.Template), e.InUnits, true, false, false);
                foreach (Msg m in r.Report)
                {
                    if (m.Level == 2) e.Errors.Add(m.Text);
                    else if (m.Level == 1) e.Warnings.Add(m.Text);
                }
                if (!r.Ok && r.Items.Count > 0 && !r.Report.Any(m => m.Level == 2)) e.Errors.Add("Nothing to build in this table.");
                e.Notes = r.NoteNumbers;
                e.Summary = r.ToCreate + " prefabs, " + r.ToMove + " moves · Size " + (e.InUnits ? "UNITS" : "BOXES") +
                            (e.FromSketcher ? " (sketcher table)" : "") + " · " + e.Notes.Count + " atoms";
            }
        }
        finally
        {
            foreach (Scene sc in openedTemplates)
                if (sc.IsValid()) EditorSceneManager.CloseScene(sc, true);
            EditorUtility.ClearProgressBar();
        }

        // ----- cross-level checks -----
        foreach (var g in _batch.Where(e => e.TargetPath != null).GroupBy(e => e.TargetPath.ToLowerInvariant()).Where(g => g.Count() > 1))
            foreach (BatchEntry e in g)
                e.Errors.Add("Same scene as " + string.Join(", ", g.Where(o => o != e).Select(o => o.FileName)) + ". Give each table its own scene name.");

        Dictionary<int, List<BatchEntry>> byNote = new Dictionary<int, List<BatchEntry>>();
        foreach (BatchEntry e in _batch)
            foreach (int n in e.Notes)
            {
                if (!byNote.TryGetValue(n, out List<BatchEntry> l)) { l = new List<BatchEntry>(); byNote[n] = l; }
                l.Add(e);
            }
        foreach (var kv in byNote.Where(kv => kv.Value.Count > 1))
            foreach (BatchEntry e in kv.Value)
                e.Warnings.Add("Atom NoteNumber " + kv.Key + " is also used in " + string.Join(", ", kv.Value.Where(o => o != e).Select(o => o.FileName)) +
                             " (each number must be unique in the whole game).");

        // Atom numbers already saved in other level scenes (warning only: old test scenes may hold atoms too)
        HashSet<string> targets = new HashSet<string>(_batch.Where(e => e.TargetPath != null).Select(e => e.TargetPath.ToLowerInvariant()));
        Dictionary<int, List<string>> saved = ScanSavedNoteNumbers(targets);
        foreach (BatchEntry e in _batch)
            foreach (int n in e.Notes)
                if (saved.TryGetValue(n, out List<string> where))
                    e.Warnings.Add("Atom NoteNumber " + n + " is already used in saved scene " + string.Join(", ", where.Take(3)) + ".");

        foreach (BatchEntry e in _batch) e.Valid = e.Errors.Count == 0;

        int valid = _batch.Count(e => e.Valid);
        _report.Add(new Msg
        {
            Level = 0,
            Text = "BATCH CHECK: " + _batch.Count + " tables, " + valid + " ready, " + (_batch.Count - valid) + " with errors. Nothing was changed.\n" +
                   "Click a line to see its messages. Fix a table in its .md file, then Batch Check again."
        });
        _batchChecked = true;
        Repaint();
    }

    // Reads NoteNumber values straight from the saved .unity files in the world folders (text only, nothing is opened).
    private Dictionary<int, List<string>> ScanSavedNoteNumbers(HashSet<string> skipPaths)
    {
        Dictionary<int, List<string>> found = new Dictionary<int, List<string>>();
        Regex prefabOverride = new Regex(@"propertyPath:\s*NoteNumber\s*\r?\n\s*value:\s*(\d+)");
        Regex plainField = new Regex(@"^\s*NoteNumber:\s*(\d+)", RegexOptions.Multiline);

        foreach (string folder in _mapFolder.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
            foreach (string f in Directory.GetFiles(folder, "*.unity", SearchOption.AllDirectories))
            {
                string rel = f.Replace('\\', '/');
                if (skipPaths.Contains(rel.ToLowerInvariant())) continue;
                string txt;
                try { txt = File.ReadAllText(f); } catch { continue; }
                if (txt.IndexOf("NoteNumber", StringComparison.Ordinal) < 0) continue;
                foreach (Match m in prefabOverride.Matches(txt)) AddNote(found, int.Parse(m.Groups[1].Value), rel);
                foreach (Match m in plainField.Matches(txt)) AddNote(found, int.Parse(m.Groups[1].Value), rel);
            }
        }
        return found;
    }

    private static void AddNote(Dictionary<int, List<string>> found, int n, string scene)
    {
        if (n <= 0) return;
        if (!found.TryGetValue(n, out List<string> l)) { l = new List<string>(); found[n] = l; }
        string name = Path.GetFileNameWithoutExtension(scene);
        if (!l.Contains(name)) l.Add(name);
    }

    // Asks Skip / Overwrite when some scenes exist. Returns false on Cancel.
    private bool AskExisting(List<BatchEntry> valid, out bool overwrite)
    {
        overwrite = false;
        List<BatchEntry> existing = valid.Where(e => e.Exists || File.Exists(e.TargetPath)).ToList();
        if (existing.Count == 0) return true;
        int c = EditorUtility.DisplayDialogComplex(existing.Count + " of these scenes already exist",
            ShortList(existing.Select(e => e.TargetPath), 15) +
            "\n\nSkip them: only new scenes are made.\n" +
            "Overwrite them: each old scene is copied to " + BackupFolderName + "/ (outside Assets) first, then rebuilt from the template." +
            (_keepProps ? " Their PROPS are moved into the new copies." : " Their PROPS are NOT kept (\"Keep PROPS untouched\" is off)."),
            "Skip them", "Cancel", "Overwrite them");
        if (c == 1) return false;
        overwrite = c == 2;
        return true;
    }

    private static string ShortList(IEnumerable<string> lines, int max)
    {
        List<string> l = lines.ToList();
        string s = string.Join("\n", l.Take(max));
        if (l.Count > max) s += "\n... and " + (l.Count - max) + " more";
        return s;
    }

    private void BuildAllValid()
    {
        List<BatchEntry> valid = _batch.Where(e => e.Valid).ToList();
        if (!AskExisting(valid, out bool overwrite)) return;
        List<BatchEntry> plan = valid.Where(e => overwrite || !File.Exists(e.TargetPath)).ToList();
        if (plan.Count == 0) { EditorUtility.DisplayDialog("Nothing to build", "Every ready table already has a scene, and you chose Skip.", "OK"); return; }

        string list = ShortList(plan.Select(e => (File.Exists(e.TargetPath) ? "OVERWRITE  " : "NEW        ") + e.TargetPath), 25);
        if (!EditorUtility.DisplayDialog("Build & save " + plan.Count + " levels?",
                "For each scene below this will:\n" +
                "- copy its template (LEVEL_TEMPLATE, or the one its Template line / _BOSS name picks; never changed)\n" +
                "- check the table again against that scene, then build it\n" +
                (_linkSpawn ? "- link the respawn spawn point if empty\n" : "") +
                (_movePlayer ? "- move the Player to StartPortal/SpawnPoint\n" : "") +
                "- SAVE the scene" + (_addToBuildSettings ? " and add it to Build Settings" : "") + "\n" +
                (plan.Any(e => File.Exists(e.TargetPath)) ? "- back up overwritten scenes to " + BackupFolderName + "/\n" : "") +
                "\nA table that fails its check is skipped (a new empty copy is removed again).\n\n" + list,
                "Build & Save", "Cancel"))
            return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (BatchEntry e in plan) { e.Status = ""; e.CreatedByQueue = false; e.BackupPath = ""; }

        int ok = 0, failed = 0;
        List<Msg> log = new List<Msg>();
        try
        {
            for (int i = 0; i < plan.Count; i++)
            {
                BatchEntry e = plan[i];
                if (EditorUtility.DisplayCancelableProgressBar("Build & Save All", e.Scene + " (" + (i + 1) + "/" + plan.Count + ")", (float)i / plan.Count))
                {
                    log.Add(new Msg { Level = 1, Text = "Stopped by you after " + i + " levels." });
                    break;
                }

                if (!PrepareScene(e.TargetPath, e.Template, overwrite, e, out bool created, out string err))
                {
                    e.Status = "failed";
                    failed++;
                    log.Add(new Msg { Level = 2, Text = e.Scene + ": " + err });
                    continue;
                }

                List<Msg> msgs = new List<Msg>();
                bool built = CheckAndBuildIntoActiveScene(File.ReadAllText(e.File), msgs, out int placed);
                if (!built)
                {
                    e.Status = "check failed";
                    failed++;
                    log.Add(new Msg { Level = 2, Text = e.Scene + ": check failed, not built. " + string.Join(" | ", msgs.Where(m => m.Level == 2).Take(3).Select(m => m.Text)) });
                    UndoPrepare(e, created);
                    continue;
                }

                if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene()))
                {
                    e.Status = "save failed";
                    failed++;
                    log.Add(new Msg { Level = 2, Text = e.Scene + ": built but Unity could not save it. It is still open." });
                    break;
                }
                if (_addToBuildSettings) AddToBuildSettings(e.TargetPath);
                e.Status = "saved";
                e.Exists = true;
                ok++;
                int warnings = msgs.Count(m => m.Level == 1);
                log.Add(new Msg { Level = 0, Text = "SAVED " + e.TargetPath + "  (" + placed + " prefabs" + (warnings > 0 ? ", " + warnings + " warnings" : "") + ")" });
                foreach (Msg m in msgs.Where(m => m.Level == 1).Take(5)) log.Add(new Msg { Level = 1, Text = e.Scene + ": " + m.Text });
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        log.Insert(0, new Msg
        {
            Level = 0,
            Text = "BUILD & SAVE ALL: " + ok + " saved, " + failed + " failed." +
                   (_addToBuildSettings ? " Saved scenes were added to Build Settings." : " Build Settings not changed.") +
                   "\nThe last level is open. Play a few of them to be sure."
        });
        _report = log;
        Repaint();
    }

    // A build failed right after PrepareScene: put things back the way they were.
    private void UndoPrepare(BatchEntry e, bool created)
    {
        if (!created && string.IsNullOrEmpty(e.BackupPath)) return;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (created) AssetDatabase.MoveAssetToTrash(e.TargetPath);
        else RestoreBackup(e.TargetPath, e.BackupPath);
        e.CreatedByQueue = false;
    }

    // Scene opening, dialogs and saving run after this GUI pass, so the window layout never breaks.
    private void Defer(Action action)
    {
        EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            action();
            Repaint();
        };
    }

    // ---------- GUIDED QUEUE ----------

    private BatchEntry QueueEntry()
    {
        if (_queuePos < 0 || _queuePos >= _queue.Count) return null;
        int idx = _queue[_queuePos];
        return idx >= 0 && idx < _batch.Count ? _batch[idx] : null;
    }

    private void StartQueue()
    {
        List<BatchEntry> valid = _batch.Where(e => e.Valid).ToList();
        if (!AskExisting(valid, out bool overwrite)) return;
        List<BatchEntry> plan = valid.Where(e => overwrite || !File.Exists(e.TargetPath)).ToList();
        if (plan.Count == 0) { EditorUtility.DisplayDialog("Nothing to build", "Every ready table already has a scene, and you chose Skip.", "OK"); return; }

        string list = ShortList(plan.Select(e => (File.Exists(e.TargetPath) ? "OVERWRITE  " : "NEW        ") + e.TargetPath), 25);
        if (!EditorUtility.DisplayDialog("Guided queue: " + plan.Count + " levels",
                "For each level, one at a time:\n" +
                "- Build Next copies LEVEL_TEMPLATE to the scene, checks the table and builds it (NOT saved)\n" +
                "- you look at it (Ctrl+Z undoes the build)\n" +
                "- Save & Next saves it" + (_addToBuildSettings ? ", adds it to Build Settings" : "") + " and builds the next one\n" +
                "- Skip throws the unsaved build away (an old scene is put back from its backup)\n\n" +
                "The first level is built right away.\n\n" + list,
                "Start", "Cancel"))
            return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        foreach (BatchEntry e in _batch) { e.Status = ""; e.CreatedByQueue = false; e.BackupPath = ""; }
        _queue = plan.Select(e => _batch.IndexOf(e)).ToList();
        _queuePos = 0;
        _queueOverwrite = overwrite;
        _queueState = 1;
        BuildNext(false);
    }

    private void BuildNext(bool discardCurrent)
    {
        BatchEntry e = QueueEntry();
        if (e == null) { FinishQueue(); return; }
        if (!discardCurrent && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // a retry of the same level may replace the copy the queue made itself (no new backup)
        bool over = _queueOverwrite || e.CreatedByQueue;
        if (!PrepareScene(e.TargetPath, e.Template, over, e, out bool created, out string err))
        {
            e.Status = "failed";
            _report = new List<Msg> { new Msg { Level = 2, Text = e.Scene + ": " + err + "  Press Skip to go on." } };
            _queueState = 1;
            Repaint();
            return;
        }
        if (created) e.CreatedByQueue = true;

        string text = File.ReadAllText(e.File);
        _text = text;          // so the Single tab shows the table that was built
        _checkOk = false;
        _dropFocus = true;

        List<Msg> msgs = new List<Msg>();
        bool built = CheckAndBuildIntoActiveScene(text, msgs, out int placed);
        if (!built)
        {
            e.Status = "check failed";
            msgs.Insert(0, new Msg
            {
                Level = 2,
                Text = e.Scene + " has errors and was NOT built. Fix " + e.FileName + ", then press Build Next to try again, or Skip."
            });
            _report = msgs;
            _queueState = 1;
            Repaint();
            return;
        }

        e.Status = "built, not saved";
        msgs.Insert(0, new Msg
        {
            Level = 0,
            Text = "QUEUE " + (_queuePos + 1) + "/" + _queue.Count + ": " + e.Scene + " built (" + placed + " prefabs). NOT saved.\n" +
                   "Look at it. Ctrl+Z undoes the build. Then Save & Next, or Skip."
        });
        _report = msgs;
        _queueState = 2;
        Repaint();
    }

    private void SaveAndNext()
    {
        BatchEntry e = QueueEntry();
        if (e == null) { FinishQueue(); return; }
        Scene s = SceneManager.GetActiveScene();
        if (!string.Equals(s.path, e.TargetPath, StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog("Different scene open",
                "The open scene is \"" + s.path + "\", not " + e.TargetPath + ". Open that scene again, or press Skip.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveScene(s))
        {
            EditorUtility.DisplayDialog("Save failed", "Unity could not save " + e.TargetPath + ". Nothing else was changed.", "OK");
            return;
        }
        if (_addToBuildSettings) AddToBuildSettings(e.TargetPath);
        e.Status = "saved";
        e.Exists = true;
        _queuePos++;
        _queueState = 1;
        if (_queuePos >= _queue.Count) FinishQueue();
        else BuildNext(false);
    }

    private void SkipCurrent()
    {
        BatchEntry e = QueueEntry();
        if (e == null) { FinishQueue(); return; }
        if (!EditorUtility.DisplayDialog("Skip " + e.Scene + "?",
                "The unsaved build is thrown away." +
                (e.CreatedByQueue ? "\nThe new scene file is moved to the trash." : "") +
                (!string.IsNullOrEmpty(e.BackupPath) ? "\nThe old scene is put back from its backup." : ""),
                "Skip", "Cancel"))
            return;

        // leave the scene before its file is removed or restored (discards the unsaved build of THIS level only)
        bool queueSceneOpen = string.Equals(SceneManager.GetActiveScene().path, e.TargetPath, StringComparison.OrdinalIgnoreCase);
        if (queueSceneOpen) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (e.CreatedByQueue) AssetDatabase.MoveAssetToTrash(e.TargetPath);
        else if (!string.IsNullOrEmpty(e.BackupPath)) RestoreBackup(e.TargetPath, e.BackupPath);
        e.CreatedByQueue = false;
        e.Status = "skipped";

        _queuePos++;
        _queueState = 1;
        if (_queuePos >= _queue.Count) FinishQueue();
        else BuildNext(false);   // asks to save only if some other scene with changes is open
    }

    private void RebuildCurrent()
    {
        BatchEntry e = QueueEntry();
        if (e == null) return;
        if (!EditorUtility.DisplayDialog("Rebuild " + e.Scene + "?",
                "Throws the unsaved build away, reads " + e.FileName + " again and rebuilds it (use this after editing the table).",
                "Rebuild", "Cancel"))
            return;
        bool queueSceneOpen = string.Equals(SceneManager.GetActiveScene().path, e.TargetPath, StringComparison.OrdinalIgnoreCase);
        BuildNext(queueSceneOpen);
    }

    private void StopQueue()
    {
        BatchEntry e = QueueEntry();
        string left = e != null && _queueState == 2 ? "\n\n" + e.Scene + " stays open and is NOT saved. Save it with Ctrl+S if you want it." : "";
        if (!EditorUtility.DisplayDialog("Stop the queue?", "Levels already saved stay saved." + left, "Stop", "Cancel")) return;
        FinishQueue();
    }

    private void FinishQueue()
    {
        int saved = _queue.Count(i => i >= 0 && i < _batch.Count && _batch[i].Status == "saved");
        int skipped = _queue.Count(i => i >= 0 && i < _batch.Count && _batch[i].Status == "skipped");
        _queueState = 0;
        _report.Insert(0, new Msg
        {
            Level = 0,
            Text = "QUEUE DONE: " + saved + " saved, " + skipped + " skipped, out of " + _queue.Count + "." +
                   (_addToBuildSettings ? " Saved scenes were added to Build Settings." : "")
        });
        _queue = new List<int>();
        _queuePos = 0;
        Repaint();
    }

    private void DrawQueueBanner(Scene scene)
    {
        BatchEntry e = QueueEntry();
        if (e == null) return;

        string state = _queueState == 2 ? "built, NOT saved. Look at it, then:" : (e.Status == "" ? "ready to build." : e.Status + ".");
        EditorGUILayout.HelpBox("GUIDED QUEUE " + (_queuePos + 1) + "/" + _queue.Count + ":  " + e.Scene + "  " + state,
            _queueState == 2 ? MessageType.Warning : MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (_queueState == 2)
            {
                GUI.backgroundColor = new Color(0.55f, 1f, 0.6f);
                if (GUILayout.Button("Save & Next  ->", GUILayout.Height(28f))) Defer(SaveAndNext);
                GUI.backgroundColor = Color.white;
                if (GUILayout.Button("Rebuild", GUILayout.Height(28f), GUILayout.Width(70f))) Defer(RebuildCurrent);
            }
            else
            {
                if (GUILayout.Button("Build Next", GUILayout.Height(28f))) Defer(() => BuildNext(false));
            }
            if (GUILayout.Button("Skip", GUILayout.Height(28f), GUILayout.Width(60f))) Defer(SkipCurrent);
            if (GUILayout.Button("Stop", GUILayout.Height(28f), GUILayout.Width(60f))) Defer(StopQueue);
        }
        EditorGUILayout.Space(4f);
    }

    // ---------- music ("Music:" line) ----------

    // Finds a MusicTrackAsset by file name or Track Name (case ignored). Exact name first, then a unique start of a name.
    private static MusicTrackAsset FindTrack(string name, out string problem)
    {
        problem = null;
        string want = name.Trim();
        if (want.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) want = want.Substring(0, want.Length - 6);
        if (want.EndsWith(".js", StringComparison.OrdinalIgnoreCase)) want = want.Substring(0, want.Length - 3);
        want = Path.GetFileName(want.Replace('\\', '/'));

        var all = new List<MusicTrackAsset>();
        foreach (string guid in AssetDatabase.FindAssets("t:MusicTrackAsset"))
        {
            MusicTrackAsset t = AssetDatabase.LoadAssetAtPath<MusicTrackAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (t != null) all.Add(t);
        }

        foreach (MusicTrackAsset t in all)
            if (string.Equals(t.name, want, StringComparison.OrdinalIgnoreCase) || string.Equals(t.TrackName, want, StringComparison.OrdinalIgnoreCase))
                return t;

        // a short name: "W1_Stage1" finds W1_Stage1_Cold_Filament_104bpm (the name must go on with "_", so W1_Stage1 never finds W1_Stage10)
        List<MusicTrackAsset> starts = all.Where(t => t.name.StartsWith(want, StringComparison.OrdinalIgnoreCase) &&
                                                      (t.name.Length == want.Length || t.name[want.Length] == '_')).ToList();
        if (starts.Count == 1) return starts[0];

        // several: the alternate versions ("_Alt_" in the name) step aside. W1_Stage2 = French Circuit, not Alt Ignition.
        List<MusicTrackAsset> main = starts.Where(t => t.name.IndexOf("_Alt_", StringComparison.OrdinalIgnoreCase) < 0).ToList();
        if (starts.Count > 1 && main.Count == 1) return main[0];

        if (starts.Count > 1)
            problem = "Music \"" + name + "\": " + starts.Count + " tracks start with this name (" + string.Join(", ", starts.Take(3).Select(t => t.name)) +
                      "). Write the full name. The music will not be set.";
        else
            problem = "Music \"" + name + "\": no MusicTrackAsset with this name. Import it first (Elemento > Audio > Import Strudel Track). The music will not be set.";
        return null;
    }

    // The engine that plays in this scene: the one inside LevelCore first, otherwise any engine.
    private static ElementoMusicEngine FindSceneEngine(Scene scene)
    {
        ElementoMusicEngine any = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (ElementoMusicEngine e in root.GetComponentsInChildren<ElementoMusicEngine>(true))
            {
                if (root.name.StartsWith("LevelCore", StringComparison.Ordinal)) return e;
                if (any == null) any = e;
            }
        return any;
    }

    // One line for the Check report
    private static void AddMusicMessage(TableMeta meta, List<Msg> msgs)
    {
        if (meta.Music == null) return;
        MusicTrackAsset track = FindTrack(meta.Music, out string problem);
        if (track == null) msgs.Add(new Msg { Level = 1, Text = problem });
        else msgs.Add(new Msg { Level = 0, Text = "Music line found: the track \"" + track.name + "\" will go into LevelCore > Music after the build." });
    }

    private static string MusicDialogLine(TableMeta meta)
    {
        if (meta.Music == null) return "";
        MusicTrackAsset track = FindTrack(meta.Music, out _);
        return track != null ? "\n- set the music of the scene to " + track.name : "";
    }

    // After the build: puts the track in the engine's Track field (Undo works; on LevelCore it is a scene override).
    private static void SetSceneMusic(Scene scene, string music, List<Msg> log)
    {
        if (string.IsNullOrEmpty(music)) return;

        MusicTrackAsset track = FindTrack(music, out string problem);
        if (track == null) { log.Add(new Msg { Level = 1, Text = problem }); return; }

        ElementoMusicEngine engine = FindSceneEngine(scene);
        if (engine == null)
        {
            log.Add(new Msg { Level = 1, Text = "Music \"" + track.name + "\": no ElementoMusicEngine in the scene (LevelCore > Music should have one). The music was not set." });
            return;
        }

        SerializedObject so = new SerializedObject(engine);
        SerializedProperty p = so.FindProperty("Track");
        if (p == null) return;
        if (p.objectReferenceValue == track)
        {
            log.Add(new Msg { Level = 0, Text = "Music: " + engine.name + " already plays " + track.name + "." });
            return;
        }
        p.objectReferenceValue = track;
        so.ApplyModifiedProperties();
        log.Add(new Msg { Level = 0, Text = "Music: " + track.name + " set on " + engine.transform.root.name + (engine.transform.parent != null ? " > " + engine.name : "") + "." });
    }

    private void FinishTouches(Scene scene, List<Msg> log)
    {
        GameObject portal = FindInScene(scene, "StartPortal");
        Transform spawn = portal != null ? portal.transform.Find("SpawnPoint") : null;
        if (spawn == null) { if (_linkSpawn || _movePlayer) log.Add(new Msg { Level = 1, Text = "No StartPortal/SpawnPoint in the scene: spawn point and Player left as they were." }); return; }

        if (_linkSpawn)
        {
            RespawnManager rm = UnityEngine.Object.FindFirstObjectByType<RespawnManager>();
            if (rm != null && rm.SpawnPoint == null)
            {
                SerializedObject so = new SerializedObject(rm);
                SerializedProperty p = so.FindProperty("SpawnPoint");
                if (p != null) { p.objectReferenceValue = spawn; so.ApplyModifiedProperties(); log.Add(new Msg { Level = 0, Text = "RespawnManager.SpawnPoint linked to StartPortal/SpawnPoint." }); }
            }
        }

        if (_movePlayer)
        {
            CC_ELEMENTO player = UnityEngine.Object.FindFirstObjectByType<CC_ELEMENTO>();
            if (player != null)
            {
                Undo.RecordObject(player.transform, "Move player");
                player.transform.position = spawn.position;
                log.Add(new Msg { Level = 0, Text = "Player moved to StartPortal/SpawnPoint " + Fmt(spawn.position) + "." });
            }
        }
    }
}
#endif