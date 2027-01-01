#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// EDITOR ONLY. Menu: Elemento > Tools Window
// Every tool of the project in one dockable window, sorted in tabs. Drag its tab next to the Inspector to keep it there.
//
// - It does not contain the tools: each button starts the real one, found by its old menu path. A tool whose script was
//   deleted shows in grey, nothing breaks.
// - "Hide the old menus" (tab Settings) removes the old Elemento entries from the top menu and from GameObject > Elemento.
//   No script is changed or deleted, and "Show them again" brings everything back.
//
// TO ADD A TOOL: add one line to the tab you want in the list below (name, menu path, what it does).
public class ElementoToolsWindow : EditorWindow
{
    private const string MenuPath = "Elemento/Tools Window";
    private const string HideKey = "Elemento.HideOldMenus";
    private const string TabKey = "Elemento.ToolsTab";

    private readonly struct Tool
    {
        public readonly string Name;
        public readonly string Path;    // empty = a title
        public readonly string Help;

        public Tool(string name, string path, string help)
        {
            Name = name;
            Path = path;
            Help = help;
        }
    }

    private static readonly string[] Tabs = { "Level", "Audio", "Video", "Checks", "To finish", "Settings" };

    private static readonly Tool[][] Tools =
    {
        // LEVEL
        new[]
        {
            Title("From and to the Sketcher"),
            new Tool("Level Table", "Elemento/Build Level From Table", "Paste a Sketcher table, check it, build or update the level."),
            new Tool("Scene to Sketch", "Elemento/Export Scene to Sketch JSON", "Sends the open level back to the Sketcher."),
            Title("Open level"),
            new Tool("Dress Level", "Elemento/Props/Dress Active Level", "Fills the level with background props. PROPS/Manual is kept."),
            new Tool("Renumber Diamonds", "Elemento/Level/Renumber Diamonds", "Gives the diamonds the Ids 0, 1, 2 again."),
            new Tool("Snap Fire Jets", "Elemento/Prefab Polish/Snap Fire Jets To Blocks (open level)", "Puts each fire jet flush in its block."),
            Title("All levels"),
            new Tool("Refresh Atom List", "Elemento/Level/Refresh Atom List", "Reads every level and updates the atoms of the level list.")
        },
        // AUDIO
        new[]
        {
            Title("Music"),
            new Tool("Strudel Importer", "Elemento/Audio/Import Strudel Track", "Turns a Strudel .js track into a music asset."),
            new Tool("Audio Mixer", "Elemento/Audio/Audio Studio Mixer", "Live mixer, the track of each scene, and the bake for the web."),
            Title("Sounds"),
            new Tool("SFX Generator", "Elemento/Audio/Retro Electro SFX Generator", "Makes the sound effects, imports the Audio Studio manifest.")
        },
        // VIDEO
        new[]
        {
            Title("Films made of code"),
            new Tool("Code-Visual Studio", "Elemento/Cinematics/Code-Visual Studio", "Imports the films of the HTML Code-Visual Studio."),
            Title("Filming the game"),
            new Tool("Run Recorder", "Elemento/Trailer Batch Recorder", "Records runs and films them again."),
            new Tool("Marketing Cam", "GameObject/Elemento/Debug/Marketing Cam", "Adds the gamepad camera to the open scene (F7 in Play mode).")
        },
        // CHECKS
        new[]
        {
            Title("Open level"),
            new Tool("Validate Level", "Elemento/Validate Current Level", "Looks for missing links and mistakes. The result is in the Console."),
            new Tool("Block Overlaps", "Elemento/Check Block Overlaps", "Finds blocks that flicker because they overlap."),
            Title("Whole project"),
            new Tool("Pre-Flight", "Elemento/Fellowship Pre-Flight Checker", "Checks every scene before the Fellowship build. Changes nothing."),
            new Tool("Gemini Snapshot", "Elemento/Export Gemini Sync Snapshot", "Writes AI_CONTEXT/GEMINI_SYNC.md for Gemini."),
            Title("Save files (Editor only)"),
            new Tool("Open Save Folder", "Elemento/Save/Open Save Folder", "Shows the .sav files."),
            new Tool("Erase the 3 Files", "Elemento/Save/Erase All 3 Files (test a first launch)", "To test a first launch. Asks first."),
            new Tool("Damage a File", "Elemento/Save/Damage The Current File (test the backup)", "To test the backup. Asks first.")
        },
        // TO FINISH: builders whose job is not over
        new[]
        {
            Title("Hub"),
            new Tool("Build Races", "Elemento/Hub/Build Races", "Earth, Air and Water races are still to build. Open HUB first."),
            new Tool("Build Layout", "Elemento/Hub/Build Layout", "Rebuilds the hub blocks from HubLayout. The races use its code."),
            new Tool("Skin Shop", "GameObject/Elemento/Hub/Skin Shop", "Builds the shop."),
            new Tool("Shop Buying Animation", "GameObject/Elemento/Hub/Skin Shop Buying Animation", "The film when a skin is bought."),
            Title("Boss"),
            new Tool("System Alert Card", "Elemento/UI/Build System Alert Card", "The alert at the start of a boss level."),
            new Tool("Heat Wave", "GameObject/Elemento/Hazards/Heat Wave (OVERHEAT)", "The wave of the fire boss."),
            new Tool("Heat Wave: mouth", "GameObject/Elemento/Hazards/Heat Wave: Build Look A (mouth with teeth)", "Look A."),
            new Tool("Heat Wave: slabs", "GameObject/Elemento/Hazards/Heat Wave: Build Look B (slab wall + cubes)", "Look B."),
            Title("Power cards"),
            new Tool("Power Card", "GameObject/Elemento/UI/Power Card", "The card and the Ion Surge drawing."),
            new Tool("Power Card: look", "GameObject/Elemento/UI/Power Card (update look)", "Only updates the look."),
            new Tool("Power Card: Fire", "GameObject/Elemento/UI/Power Card (Thermal Burst)", "Thermal Burst."),
            new Tool("Power Card: others", "GameObject/Elemento/UI/Power Card (Earth, Air, Water)", "Earth, Air and Water."),
            Title("Level pieces"),
            new Tool("Switch and Blocks", "GameObject/Elemento/Interactables/Switch and Blocks", "The switch that makes blocks appear."),
            new Tool("Teleport Portals", "GameObject/Elemento/Interactables/Teleport Portals", "The pair of portals inside a level."),
            new Tool("Electric Cable", "GameObject/Elemento/Interactables/Electric Cable", "The cable the ball zips along."),
            new Tool("Prop Forge", "Elemento/Prop Forge", "Makes new props, and paints them in the scene."),
            new Tool("Unity Level Sketcher", "Elemento/Visual Level Sketcher", "The old sketcher inside Unity.")
        }
    };

