using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// PREFAB POLISH: updates the look of 5 existing prefabs. Menu: Elemento > Prefab Polish.
//
//   1. Climb Slope arrow   2. Fire Jet exhaust   3. Diamond shine   4. Atom white glow    5. Dash Boost color
//
// It only changes the look, except for the Fire Jet: it is now built into the block, so its solid collider,
// its flame and its kill zone move down 0.5. No timing is touched.
// Each item first lists what it will create or change, and waits for your OK.
// Safe to run twice: parts already there are kept, and a material that already exists keeps YOUR values.
// The prefabs are found by name + script, so they can be moved to another folder.
public static class ElementoPrefabPolish
{
    private const string Menu = "Elemento/Prefab Polish/";

    private const string SlopeText =
        "CLIMB SLOPE (Slope_45 Climb)\n" +
        "+ child ArrowSign: 3 chevrons pointing up, sized from the slope\n" +
        "+ material M_ClimbArrow\n\n";

    private const string JetText =
        "FIRE JET (FireJet + its 4 variants)\n" +
        "~ Nozzle: sunk into the block, 1 x 0.5, level with the floor\n" +
        "~ Solid collider: moved down with it, so the ball rolls straight over\n" +
        "~ Flame and kill zone: start at floor level (they started 0.5 higher)\n" +
        "+ child Vent: the funnel and the 4 vents that heat up\n" +
        "- child Exhaust (the old pipe on top) is removed\n" +
        "~ M_FireJet_HeatOff, _HeatWarn, _HeatOn: use the JetVent shader\n\n";

    private const string DiamondText =
        "DIAMOND\n" +
        "+ child Core (small glowing ball) and child Shine (halo + sparkles)\n" +
        "+ materials M_Diamond_Core, M_Diamond_Shine\n\n";

    private const string AtomText =
        "ATOM\n" +
        "~ Rings and electrons: back to their original white material (M_Shape_Diamond)\n" +
        "~ Nucleus: white glowing ball\n" +
        "~ Collect effect: gets its own ring material back (it showed as a big square)\n" +
        "+ child Glow (soft white halo + wave) and child Mist (faint vapor), if missing\n" +
        "+ materials M_Atom_Nucleus, M_Atom_Glow, M_Atom_Mist (if they are still green, they turn white)\n\n";

    private const string BoostText =
        "DASH BOOST (DashBoost + its 4 variants)\n" +
        "~ Arrows: uses M_DashZone_Boost, no longer the material shared with Dash Hold\n" +
        "~ M_DashZone_Boost: amber gold (only if it is still the blue or the old orange)\n" +
        "~ FX_Boost inside DashBoost: amber gold (Dash Hold keeps its own)\n\n";

    // ------------------------------------------------------------------
    // MENUS
    // ------------------------------------------------------------------
    [MenuItem(Menu + "Do All 5", false, 0)]
    private static void DoAll()
    {
        if (!Ask(SlopeText + JetText + DiamondText + AtomText + BoostText)) return;

        var log = new List<string>();
        Slope(log);
        Jet(log);
        PolishDiamond(log);
        PolishAtom(log);
        Boost(log);
        Finish(log);
    }

    [MenuItem(Menu + "1. Climb Slope Arrow", false, 20)]
    private static void MenuSlope() { Run(SlopeText, Slope); }

    [MenuItem(Menu + "2. Fire Jet Exhaust", false, 21)]
    private static void MenuJet() { Run(JetText, Jet); }

    [MenuItem(Menu + "3. Diamond Shine", false, 22)]
    private static void MenuDiamond() { Run(DiamondText, PolishDiamond); }

    [MenuItem(Menu + "4. Atom White Glow", false, 23)]
    private static void MenuAtom() { Run(AtomText, PolishAtom); }

    [MenuItem(Menu + "5. Dash Boost Color", false, 24)]
    private static void MenuBoost() { Run(BoostText, Boost); }

    private static void Run(string text, System.Action<List<string>> work)
    {
        if (!Ask(text)) return;

        var log = new List<string>();
        work(log);
        Finish(log);
    }

