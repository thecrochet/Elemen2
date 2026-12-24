using System.Collections;
using Elemento.Audio;
using UnityEngine;
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
#endif

// Put this on a checkpoint, an element gate, or any object with a Collider (Is Trigger checked).
//
//   - When the level starts, the layers ticked here are silent.
//   - When the ball goes through, they join the song on the next bar.
//   - It works ONCE per run: crossing again (for example after a death) changes nothing, and the layers stay on.
//     Restarting the level (the scene reloads) makes them silent again.
//   - It listens to the ball, not to the gate's sound, so it also works when the player already owns the gate's power.
//
// The song asset is never changed: everything is saved in the scene.
// Leave "Unlock Layer On Gates" OFF on the Music object of the level, or both systems unlock layers.
[DefaultExecutionOrder(100)]    // our Start runs after the music engine's Start: the song is loaded, no note is heard yet
[DisallowMultipleComponent]
[AddComponentMenu("Elemento/Music Layer Cue")]
public class MusicLayerCue : MonoBehaviour
{
    [Tooltip("The numbers of the layers this object switches on (0 = the first layer of the song).")]
    public int[] Layers = new int[0];

    [Tooltip("On = the layers join exactly on the next bar (musical). Off = they join at once.")]
    public bool WaitForNextBar = true;

    private bool _crossed;

    private void Start()
    {
        ElementoMusicEngine music = ElementoMusicEngine.Instance;

        if (music == null)
        {
            Debug.LogWarning($"[Music] '{name}' has a Music Layer Cue, but no music engine with a Track is in this scene.", this);
            return;
        }

        if (music.ReactToSfx && music.UnlockLayerOnGates)
            Debug.LogWarning("[Music] 'Unlock Layer On Gates' is ON and this level uses Music Layer Cues: untick it on the Music object, or layers arrive too early.", music);

        if (music.PlayOnStart) SetLayers(music, false, true);
        else StartCoroutine(MuteWhenMusicStarts(music));    // a script starts the song later
    }

    private IEnumerator MuteWhenMusicStarts(ElementoMusicEngine music)
    {
        // IsPlaying is already true before the first song is loaded, so we wait for the song to really move
        while (music != null && music.CurrentBarPosition <= 0.0)
            yield return null;

        // the ball may have crossed before the song started: then the layers stay on
        if (music != null && !_crossed)
            SetLayers(music, false, true);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_crossed || !other.TryGetComponent(out CC_ELEMENTO _)) return;

        _crossed = true;

        if (ElementoMusicEngine.Instance != null)
            SetLayers(ElementoMusicEngine.Instance, true, !WaitForNextBar);
    }

    private void SetLayers(ElementoMusicEngine music, bool on, bool immediate)
    {
        for (int i = 0; i < Layers.Length; i++)
            music.SetLayerActive(Layers[i], on, immediate);
    }
}

#if UNITY_EDITOR
// The Inspector: shows the layers of this level's song as tick boxes, with their names
[CustomEditor(typeof(MusicLayerCue))]
public class MusicLayerCueEditor : UnityEditor.Editor
{
    private ElementoMusicEngine _engine;

    private void OnEnable()
    {
        _engine = FindEngine();
    }

    public override void OnInspectorGUI()
    {
        MusicLayerCue cue = (MusicLayerCue)target;
        serializedObject.Update();
        SerializedProperty layers = serializedObject.FindProperty("Layers");

        if (!cue.TryGetComponent(out Collider col) || !col.isTrigger)
            EditorGUILayout.HelpBox("This object needs a Collider with Is Trigger checked, on this same object.", MessageType.Warning);

        if (_engine == null) _engine = FindEngine();
        MusicTrackAsset track = _engine != null ? _engine.Track : null;

        if (track == null || track.Layers == null)
        {
            EditorGUILayout.HelpBox("No song found: open the level's scene (not the prefab) and give its Music object a Track.", MessageType.Info);
            EditorGUILayout.PropertyField(layers, true);
        }
        else
        {
            EditorGUILayout.LabelField("Song: " + track.name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Ticked = silent at the start, joins when the ball crosses", EditorStyles.miniLabel);

            for (int i = 0; i < track.Layers.Length; i++)
            {
                MusicLayerData layer = track.Layers[i];
                string label = $"[{i}] {layer.Name}";
                if (layer.EndBar >= 0) label += $"  (bars {layer.StartBar + 1}-{layer.EndBar})";

                bool was = IndexOf(layers, i) >= 0;
                bool now = EditorGUILayout.ToggleLeft(new GUIContent(label, label), was);
                if (now != was) SetTicked(layers, i, now);
            }

            if (layers.arraySize == 0)
                EditorGUILayout.HelpBox("Nothing ticked: this cue does nothing.", MessageType.Info);
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("WaitForNextBar"));
        serializedObject.ApplyModifiedProperties();

        if (_engine != null && _engine.ReactToSfx && _engine.UnlockLayerOnGates)
            EditorGUILayout.HelpBox("'Unlock Layer On Gates' is ON on the Music object: untick it, the cues replace it.", MessageType.Warning);
    }

    private static int IndexOf(SerializedProperty list, int value)
    {
        for (int i = 0; i < list.arraySize; i++)
        {
            if (list.GetArrayElementAtIndex(i).intValue == value) return i;
        }
        return -1;
    }

    // rebuilds the list in order, without doubles
    private static void SetTicked(SerializedProperty list, int value, bool ticked)
    {
        SortedSet<int> values = new SortedSet<int>();
        for (int i = 0; i < list.arraySize; i++)
            values.Add(list.GetArrayElementAtIndex(i).intValue);

        if (ticked) values.Add(value);
        else values.Remove(value);

        list.arraySize = values.Count;
        int n = 0;
        foreach (int v in values)
            list.GetArrayElementAtIndex(n++).intValue = v;
    }

    // the engine that has a song, in the same scene as this object
    private ElementoMusicEngine FindEngine()
    {
        MusicLayerCue cue = (MusicLayerCue)target;
        ElementoMusicEngine[] all = Object.FindObjectsByType<ElementoMusicEngine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (ElementoMusicEngine engine in all)
        {
            if (engine.Track != null && engine.gameObject.scene == cue.gameObject.scene) return engine;
        }
        return null;
    }
}
#endif