    // still used by a button of another tool, so they are never hidden
    private static readonly HashSet<string> AlwaysShown = new HashSet<string>
    {
        MenuPath,
        "Elemento/Build Level From Table",
        "Elemento/Audio/Import Strudel Track",
        "Elemento/Audio/Retro Electro SFX Generator"
    };

    private static readonly string[] OldRoots = { "Elemento/", "GameObject/Elemento/", "Tools/EKA-87/" };

    private static Dictionary<string, MethodInfo> s_methods;   // menu path -> the function of the tool

    private int _tab;
    private Vector2 _scroll;
    private GUIStyle _help;

    private static Tool Title(string text) => new Tool(text, "", "");

    [MenuItem(MenuPath, false, -100)]
    public static void Open()
    {
        ElementoToolsWindow window = GetWindow<ElementoToolsWindow>("Elemento Tools");
        window.minSize = new Vector2(330f, 260f);
    }

    private void OnEnable()
    {
        _tab = Mathf.Clamp(EditorPrefs.GetInt(TabKey, 0), 0, Tabs.Length - 1);
    }

    // ------------------------------------------------------------------
    // THE WINDOW
    // ------------------------------------------------------------------
    private void OnGUI()
    {
        if (_help == null) _help = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { alignment = TextAnchor.MiddleLeft };

        EditorGUI.BeginChangeCheck();
        _tab = GUILayout.SelectionGrid(_tab, Tabs, 3);
        if (EditorGUI.EndChangeCheck())
        {
            EditorPrefs.SetInt(TabKey, _tab);
            _scroll = Vector2.zero;
        }

        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button(Application.isPlaying ? "Debug Menu (F1)" : "Debug Menu: press Play, then F1", GUILayout.Height(24f)))
                DebugMenu.Toggle();
        }

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        if (_tab < Tools.Length) DrawTools(Tools[_tab]);
        else DrawSettings();
        EditorGUILayout.EndScrollView();
    }

    private void DrawTools(Tool[] tools)
    {
        foreach (Tool tool in tools)
        {
            if (tool.Path.Length == 0)
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.LabelField(tool.Name, EditorStyles.boldLabel);
                continue;
            }

            bool found = Methods.TryGetValue(tool.Path, out MethodInfo method);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!found))
                {
                    if (GUILayout.Button(tool.Name, GUILayout.Width(150f), GUILayout.Height(28f)))
                    {
                        // after this window has finished drawing: a tool can open a dialog or load a scene
                        EditorApplication.delayCall += () => Run(method);
                    }
                }
                EditorGUILayout.LabelField(found ? tool.Help : "Not in the project any more.", _help, GUILayout.MinHeight(28f));
            }
        }
    }

    private void DrawSettings()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Old menus", EditorStyles.boldLabel);

        bool hidden = EditorPrefs.GetBool(HideKey, false);
        EditorGUILayout.HelpBox(hidden
            ? "The old entries are hidden on this computer. If Unity brings some back, press Hide Again."
            : "The old entries are still in the top menu and in GameObject > Elemento.", MessageType.Info);

        if (!hidden)
        {
            if (GUILayout.Button("Hide the old menus", GUILayout.Height(28f)) && EditorUtility.DisplayDialog("Hide the old menus?",
                    "This hides, on this computer only:\n\n- the entries of the Elemento menu\n- everything in GameObject > Elemento\n" +
                    "- Tools > EKA-87\n\nIt keeps this window, the Level Table, the Strudel Importer and the SFX Generator.\n" +
                    "No script, prefab or scene is changed. You can show them again here.", "Hide", "Cancel"))
            {
                EditorPrefs.SetBool(HideKey, true);
                HideOldMenus();
            }
            return;
        }

        if (GUILayout.Button("Hide Again", GUILayout.Height(28f))) HideOldMenus();

        if (GUILayout.Button("Show them again", GUILayout.Height(28f)))
        {
            EditorPrefs.SetBool(HideKey, false);
            EditorUtility.RequestScriptReload();   // Unity builds its menus again
        }
    }

    // ------------------------------------------------------------------
    // STARTING A TOOL
    // ------------------------------------------------------------------
    private static Dictionary<string, MethodInfo> Methods
    {
        get
        {
            if (s_methods != null) return s_methods;

            s_methods = new Dictionary<string, MethodInfo>();
            foreach (MethodInfo method in TypeCache.GetMethodsWithAttribute<MenuItem>())
            {
                foreach (MenuItem item in method.GetCustomAttributes(typeof(MenuItem), false))
                {
                    if (!item.validate) s_methods[item.menuItem] = method;
                }
            }
            return s_methods;
        }
    }

    private static void Run(MethodInfo method)
    {
        try
        {
            // some tools want to know which object was right-clicked: none
            object[] values = method.GetParameters().Length == 0 ? null : new object[] { new MenuCommand(null) };
            method.Invoke(null, values);
        }
        catch (TargetInvocationException e)
        {
            // Unity uses this one to stop drawing a window, it is not an error
            if (!(e.InnerException is ExitGUIException)) Debug.LogException(e.InnerException ?? e);
        }
    }

    // ------------------------------------------------------------------
    // HIDING THE OLD MENUS
    // ------------------------------------------------------------------
    [InitializeOnLoadMethod]
    private static void HideAfterReload()
    {
        // Unity makes its menus again each time the scripts compile
        if (EditorPrefs.GetBool(HideKey, false)) EditorApplication.delayCall += HideOldMenus;
    }

    private static void HideOldMenus()
    {
        // Unity has no public function for this. If a new version removes it, the menus stay visible and nothing else happens.
        MethodInfo remove = typeof(Menu).GetMethod("RemoveMenuItem", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                                                   null, new[] { typeof(string) }, null);
        if (remove == null)
        {
            Debug.LogWarning("Elemento Tools: this version of Unity cannot hide menus. The old menus stay, everything else works.");
            return;
        }

        HashSet<string> folders = new HashSet<string>();
        object[] argument = new object[1];

        foreach (string path in Methods.Keys)
        {
            if (AlwaysShown.Contains(path) || !IsOld(path)) continue;

            argument[0] = path;
            remove.Invoke(null, argument);

            for (int slash = path.LastIndexOf('/'); slash > 0; slash = path.LastIndexOf('/', slash - 1))
                folders.Add(path.Substring(0, slash));
        }

        // the submenus that are empty now, the deepest first
        List<string> empty = new List<string>();
        foreach (string folder in folders)
        {
            if (folder == "GameObject" || folder == "Tools" || folder == "Elemento") continue;

            bool used = false;
            foreach (string shown in AlwaysShown) used |= shown.StartsWith(folder + "/", StringComparison.Ordinal);
            if (!used) empty.Add(folder);
        }
        empty.Sort((a, b) => b.Length.CompareTo(a.Length));

        foreach (string folder in empty)
        {
            argument[0] = folder;
            remove.Invoke(null, argument);
        }
    }

    private static bool IsOld(string path)
    {
        foreach (string root in OldRoots)
            if (path.StartsWith(root, StringComparison.Ordinal)) return true;
        return false;
    }
}
#endif
