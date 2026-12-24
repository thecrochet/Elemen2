#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// EDITOR ONLY. Menu: Elemento > Props > Dress Active Level
// The buttons for LevelDresser: fills the open level with background props and a few blurred foreground ones.
// Every button says what it will do and asks first. Nothing is saved until you press Ctrl+S.
public class LevelDresserWindow : EditorWindow
{
    private string _result = "";
    private bool _error;

    [MenuItem("Elemento/Props/Dress Active Level")]
    private static void Open()
    {
        LevelDresserWindow w = GetWindow<LevelDresserWindow>("Dress Level");
        w.minSize = new Vector2(420f, 380f);
    }

    private void OnHierarchyChange() { Repaint(); }

    private void OnGUI()
    {
        Scene sc = SceneManager.GetActiveScene();
        if (!LevelDresser.TryGetSpec(sc.name, out LevelDresser.LevelThemeSpec spec))
        {
            EditorGUILayout.HelpBox("Open a level scene with a name like W1_L03. \"" + sc.name + "\" cannot be dressed with this tool.", MessageType.Warning);
            return;
        }

        LevelDresser.CountProps(sc, out int generated, out int manual);
        EditorGUILayout.LabelField(sc.name + "  (" + spec.World + ", " + spec.ThemeName + ")", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "In the scene now: " + generated + " generated props, " + manual + " in PROPS/Manual.\n\n" +
            "Dressing reads the level again (start, goal, hazards, diamonds, platforms) and places the background from zero.\n" +
            "It deletes everything under PROPS except PROPS/Manual. Drag the props you want to keep into Manual first.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        float density = EditorGUILayout.Slider(new GUIContent("Amount of props", "1 = planned amount. 0.5 = about half."), LevelDresser.GetDensity(sc.name), 0.4f, 1.5f);
        int fg = EditorGUILayout.IntSlider(new GUIContent("Foreground props", "Big blurred props near the start and the goal. -1 = planned amount."), LevelDresser.GetForeground(sc.name), -1, 2);
        int variation = EditorGUILayout.IntField(new GUIContent("Look number", "0 = original. Each number is another arrangement."), LevelDresser.GetVariation(sc.name));
        bool blur = EditorGUILayout.Toggle(new GUIContent("Camera blur (heavy)", "Real depth of field. Costs performance: keep it off for the web build."), LevelDresser.GetBlur(sc.name));
        if (EditorGUI.EndChangeCheck())
        {
            LevelDresser.SetDensity(sc.name, density);
            LevelDresser.SetForeground(sc.name, fg);
            LevelDresser.SetVariation(sc.name, variation);
            LevelDresser.SetBlur(sc.name, blur);
        }

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Dress for the current layout", GUILayout.Height(30f))) Dress(sc, generated, manual, false);
            if (GUILayout.Button("Dress with a new look", GUILayout.Height(24f))) Dress(sc, generated, manual, true);
            if (GUILayout.Button("Only remove generated props", GUILayout.Height(20f)) &&
                EditorUtility.DisplayDialog("Remove generated props?", "This deletes " + generated + " props under PROPS, plus the atmosphere. PROPS/Manual (" + manual + ") is kept.\n\nIt does not save. Ctrl+Z brings them back.", "Remove", "Cancel"))
                Show(LevelDresser.RemoveGenerated());
        }

        if (_result.Length > 0) EditorGUILayout.HelpBox(_result, _error ? MessageType.Error : MessageType.None);
    }

    private void Dress(Scene sc, int generated, int manual, bool newLook)
    {
        if (!EditorUtility.DisplayDialog("Dress " + sc.name + "?",
                "This will:\n- delete " + generated + " props under PROPS (Manual is kept: " + manual + ")\n" +
                "- read the current layout\n- create new Far, Mid, Frame, FG, Floor and Atmosphere props" +
                (newLook ? " with a different arrangement" : "") +
                "\n- create or update this level's city mesh asset" +
                "\n\nGameplay objects are not touched. It does not save. One Ctrl+Z brings the old props back.",
                "Dress", "Cancel"))
            return;
        if (newLook) LevelDresser.SetVariation(sc.name, LevelDresser.GetVariation(sc.name) + 1);
        Show(LevelDresser.DressActiveScene(false));
    }

    private void Show(string message)
    {
        _result = message;
        _error = message.StartsWith("ERROR", System.StringComparison.Ordinal);
        Debug.Log(message);
        GUIUtility.ExitGUI();
    }
}
#endif
