using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.VFX;

// SceneWarmUp: does, while the level loads, the slow "first time" work that would otherwise cause a hitch later.
//   1) VFX GRAPHS: the first event a graph receives makes it set itself up (about 8 ms on this PC, up to 40-80 ms with the GPU wait).
//      Each graph of the list gets one invisible event now (1 speck, far below the level, alpha 0).
//   2) SCRIPTS: the first call of each method of a script is compiled at that moment (Mono "JIT", a few ms each).
//      The methods of the scripts of the list are compiled now, with their coroutines and small inner functions.
//      (In an IL2CPP build there is nothing to compile: this part does nothing there.)
//   3) SOUNDS: the first play of a sound opens it from the disk (about 8 ms), even when its data is already loaded.
//      Each sound type of the list is played once now, at volume 0.
// Nothing here runs after the first frames. Safe to remove: the level only gets its hitches back.
[DisallowMultipleComponent]
public class SceneWarmUp : MonoBehaviour
{
    [System.Serializable]
    public struct Graph
    {
        public VisualEffect Effect;
        [Tooltip("The event of the graph that makes specks (for VFX_DustPlume: OnPlume).")]
        public string EventName;
    }

    [Tooltip("Each graph gets one invisible event at the start.")]
    public Graph[] Graphs = new Graph[0];
    [Tooltip("The methods of these scripts are compiled at the start (their first use is later in the level).")]
    public MonoBehaviour[] Scripts = new MonoBehaviour[0];
    [Tooltip("These sounds (all their clips) are played once at volume 0 at the start.")]
    public SfxType[] Sounds = new SfxType[0];
    [Tooltip("Objects that are off at the start and switched on later in one go (the GoldHalo portal of the ceremony). " +
             "Each is switched on for ONE frame now, then off again, so its first appearance does not cost a slow frame later. " +
             "Only objects far from the start: they are really there during that frame.")]
    public GameObject[] WakeOnce = new GameObject[0];
    [Tooltip("Where the invisible speck is made: far below the level.")]
    public Vector3 HiddenPlace = new Vector3(0f, -5000f, 0f);

    private static readonly int PositionId = Shader.PropertyToID("position");
    private static readonly int ColorId = Shader.PropertyToID("color");
    private static readonly int AlphaId = Shader.PropertyToID("alpha");
    private static readonly int CountId = Shader.PropertyToID("spawnCount");
    private static readonly int SizeId = Shader.PropertyToID("size");

    private System.Collections.IEnumerator Start()
    {
        WarmGraphs();
        WarmScripts();
        WarmSounds();

        // 4) wake the sleeping objects for one drawn frame, then put them back to sleep
        bool[] woken = new bool[WakeOnce.Length];
        for (int i = 0; i < WakeOnce.Length; i++)
        {
            if (WakeOnce[i] == null || WakeOnce[i].activeSelf) continue;
            WakeOnce[i].SetActive(true);
            woken[i] = true;
        }
        yield return new WaitForEndOfFrame();
        yield return null;
        for (int i = 0; i < WakeOnce.Length; i++)
        {
            if (woken[i] && WakeOnce[i] != null) WakeOnce[i].SetActive(false);
        }
    }

    private void WarmGraphs()
    {
        for (int i = 0; i < Graphs.Length; i++)
        {
            VisualEffect effect = Graphs[i].Effect;
            if (effect == null || effect.visualEffectAsset == null || string.IsNullOrEmpty(Graphs[i].EventName)) continue;

            VFXEventAttribute hidden = effect.CreateVFXEventAttribute();
            if (hidden.HasVector3(PositionId)) hidden.SetVector3(PositionId, HiddenPlace);
            if (hidden.HasVector3(ColorId)) hidden.SetVector3(ColorId, Vector3.zero);
            if (hidden.HasFloat(AlphaId)) hidden.SetFloat(AlphaId, 0f);
            if (hidden.HasFloat(SizeId)) hidden.SetFloat(SizeId, 0f);
            hidden.SetFloat(CountId, 1f);
            effect.SendEvent(Graphs[i].EventName, hidden);
        }
    }

    private void WarmScripts()
    {
        for (int i = 0; i < Scripts.Length; i++)
        {
            if (Scripts[i] != null) Prepare(Scripts[i].GetType());
        }
    }

    // Compiles every method of this class, and of the classes inside it (coroutines and lambdas live there)
    private static void Prepare(System.Type type)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        if (type.ContainsGenericParameters) return;

        foreach (MethodInfo method in type.GetMethods(all))
        {
            if (method.IsAbstract || method.ContainsGenericParameters) continue;
            try
            {
                RuntimeHelpers.PrepareMethod(method.MethodHandle);
                method.MethodHandle.GetFunctionPointer();   // Mono ignores PrepareMethod; asking for the code address compiles it
            }
            catch (System.Exception) { /* this one is simply compiled on first use, as before */ }
        }

        foreach (System.Type inner in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
            Prepare(inner);
    }

    private void WarmSounds()
    {
        if (Sounds.Length == 0 || Sfx.Instance == null || Sfx.Instance.Sounds == null) return;

        AudioSource silent = gameObject.AddComponent<AudioSource>();
        silent.playOnAwake = false;
        silent.volume = 0f;
        silent.spatialBlend = 0f;

        foreach (SfxEntry entry in Sfx.Instance.Sounds)
        {
            if (entry == null || entry.Clips == null || System.Array.IndexOf(Sounds, entry.Type) < 0) continue;

            foreach (AudioClip clip in entry.Clips)
            {
                if (clip != null) silent.PlayOneShot(clip, 0f);
            }
        }
        Destroy(silent, 0.5f);   // the sounds are open now: the source is no longer needed
    }
}