    private static bool Ask(string text)
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Prefab Polish", "Stop Play mode first.", "OK");
            return false;
        }

        return EditorUtility.DisplayDialog("Prefab Polish",
            text + "(+ = created, ~ = changed, - = removed)\n" +
            "Prefabs cannot be undone with Ctrl+Z: commit in Git first if you want a way back.", "Do it", "Cancel");
    }

    private static void Finish(List<string> log)
    {
        AssetDatabase.SaveAssets();
        string text = string.Join("\n", log);
        Debug.Log("[Prefab Polish]\n" + text);
        EditorUtility.DisplayDialog("Prefab Polish", text, "OK");
    }

    // ------------------------------------------------------------------
    // 1. CLIMB SLOPE
    // ------------------------------------------------------------------
    private static void Slope(List<string> log)
    {
        Material arrow = MakeMaterial("M_ClimbArrow", "Elemento/ElevatorArrow", m =>
        {
            m.SetFloat("_FitSize", 1f);                              // values below = fractions of the quad
            m.SetColor("_Color", new Color(2.6f, 2f, 0.1f));
            m.SetColor("_HotColor", new Color(6f, 5.2f, 2.4f));
            m.SetFloat("_IdleLevel", 0.3f);
            m.SetFloat("_Count", 3f);
            m.SetFloat("_Spacing", 0.25f);
            m.SetFloat("_ArrowHeight", 0.76f);
            m.SetFloat("_Sharpness", 0.6f);
            m.SetFloat("_Thickness", 0.11f);
            m.SetFloat("_Speed", 1.2f);
            m.SetFloat("_GlowWidth", 0.035f);
            m.SetFloat("_GlowStrength", 0.4f);
            m.SetFloat("_PanelOpacity", 0f);
            m.SetFloat("_BorderWidth", 0f);
            m.renderQueue = 3001;                                    // always after the glass of the slope
        }, log);

        if (arrow == null) return;

        Edit<ClimbSlope>("Slope_45 Climb", log, (root, slope) =>
        {
            Transform sign = root.transform.Find("ArrowSign");

            if (sign == null)
                sign = NewPart(PrimitiveType.Quad, "ArrowSign", root.transform, Vector3.zero, Vector3.one, arrow).transform;

            // the chevrons point along the quad's red arrow: turn it to point up
            sign.localRotation = Quaternion.Euler(0f, 0f, 90f);
            slope.Sign = sign;
            slope.PlaceSign();
        });
    }

    // ------------------------------------------------------------------
    // 2. FIRE JET
    // ------------------------------------------------------------------
    private static void Jet(List<string> log)
    {
        Material body = MakeGrid("M_FireJet_Body", new Color(1.5f, 0.12f, 0.06f), new Color(0.035f, 0.03f, 0.04f), 0f, 0f, log);
        Material off = MakeVent("M_FireJet_HeatOff", new Color(0.9f, 0.1f, 0.03f), new Color(0.12f, 0.012f, 0.004f), 0f, 0f, log);
        Material warn = MakeVent("M_FireJet_HeatWarn", new Color(2.6f, 0.8f, 0.08f), new Color(1.3f, 0.28f, 0.02f), 0.6f, 16f, log);
        Material on = MakeVent("M_FireJet_HeatOn", new Color(4f, 2.4f, 0.7f), new Color(3.2f, 1.5f, 0.3f), 0.15f, 18f, log);

        if (body == null || off == null || warn == null || on == null) return;

        Edit<FireJet>("FireJet", log, (root, jet) =>
        {
            // The pivot stays on the floor surface, so the jets already placed in your levels do not move:
            // the picture goes DOWN into the block instead of standing on it.
            // The blocks are 2 deep: the housing is a hair bigger, so its front and top show on the block.
            Transform nozzle = root.transform.Find("Nozzle");

            if (nozzle == null)
                nozzle = NewPart(PrimitiveType.Cube, "Nozzle", root.transform, Vector3.zero, Vector3.one, body).transform;

            nozzle.localPosition = new Vector3(0f, -0.25f, 0f);
            nozzle.localScale = new Vector3(1f, 0.52f, 2.04f);
            nozzle.GetComponent<Renderer>().sharedMaterial = body;

            Transform old = root.transform.Find("Exhaust");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            Transform vent = root.transform.Find("Vent");

            if (vent == null)
                vent = NewPart(PrimitiveType.Quad, "Vent", root.transform, Vector3.zero, Vector3.one, off).transform;

            vent.localPosition = new Vector3(0f, -0.25f, -1.03f);
            vent.localScale = new Vector3(1f, 0.5f, 1f);

            // solid, but 0.02 under the floor: the ball always rolls on the block itself and never feels a seam
            BoxCollider solid = root.GetComponent<BoxCollider>();

            if (solid != null)
            {
                solid.center = new Vector3(0f, -0.25f, 0f);
                solid.size = new Vector3(1f, 0.46f, 1f);
            }

            jet.FlameStart = 0f;
            SitAtFloor(jet.Flame);
            SitAtFloor(jet.WarnEffect);

            // the kill zone box, for the Scene view (the script sets it again when the game starts)
            BoxCollider kill = jet.KillZone as BoxCollider;

            if (kill != null)
            {
                float length = jet.Height * jet.KillCoverage;
                kill.size = new Vector3(kill.size.x, length, kill.size.z);
                kill.center = new Vector3(kill.center.x, length * 0.5f - kill.transform.localPosition.y, kill.center.z);
            }

            jet.HeatParts = new[] { vent.GetComponent<Renderer>() };
            if (jet.HeatOff == null) jet.HeatOff = off;
            if (jet.HeatWarn == null) jet.HeatWarn = warn;
            if (jet.HeatOn == null) jet.HeatOn = on;
        });
    }

    private static void SitAtFloor(ParticleSystem system)
    {
        if (system == null) return;

        Vector3 position = system.transform.localPosition;
        system.transform.localPosition = new Vector3(position.x, 0f, position.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(system.transform);
    }

    // The heat materials. The first version used the block shader: those are switched to JetVent once, then your values are kept.
    private static Material MakeVent(string name, Color edge, Color fill, float pulseAmount, float pulseSpeed, List<string> log)
    {
        const string shaderName = "Elemento/JetVent";

        System.Action<Material> look = m =>
        {
            m.SetColor("_EdgeColor", edge);
            m.SetColor("_FillColor", fill);
            m.SetFloat("_LineWidth", 0.018f);
            m.SetFloat("_GlowWidth", 0.05f);
            m.SetFloat("_GlowStrength", 0.4f);
            m.SetFloat("_PulseAmount", pulseAmount);
            m.SetFloat("_PulseSpeed", pulseSpeed);
            m.renderQueue = 3000;
        };

        Shader shader = Shader.Find(shaderName);

        if (shader == null)
        {
            log.Add("! Shader '" + shaderName + "' was not found: the Fire Jet was skipped.");
            return null;
        }

        Material material = MakeMaterial(name, shaderName, look, log);

        if (material.shader != shader)
        {
            material.shader = shader;
            look(material);
            EditorUtility.SetDirty(material);
            log.Add("~ " + name + ": now uses JetVent.");
        }

        return material;
    }

    // ------------------------------------------------------------------
    // 3. DIAMOND
    // ------------------------------------------------------------------
    private static void PolishDiamond(List<string> log)
    {
        Material core = MakeMaterial("M_Diamond_Core", "Elemento/OrbCore", m =>
        {
            m.SetColor("_CoreColor", new Color(0.7f, 1.9f, 2.6f));
            m.SetColor("_RimColor", new Color(2.4f, 3.2f, 3.6f));
            m.SetFloat("_SwirlAmount", 0.3f);
            m.SetFloat("_PulseAmount", 0.2f);
            m.SetFloat("_PulseSpeed", 3f);
        }, log);

        Material shine = MakeMaterial("M_Diamond_Shine", "Elemento/PickupGlow", m =>
        {
            m.SetColor("_HaloColor", new Color(0.5f, 1.6f, 2.2f));
            m.SetFloat("_HaloStrength", 0.3f);
            m.SetFloat("_HaloSize", 0.85f);
            m.SetColor("_SparkColor", new Color(4f, 5f, 6f));
            m.SetFloat("_SparkStrength", 1f);
            m.SetFloat("_SparkCount", 3f);
            m.SetFloat("_SparkRate", 0.6f);
            m.SetFloat("_SparkSize", 0.75f);
            m.SetFloat("_SparkAreaX", 0.33f);
            m.SetFloat("_SparkAreaY", 0.52f);
        }, log);

        if (core == null || shine == null) return;

        Edit<Diamond>("Diamond", log, (root, diamond) =>
        {
            if (root.transform.Find("Core") == null)
                NewPart(PrimitiveType.Sphere, "Core", root.transform, Vector3.zero, Vector3.one * 0.2f, core);

            if (root.transform.Find("Shine") == null)
                NewPart(PrimitiveType.Quad, "Shine", root.transform, Vector3.zero, new Vector3(2f, 2f, 1f), shine);
        });
    }

    // ------------------------------------------------------------------
    // 4. ATOM
    // ------------------------------------------------------------------
    private static void PolishAtom(List<string> log)
    {
        Material nucleus = MakeWhite("M_Atom_Nucleus", "Elemento/OrbCore", "_CoreColor", m =>
        {
            m.SetColor("_CoreColor", new Color(2f, 2.3f, 2.5f));
            m.SetColor("_RimColor", new Color(3.2f, 3.6f, 3.8f));
            m.SetFloat("_SwirlAmount", 0.4f);
            m.SetFloat("_SwirlSpeed", 2.5f);
            m.SetFloat("_PulseAmount", 0.25f);
            m.SetFloat("_PulseSpeed", 5f);
        }, log);

        Material glow = MakeWhite("M_Atom_Glow", "Elemento/PickupGlow", "_HaloColor", m =>
        {
            m.SetColor("_HaloColor", new Color(1.2f, 1.45f, 1.6f));
            m.SetFloat("_HaloStrength", 0.3f);
            m.SetFloat("_HaloSize", 0.9f);
            m.SetFloat("_PulseAmount", 0.35f);
            m.SetFloat("_PulseSpeed", 3f);
            m.SetFloat("_Flicker", 0.35f);
            m.SetColor("_WaveColor", new Color(1.4f, 1.7f, 1.9f));
            m.SetFloat("_WaveStrength", 0.5f);
            m.SetFloat("_WaveSpeed", 0.6f);
            m.SetFloat("_WaveRadius", 1f);
            m.SetFloat("_WaveWidth", 0.04f);
            m.SetFloat("_SparkStrength", 0f);
            m.SetFloat("_Forward", 0f);                              // stays behind the front of the nucleus
        }, log);

        Material mist = MakeWhite("M_Atom_Mist", "Elemento/OrbMist", "_Tint", m =>
        {
            m.SetColor("_Tint", new Color(0.85f, 0.95f, 1f));
            m.SetFloat("_Strength", 0.3f);
            m.SetFloat("_RiseSpeed", 0.45f);
        }, log);

        Material shell = FindMaterial("M_Shape_Diamond");            // the original material of the atom

        if (shell == null) log.Add("! M_Shape_Diamond was not found: the atom was skipped.");
        if (nucleus == null || shell == null || glow == null || mist == null) return;

        Edit<Atom>("Atom", log, (root, atom) =>
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                // The collect effect also has a part called "Ring": it is a particle and must keep its own material (P_Ring).
                // An earlier version of this tool painted it with the atom's material (= a big square): put the original back.
                if (r is ParticleSystemRenderer)
                {
                    Renderer source = PrefabUtility.GetCorrespondingObjectFromSource(r);

                    if (source != null && r.sharedMaterial != source.sharedMaterial)
                    {
                        r.sharedMaterial = source.sharedMaterial;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                        log.Add("~ Atom collect effect: '" + r.name + "' has its own material back.");
                    }

                    continue;
                }

                if (r.name == "Nucleus") r.sharedMaterial = nucleus;
                else if (r.name == "Ring" || r.name == "Electron") r.sharedMaterial = shell;
            }

            if (root.transform.Find("Glow") == null)
                NewPart(PrimitiveType.Quad, "Glow", root.transform, Vector3.zero, new Vector3(2.4f, 2.4f, 1f), glow);

            // the bottom edge of the vapor sits at the middle of the atom
            if (root.transform.Find("Mist") == null)
                NewPart(PrimitiveType.Quad, "Mist", root.transform, new Vector3(0f, 0.55f, 0.06f), new Vector3(1f, 1.2f, 1f), mist);
        });
    }

    // Makes the material, or repaints it once if it is still the green of the first version. Your own white values are kept.
    private static Material MakeWhite(string name, string shaderName, string colorName, System.Action<Material> look, List<string> log)
    {
        Material material = MakeMaterial(name, shaderName, look, log);

        if (material == null) return null;

        Color now = material.GetColor(colorName);

        if (now.g > now.b * 3f)
        {
            look(material);
            EditorUtility.SetDirty(material);
            log.Add("~ " + name + ": green to white.");
        }

        return material;
    }

    // ------------------------------------------------------------------
    // 5. DASH BOOST
    // ------------------------------------------------------------------
    private static void Boost(List<string> log)
    {
        Material boost = MakeMaterial("M_DashZone_Boost", "Elemento/DashZone", BoostLook, log);

        if (boost == null) return;

        // still the old framed orange, or the blue of the first version? Restyle it once. After that your own values are kept.
        Color now = boost.GetColor("_Color");

        if (now.b > now.r || boost.GetFloat("_FrameWidth") > 0f)
        {
            BoostLook(boost);
            EditorUtility.SetDirty(boost);
            log.Add("~ M_DashZone_Boost: now amber gold.");
        }

        Edit<DashZone>("DashBoost", log, (root, zone) =>
        {
            if (zone.Arrows != null)
                zone.Arrows.GetComponent<Renderer>().sharedMaterial = boost;

            if (zone.BoostEffect == null) return;

            foreach (ParticleSystem system in zone.BoostEffect.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = system.main;
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.15f), new Color(1f, 0.92f, 0.6f));

                // white keeps the start color, only the alpha fades
                Gradient fade = new Gradient();
                fade.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(0f, 1f) });

                ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
                color.enabled = true;
                color.color = new ParticleSystem.MinMaxGradient(fade);

                // FX_Boost is a prefab inside this prefab: without this line Unity forgets the change
                PrefabUtility.RecordPrefabInstancePropertyModifications(system);
            }
        });
    }

    // Fast, thin and OPEN (no frame): a stream you run through. Dash Hold keeps its slow orange framed box.
    private static void BoostLook(Material m)
    {
        m.SetColor("_Color", new Color(3f, 1.75f, 0.12f));
        m.SetColor("_HotColor", new Color(6f, 5f, 2.2f));
        m.SetColor("_TailColor", new Color(1.7f, 0.6f, 0.03f));
        m.SetColor("_FrameColor", new Color(0f, 0f, 0f));
        m.SetFloat("_FrameWidth", 0f);
        m.SetFloat("_Spacing", 1.4f);
        m.SetFloat("_Sharpness", 1.5f);
        m.SetFloat("_Thickness", 0.1f);
        m.SetFloat("_Speed", 3.5f);
        m.SetFloat("_TailLength", 0.16f);
        m.SetFloat("_TailStrength", 0.6f);
        m.SetFloat("_StreakStrength", 1.3f);
        m.SetFloat("_StreakSpacing", 0.22f);
        m.SetFloat("_GlowWidth", 0.1f);
        m.SetFloat("_GlowStrength", 0.5f);
        m.SetFloat("_FadeLength", 0.8f);
        m.SetFloat("_Fill", 0f);
    }

    // ------------------------------------------------------------------
    // SNAP THE FIRE JETS OF THE OPEN LEVEL
    // ------------------------------------------------------------------
    // The jet built into a block only looks right when its pivot is exactly on the surface of that block.
    // This looks under every jet of the open scene, lists the ones that are off, and moves them after your OK.
    [MenuItem(Menu + "Snap Fire Jets To Blocks (open level)", false, 40)]
    private static void SnapJets()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Snap Fire Jets", "Stop Play mode first.", "OK");
            return;
        }

        const float reach = 0.6f;       // a jet further than this from a block is left alone

        Physics.SyncTransforms();

        var jets = new List<Transform>();
        var moves = new List<float>();
        int good = 0;
        string lines = "";
        string lonely = "";

        foreach (FireJet jet in Object.FindObjectsByType<FireJet>(FindObjectsSortMode.None))
        {
            Transform t = jet.transform;
            float nearest = float.MaxValue;

            // from a bit in front of the jet, straight back toward the block behind it
            foreach (RaycastHit hit in Physics.RaycastAll(t.position + t.up * reach, -t.up, reach * 2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<FireJet>() != null) continue;     // its own box, or another jet
                nearest = Mathf.Min(nearest, hit.distance);
            }

            string where = "(" + t.position.x.ToString("0.##") + ", " + t.position.y.ToString("0.##") + ")  ";

            if (nearest == float.MaxValue)
            {
                lonely += where;
                continue;
            }

            float move = reach - nearest;       // + = out of the block, - = toward the block

            if (Mathf.Abs(move) < 0.01f)
            {
                good++;
                continue;
            }

            jets.Add(t);
            moves.Add(move);
            if (jets.Count <= 12) lines += where + "moves " + move.ToString("0.00") + "\n";
        }

        if (jets.Count > 12) lines += "... and " + (jets.Count - 12) + " more\n";

        string text = good + " jet(s) already on a block.\n" + jets.Count + " to move:\n" + lines;
        if (lonely.Length > 0) text += "\nNo block found next to these, check them by hand:\n" + lonely;

        if (jets.Count == 0)
        {
            EditorUtility.DisplayDialog("Snap Fire Jets", text, "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Snap Fire Jets", text + "\n\nCtrl+Z brings them back.", "Move them", "Cancel")) return;

        Undo.SetCurrentGroupName("Snap Fire Jets");
        int group = Undo.GetCurrentGroup();

        for (int i = 0; i < jets.Count; i++)
        {
            Undo.RecordObject(jets[i], "Snap Fire Jet");
            jets[i].position += jets[i].up * moves[i];
            PrefabUtility.RecordPrefabInstancePropertyModifications(jets[i]);
        }

        Undo.CollapseUndoOperations(group);
        Debug.Log("[Snap Fire Jets] " + jets.Count + " moved. No block found: " + (lonely.Length > 0 ? lonely : "none"));
    }

    // ------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------
    // Opens the prefab, runs the change, saves it. Every copy placed in your levels follows.
    private static void Edit<T>(string prefabName, List<string> log, System.Action<GameObject, T> change) where T : Component
    {
        string path = FindPrefab<T>(prefabName);

        if (path == null)
        {
            log.Add("! Prefab '" + prefabName + "' with the script " + typeof(T).Name + " was not found: skipped.");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);

        try
        {
            change(root, root.GetComponent<T>());
            PrefabUtility.SaveAsPrefabAsset(root, path);
            log.Add("OK  " + prefabName);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // Exact name + the script on its root (the name alone could find an old copy)
    private static string FindPrefab<T>(string prefabName) where T : Component
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            if (System.IO.Path.GetFileNameWithoutExtension(path) != prefabName) continue;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (prefab != null && prefab.GetComponent<T>() != null)
                return path;
        }

        return null;
    }

    // A picture part: no collider, no shadows
    private static GameObject NewPart(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.layer = parent.gameObject.layer;

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sharedMaterial = material;
        return go;
    }

    // Solid block look (same shader and settings as the ground), with its own colors
    private static Material MakeGrid(string name, Color edge, Color fill, float pulseAmount, float pulseSpeed, List<string> log)
    {
        return MakeMaterial(name, "Elemento/NeonGrid", m =>
        {
            m.SetColor("_EdgeColor", edge);
            m.SetColor("_FillColor", fill);
            m.SetFloat("_GridAmount", 0f);
            m.SetFloat("_EdgeWidth", 0.02f);
            m.SetFloat("_CoreWhite", 0.2f);
            m.SetFloat("_GlowWidth", 0.08f);
            m.SetFloat("_GlowStrength", 0.35f);
            m.SetFloat("_TopBoost", 1.1f);
            m.SetFloat("_PulseAmount", pulseAmount);
            m.SetFloat("_PulseSpeed", pulseSpeed);

            // solid: hides what is behind it
            m.SetFloat("_SrcBlend", 1f);
            m.SetFloat("_DstBlend", 0f);
            m.SetFloat("_ZWrite", 1f);
            m.SetFloat("_Cull", 2f);
            m.renderQueue = 2000;
        }, log);
    }

    // The material called "name". Created next to M_Shape_Diamond when missing. An existing one is returned untouched.
    private static Material MakeMaterial(string name, string shaderName, System.Action<Material> look, List<string> log)
    {
        Material existing = FindMaterial(name);

        if (existing != null) return existing;

        Shader shader = Shader.Find(shaderName);

        if (shader == null)
        {
            log.Add("! Shader '" + shaderName + "' was not found: " + name + " was not made and this item was skipped.");
            return null;
        }

        Material neighbour = FindMaterial("M_Shape_Diamond");
        string folder = neighbour != null
            ? System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(neighbour)).Replace('\\', '/')
            : "Assets";

        Material material = new Material(shader);
        look(material);
        AssetDatabase.CreateAsset(material, folder + "/" + name + ".mat");
        log.Add("+ " + name);
        return material;
    }

    private static Material FindMaterial(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Material"))
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));

            if (material != null && material.name == name)
                return material;
        }

        return null;
    }
}