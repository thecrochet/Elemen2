#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Dresses any Elemento level scene with deep layered machine-city backgrounds under a single PROPS root:
//   PROPS/Far, PROPS/Mid, PROPS/Frame, PROPS/FG, PROPS/Floor, PROPS/Atmosphere.
// Window: Elemento > Props > Dress Active Level (LevelDresserWindow.cs).
//
// RUN IT AGAIN after the layout changed: it reads the level again (start, goal, hazards, diamonds, platforms, KillY)
// and places everything from zero.
//   KEPT:     PROPS/Manual. Drag the props you placed or tuned by hand in there and no re-dress touches them.
//   REPLACED: every other child of PROPS.
// Never touches gameplay objects. One Ctrl+Z brings the old props back.
//
// LOOK: every level has its own theme and seed (AllSpecs). A level that is not in the list (a new W2_L03...) gets an
// automatic theme from its world and number, so neighbours differ. "New look" only changes the variation number.
public static class LevelDresser
{
    public const string PropsPrefabsDir = "Assets/Prefabs/Props";
    public const string PalettePath = "Assets/Data/Props/PropWorldPalette.asset";
    public const int HardPropCap = 45;
    public const string RootName = "PROPS";
    public const string ManualGroup = "Manual";

    public struct LevelThemeSpec
    {
        public string SceneName;
        public PropWorld World;
        public string ThemeName;
        public int Seed;
        public string LandmarkPrefab;
        public string[] FarPool;
        public string[] MidPool;
        public string[] FramePool;
        public string[] FgPool;
        public string[] AnimatedPool;
        public int TargetFar;
        public int TargetMid;
        public int TargetFrame;
        public int TargetFg;
        public int TargetFloor;
    }

    // Per-level plan from AI_CONTEXT/DRESSING_PLAN.md (no two neighbours share a theme; >= 5 themes in W1).
    public static readonly LevelThemeSpec[] AllSpecs =
    {
        new LevelThemeSpec {
            SceneName = "W1_L01", World = PropWorld.Fire, ThemeName = "Chip Field", Seed = 101,
            LandmarkPrefab = "BG_ChipMonolith",
            FarPool = new[] { "BG_ChipMonolith", "BG_ChipMonolith_B", "BG_RAMStick_Tower", "BG_CapacitorPillar", "BG_HeatsinkWall", "BG_QFPChip" },
            MidPool = new[] { "BG_QFPChip", "BG_ServerRack_Tall", "BG_CircuitBoard_Panel_A", "BG_ServerRack_Wide" },
            FramePool = new[] { "BG_SupportBeam", "BG_TrussPillar" },
            FgPool = new[] { "BG_QFPChip" },
            AnimatedPool = new[] { "BG_ServerTower_LED_A", "BG_DataPyramid_L" },
            TargetFar = 10, TargetMid = 5, TargetFrame = 2, TargetFg = 1, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L02", World = PropWorld.Fire, ThemeName = "Server City", Seed = 102,
            LandmarkPrefab = "BG_ServerTower_LED_B",
            FarPool = new[] { "BG_ServerTower_Cluster_A", "BG_ServerTower_Cluster_B", "BG_RAMStick_Tower", "BG_ChipMonolith_B", "BG_HeatsinkWall" },
            MidPool = new[] { "BG_ServerRack_Tall", "BG_ServerRack_Wide", "BG_CircuitBoard_Panel_B", "BG_Resistor" },
            FramePool = new[] { "BG_SupportBeam_B", "BG_TrussPillar" },
            FgPool = new[] { "BG_RAMStick_Tower", "FG_HeatsinkCorner" },
            AnimatedPool = new[] { "BG_ServerTower_LED_A", "BG_ServerTower_LED_B", "BG_LEDRow_B" },
            TargetFar = 10, TargetMid = 5, TargetFrame = 1, TargetFg = 2, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L03", World = PropWorld.Fire, ThemeName = "Thermal Refinery", Seed = 103,
            LandmarkPrefab = "BG_Heatsink_Fins",
            FarPool = new[] { "BG_Heatsink_Fins", "BG_HeatsinkWall", "BG_CapacitorPillar", "BG_ChipMonolith", "BG_ServerTower_Cluster_A" },
            MidPool = new[] { "BG_ThermalPipe_Vertical", "BG_Resistor_B", "BG_Conduit_Bundle_A", "BG_ServerRack_Tall" },
            FramePool = new[] { "BG_WarningBar_Frame", "BG_SupportBeam" },
            FgPool = new[] { "FG_HeatsinkCorner_B", "BG_QFPChip" },
            AnimatedPool = new[] { "BG_ServerTower_LED_B", "BG_ServerTower_LED_A" },
            TargetFar = 12, TargetMid = 6, TargetFrame = 2, TargetFg = 2, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L04", World = PropWorld.Fire, ThemeName = "Power Plant", Seed = 104,
            LandmarkPrefab = "BG_CapacitorPillar",
            FarPool = new[] { "BG_CapacitorPillar", "BG_ServerTower_Cluster_B", "BG_Heatsink_Fins", "BG_RAMStick_Tower", "BG_ChipMonolith_B" },
            MidPool = new[] { "BG_InductorRing_B", "BG_Resistor_B", "BG_ThermalPipe_Vertical", "BG_Conduit_Bundle_B" },
            FramePool = new[] { "BG_TrussPillar_B", "BG_WarningBar_Frame" },
            FgPool = new[] { "FG_CapacitorEdge", "BG_RAMStick_Tower" },
            AnimatedPool = new[] { "BG_ServerTower_LED_B", "BG_ElementVein_A" },
            TargetFar = 11, TargetMid = 5, TargetFrame = 2, TargetFg = 2, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L05", World = PropWorld.Fire, ThemeName = "Cooling Hall", Seed = 105,
            LandmarkPrefab = "BG_HeatsinkWall",
            FarPool = new[] { "BG_HeatsinkWall", "BG_Heatsink_Fins", "BG_RAMStick_Tower", "BG_CapacitorPillar", "BG_ChipMonolith" },
            MidPool = new[] { "BG_VentGrate_Slats", "BG_ServerRack_Wide", "BG_CircuitBoard_Panel_A", "BG_QFPChip" },
            FramePool = new[] { "BG_SupportBeam_B", "BG_TrussPillar" },
            FgPool = new[] { "FG_HeatsinkCorner", "BG_QFPChip" },
            AnimatedPool = new[] { "BG_FloatingRack_Open", "BG_ServerTower_LED_A", "BG_LEDRow_B" },
            TargetFar = 13, TargetMid = 6, TargetFrame = 2, TargetFg = 2, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L06", World = PropWorld.Fire, ThemeName = "Data Spire", Seed = 106,
            LandmarkPrefab = "BG_RAMStick_Tower",
            FarPool = new[] { "BG_RAMStick_Tower", "BG_PyramidStack_B", "BG_ChipMonolith", "BG_ServerTower_Cluster_A", "BG_PyramidCluster_B" },
            MidPool = new[] { "BG_ServerRack_Tall", "BG_CircuitTrace_Wall", "BG_ThermalPipe_Vertical", "BG_QFPChip" },
            FramePool = new[] { "BG_TrussPillar_B", "BG_SupportBeam" },
            FgPool = new[] { "BG_RAMStick_Tower", "FG_CornerBracket" },
            AnimatedPool = new[] { "BG_DataPyramid_L", "BG_DataPyramid_M", "BG_ServerTower_LED_A" },
            TargetFar = 10, TargetMid = 5, TargetFrame = 2, TargetFg = 1, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L07", World = PropWorld.Fire, ThemeName = "Circuit Shaft", Seed = 107,
            LandmarkPrefab = "BG_ServerTower_Cluster_B",
            FarPool = new[] { "BG_ServerTower_Cluster_B", "BG_ChipMonolith", "BG_Heatsink_Fins", "BG_CapacitorPillar", "BG_RAMStick_Tower" },
            MidPool = new[] { "BG_CircuitBoard_Panel_B", "BG_ServerRack_Tall", "BG_Conduit_Bundle_A", "BG_InductorRing" },
            FramePool = new[] { "BG_TrussPillar_B", "BG_WarningBar_Frame" },
            FgPool = new[] { "BG_QFPChip", "FG_ChassisPost" },
            AnimatedPool = new[] { "BG_ServerTower_LED_B", "BG_ChipPedestal_A" },
            TargetFar = 12, TargetMid = 6, TargetFrame = 2, TargetFg = 1, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L08", World = PropWorld.Fire, ThemeName = "Data Storm", Seed = 108,
            LandmarkPrefab = "BG_FloatingWireCube_Nested",
            FarPool = new[] { "BG_PyramidCluster_B", "BG_PyramidStack_A", "BG_ChipMonolith_B", "BG_RAMStick_Tower", "BG_ServerTower_Cluster_A" },
            MidPool = new[] { "BG_CircuitTrace_Wall", "BG_QFPChip", "BG_ElementVein_A", "BG_ServerRack_Wide" },
            FramePool = new[] { "BG_SupportBeam", "BG_TrussPillar" },
            FgPool = new[] { "BG_QFPChip", "FG_HeatsinkCorner" },
            AnimatedPool = new[] { "BG_FloatingWireCube_L", "BG_FloatingWireCube_Nested", "BG_DataPyramid_M" },
            TargetFar = 11, TargetMid = 5, TargetFrame = 2, TargetFg = 1, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L09", World = PropWorld.Fire, ThemeName = "Motherboard Bay", Seed = 109,
            LandmarkPrefab = "BG_ChipPedestal_B",
            FarPool = new[] { "BG_ChipMonolith", "BG_ChipMonolith_B", "BG_CapacitorPillar", "BG_RAMStick_Tower", "BG_HeatsinkWall" },
            MidPool = new[] { "BG_QFPChip", "BG_CircuitBoard_Panel_B", "BG_Resistor_B", "BG_InductorRing_B" },
            FramePool = new[] { "BG_SupportBeam_B", "BG_TrussPillar" },
            FgPool = new[] { "BG_QFPChip", "BG_RAMStick_Tower" },
            AnimatedPool = new[] { "BG_ChipPedestal_A", "BG_ChipPedestal_B", "BG_LEDRow_B" },
            TargetFar = 11, TargetMid = 6, TargetFrame = 2, TargetFg = 2, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L10", World = PropWorld.Fire, ThemeName = "Overclock Highway", Seed = 110,
            LandmarkPrefab = "BG_DataPyramid_L",
            FarPool = new[] { "BG_HeatsinkWall", "BG_ServerTower_Cluster_B", "BG_RAMStick_Tower", "BG_CapacitorPillar", "BG_ChipMonolith", "BG_Heatsink_Fins" },
            MidPool = new[] { "BG_Conduit_Bundle_B", "BG_RibbonCable_Bundle", "BG_ServerRack_Tall", "BG_QFPChip", "BG_CircuitBoard_Panel_A" },
            FramePool = new[] { "BG_SupportBeam_B", "BG_TrussPillar_B" },
            FgPool = new[] { "BG_RAMStick_Tower", "FG_CapacitorEdge" },
            AnimatedPool = new[] { "BG_ServerTower_LED_B", "BG_FloatingWireCube_L", "BG_ServerTower_LED_A" },
            TargetFar = 16, TargetMid = 8, TargetFrame = 2, TargetFg = 2, TargetFloor = 2
        },
        new LevelThemeSpec {
            SceneName = "W1_L11", World = PropWorld.Fire, ThemeName = "Broken Core", Seed = 111,
            LandmarkPrefab = "BG_NestedHypercube",
            FarPool = new[] { "BG_InvertedTower", "BG_CoreBus_Radiator", "BG_ChipMonolith", "BG_ServerTower_Cluster_A", "BG_CapacitorPillar" },
            MidPool = new[] { "BG_ElementVein_B", "BG_GlitchFrame_Wire", "BG_CircuitBoard_Panel_B", "BG_ServerRack_Tall" },
            FramePool = new[] { "BG_WarningBar_Frame", "BG_TrussPillar" },
            FgPool = new[] { "BG_QFPChip", "FG_HeatsinkCorner_B" },
            AnimatedPool = new[] { "BG_NestedHypercube", "BG_FloatingWireCube_L", "BG_ServerTower_LED_A" },
            TargetFar = 14, TargetMid = 7, TargetFrame = 2, TargetFg = 2, TargetFloor = 2
        },
        new LevelThemeSpec {
            SceneName = "W1_L12", World = PropWorld.Fire, ThemeName = "Heatsink Canyon", Seed = 112,
            LandmarkPrefab = "BG_Heatsink_Fins",
            FarPool = new[] { "BG_Heatsink_Fins", "BG_HeatsinkWall", "BG_ChipMonolith", "BG_RAMStick_Tower", "BG_ServerTower_Cluster_B" },
            MidPool = new[] { "BG_ThermalPipe_Vertical", "BG_Conduit_Bundle_A", "BG_Resistor_B", "BG_ServerRack_Wide" },
            FramePool = new[] { "BG_WarningBar_Frame", "BG_SupportBeam_B" },
            FgPool = new[] { "FG_HeatsinkCorner_B", "BG_RAMStick_Tower" },
            AnimatedPool = new[] { "BG_ServerTower_LED_A", "BG_ServerTower_LED_B" },
            TargetFar = 14, TargetMid = 7, TargetFrame = 2, TargetFg = 2, TargetFloor = 2
        },
        new LevelThemeSpec {
            SceneName = "W1_L13", World = PropWorld.Fire, ThemeName = "Server Metropolis", Seed = 113,
            LandmarkPrefab = "BG_ServerTower_LED_B",
            FarPool = new[] { "BG_ServerTower_Cluster_B", "BG_ServerTower_Cluster_A", "BG_RAMStick_Tower", "BG_ChipMonolith", "BG_CapacitorPillar" },
            MidPool = new[] { "BG_ServerRack_Tall", "BG_ServerRack_Wide", "BG_CircuitBoard_Panel_B", "BG_Conduit_Bundle_B" },
            FramePool = new[] { "BG_SupportBeam_B", "BG_TrussPillar_B" },
            FgPool = new[] { "BG_RAMStick_Tower", "BG_QFPChip" },
            AnimatedPool = new[] { "BG_ServerTower_LED_B", "BG_ServerTower_LED_A", "BG_LEDRow_B" },
            TargetFar = 15, TargetMid = 7, TargetFrame = 2, TargetFg = 2, TargetFloor = 2
        },
        new LevelThemeSpec {
            SceneName = "W1_L14", World = PropWorld.Fire, ThemeName = "Capacitor Citadel", Seed = 114,
            LandmarkPrefab = "BG_CapacitorPillar",
            FarPool = new[] { "BG_CapacitorPillar", "BG_ChipMonolith", "BG_Heatsink_Fins", "BG_ServerTower_Cluster_B", "BG_PyramidStack_B" },
            MidPool = new[] { "BG_InductorRing_B", "BG_ThermalPipe_Vertical", "BG_QFPChip", "BG_CircuitBoard_Panel_A" },
            FramePool = new[] { "BG_WarningBar_Frame", "BG_TrussPillar_B" },
            FgPool = new[] { "FG_CapacitorEdge_B", "BG_QFPChip" },
            AnimatedPool = new[] { "BG_ElementVein_A", "BG_FloatingWireCube_M", "BG_ServerTower_LED_A" },
            TargetFar = 13, TargetMid = 6, TargetFrame = 2, TargetFg = 2, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L15", World = PropWorld.Fire, ThemeName = "Furnace Foundry", Seed = 115,
            LandmarkPrefab = "BG_ChipMonolith",
            FarPool = new[] { "BG_ChipMonolith", "BG_Heatsink_Fins", "BG_ServerTower_Cluster_B", "BG_CapacitorPillar", "BG_CoreBus_Radiator" },
            MidPool = new[] { "BG_Conduit_Bundle_A", "BG_ThermalPipe_Vertical", "BG_ElementVein_B", "BG_ServerRack_Tall" },
            FramePool = new[] { "BG_WarningBar_Frame", "BG_SupportBeam_B" },
            FgPool = new[] { "BG_QFPChip", "FG_HeatsinkCorner_B" },
            AnimatedPool = new[] { "BG_ChipPedestal_B", "BG_ServerTower_LED_B", "BG_DataPyramid_L" },
            TargetFar = 14, TargetMid = 7, TargetFrame = 2, TargetFg = 2, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W1_L16", World = PropWorld.Fire, ThemeName = "Overheat Megacity", Seed = 116,
            LandmarkPrefab = "BG_CoreBus_Radiator",
            FarPool = new[] { "BG_ServerTower_Cluster_B", "BG_ChipMonolith", "BG_Heatsink_Fins", "BG_CapacitorPillar", "BG_RAMStick_Tower", "BG_HeatsinkWall" },
            MidPool = new[] { "BG_CircuitBoard_Panel_B", "BG_ThermalPipe_Vertical", "BG_QFPChip", "BG_ServerRack_Tall", "BG_Conduit_Bundle_B" },
            FramePool = new[] { "BG_SupportBeam_B", "BG_TrussPillar_B", "BG_WarningBar_Frame" },
            FgPool = new[] { "BG_QFPChip", "BG_RAMStick_Tower" },
            AnimatedPool = new[] { "BG_ServerTower_LED_B", "BG_FloatingWireCube_Nested", "BG_ServerTower_LED_A" },
            TargetFar = 22, TargetMid = 12, TargetFrame = 3, TargetFg = 2, TargetFloor = 2
        },
        new LevelThemeSpec {
            SceneName = "W2_L05", World = PropWorld.Earth, ThemeName = "Storage Fortress", Seed = 205,
            LandmarkPrefab = "BG_DrivePlatter_Ring",
            FarPool = new[] { "BG_HeavyMonolith_Stack", "BG_DrivePlatter_Ring", "BG_Pillar_Cracked", "BG_ServerTower_Cluster_B", "BG_ChipMonolith" },
            MidPool = new[] { "BG_ServerRack_Tall", "BG_QFPChip", "BG_CircuitBoard_Panel_B", "BG_InductorRing_B" },
            FramePool = new[] { "BG_SecurityGate_Frame", "BG_TrussPillar_B" },
            FgPool = new[] { "BG_QFPChip", "FG_HeatsinkCorner_B" },
            AnimatedPool = new[] { "BG_ServerTower_LED_B", "BG_ChipPedestal_B", "BG_FloatingWireCube_L" },
            TargetFar = 12, TargetMid = 6, TargetFrame = 2, TargetFg = 2, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W3_L01", World = PropWorld.Air, ThemeName = "Turbine Skyway", Seed = 301,
            LandmarkPrefab = "BG_CoolingFan_BladeHub",
            FarPool = new[] { "BG_CoolingFan_BladeHub", "BG_RAMStick_Tower", "BG_HeatsinkWall", "BG_PyramidStack_B", "BG_ServerTower_Cluster_A" },
            MidPool = new[] { "BG_VentGrate_Slats", "BG_AirflowStream", "BG_FloatingRack_Open", "BG_CircuitBoard_Panel_A", "BG_QFPChip" },
            FramePool = new[] { "BG_SupportBeam_B", "BG_TrussPillar_B" },
            FgPool = new[] { "BG_RAMStick_Tower", "FG_CornerBracket" },
            AnimatedPool = new[] { "BG_CoolingFan_BladeHub", "BG_CPUFan_Giant", "BG_FloatingRack_Open", "BG_DataPyramid_L", "BG_FloatingWireCube_Nested" },
            TargetFar = 14, TargetMid = 7, TargetFrame = 2, TargetFg = 2, TargetFloor = 1
        },
        new LevelThemeSpec {
            SceneName = "W4_L01", World = PropWorld.Water, ThemeName = "Cryo Coolant Vault", Seed = 401,
            LandmarkPrefab = "BG_CoolantTank_Column",
            FarPool = new[] { "BG_CoolantTank_Column", "BG_CapacitorPillar", "BG_ServerTower_Cluster_B", "BG_ChipMonolith", "BG_RAMStick_Tower" },
            MidPool = new[] { "BG_Cascade_Strip", "BG_CoolantPipe_Bend", "BG_FrostCrystal_Slab", "BG_ServerRack_Tall", "BG_CircuitBoard_Panel_B" },
            FramePool = new[] { "BG_SupportBeam_B", "BG_TrussPillar_B" },
            FgPool = new[] { "BG_QFPChip", "FG_CapacitorEdge" },
            AnimatedPool = new[] { "BG_ServerTower_LED_B", "BG_DataPyramid_M", "BG_FloatingWireCube_L" },
            TargetFar = 14, TargetMid = 7, TargetFrame = 2, TargetFg = 2, TargetFloor = 2
        }
    };

    // ---------- per-level options (saved on this computer; the window edits them) ----------

    private static string Key(string scene, string what) { return "Elemento.Dress." + scene + "." + what; }

    // 1 = the planned amount, 0.5 = half, 1.5 = fuller (never more than HardPropCap props)
    public static float GetDensity(string scene) { return EditorPrefs.GetFloat(Key(scene, "Density"), 1f); }
    public static void SetDensity(string scene, float v) { EditorPrefs.SetFloat(Key(scene, "Density"), Mathf.Clamp(v, 0.4f, 1.5f)); }

    // -1 = the planned amount, otherwise 0..2 blurred foreground props
    public static int GetForeground(string scene) { return EditorPrefs.GetInt(Key(scene, "Foreground"), -1); }
    public static void SetForeground(string scene, int v) { EditorPrefs.SetInt(Key(scene, "Foreground"), Mathf.Clamp(v, -1, 2)); }

    // Real depth-of-field blur. Off by default (web build). Foreground props are dark and soft-edged without it.
    public static bool GetBlur(string scene) { return EditorPrefs.GetBool(Key(scene, "Blur"), false); }
    public static void SetBlur(string scene, bool v) { EditorPrefs.SetBool(Key(scene, "Blur"), v); }

    // 0 = the original look. Each number is another arrangement of the same theme.
    public static int GetVariation(string scene) { return EditorPrefs.GetInt(Key(scene, "Variation"), 0); }
    public static void SetVariation(string scene, int v) { EditorPrefs.SetInt(Key(scene, "Variation"), Mathf.Max(0, v)); }

    // ---------- re-dress / remove ----------

    // Props that a re-dress would delete (everything under PROPS outside Manual), and the ones it keeps.
    public static void CountProps(Scene sc, out int generated, out int manual)
    {
        generated = 0;
        manual = 0;
        foreach (GameObject root in sc.GetRootGameObjects())
        {
            if (root.name != RootName) continue;
            foreach (Transform child in root.transform)
            {
                int n = 0;
                foreach (Transform t in child.GetComponentsInChildren<Transform>(true))
                    if (PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) n++;
                if (child.name == ManualGroup) manual += n;
                else generated += n;
            }
        }
    }

    // Removes the generated props, keeps PROPS/Manual. Does not save.
    public static string RemoveGenerated()
    {
        Scene sc = SceneManager.GetActiveScene();
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Remove generated props");
        int removed = 0;
        foreach (GameObject root in sc.GetRootGameObjects())
        {
            if (root.name != RootName) continue;
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = root.transform.GetChild(i);
                if (child.name == ManualGroup) continue;
                Undo.DestroyObjectImmediate(child.gameObject);
                removed++;
            }
        }
        GameObject atmo = FindRootAtmosphere(sc);
        if (atmo != null) { Undo.DestroyObjectImmediate(atmo); removed++; }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(sc);
        return $"Removed {removed} generated groups from {sc.name}. {RootName}/{ManualGroup} kept. Not saved.";
    }

    // The boss level keeps Atmosphere at the scene root (so the reveal camera does not try to frame it).
    private static GameObject FindRootAtmosphere(Scene sc)
    {
        foreach (GameObject root in sc.GetRootGameObjects())
        {
            if (root.name != "Atmosphere") continue;
            foreach (Transform t in root.transform)
                if (t.name.StartsWith("BG_CityCarpet", StringComparison.Ordinal)) return root;
        }
        return null;
    }

    public static string DressSceneAtPath(string scenePath, bool saveScene)
    {
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        return DressActiveScene(saveScene);
    }

    public static string DressActiveScene(bool saveScene)
    {
        Scene sc = SceneManager.GetActiveScene();
        if (!TryGetSpec(sc.name, out LevelThemeSpec spec))
            return $"ERROR: '{sc.name}' is not a level name like W2_L03 (worlds 1 to 5), so nothing was changed.";

        // window options for this level
        float density = GetDensity(sc.name);
        int foreground = GetForeground(sc.name);
        int variation = GetVariation(sc.name);
        spec.TargetFar = Mathf.Max(4, Mathf.RoundToInt(spec.TargetFar * density));
        spec.TargetMid = Mathf.Max(1, Mathf.RoundToInt(spec.TargetMid * density));
        spec.TargetFrame = Mathf.RoundToInt(spec.TargetFrame * density);
        if (foreground >= 0) spec.TargetFg = foreground;
        int lookSeed = spec.Seed + variation * 37;   // spec.Seed itself stays the seed of the city carpet asset

        PropWorldPalette palette = AssetDatabase.LoadAssetAtPath<PropWorldPalette>(PalettePath);
        if (palette == null)
            return "ERROR: PropWorldPalette.asset missing.";

        int propsLayer = LayerMask.NameToLayer("Props");
        if (propsLayer < 0) propsLayer = 0;

        // 1. Take PROPS/Manual out, then remove the old PROPS (one undo step for the whole dressing)
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Dress level");
        List<Transform> manualGroups = new List<Transform>();
        foreach (GameObject existingRoot in sc.GetRootGameObjects())
        {
            if (existingRoot.name != RootName) continue;
            for (int i = existingRoot.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = existingRoot.transform.GetChild(i);
                if (child.name != ManualGroup) continue;
                Undo.SetTransformParent(child, null, "Keep Manual props");
                manualGroups.Add(child);
            }
            Undo.DestroyObjectImmediate(existingRoot);
        }
        GameObject oldRootAtmo = FindRootAtmosphere(sc);
        bool atmoAtRoot = oldRootAtmo != null;
        if (atmoAtRoot) Undo.DestroyObjectImmediate(oldRootAtmo);

        // 2. Analyze level geometry (start, goal, hazards, playable bounds, KillY, floating platforms)
        AnalyzeScene(propsLayer, out Bounds playBounds, out Vector3 startPos, out Vector3 goalPos,
            out float killY, out List<Vector3> hazardPositions, out List<Bounds> floatingPlatforms);

        // 3. Create PROPS hierarchy
        GameObject root = new GameObject("PROPS");
        root.layer = propsLayer;
        Transform farParent = CreateGroup("Far", root.transform, propsLayer);
        Transform midParent = CreateGroup("Mid", root.transform, propsLayer);
        Transform frameParent = CreateGroup("Frame", root.transform, propsLayer);
        Transform fgParent = CreateGroup("FG", root.transform, propsLayer);
        Transform floorParent = CreateGroup("Floor", root.transform, propsLayer);
        Transform atmoParent = CreateGroup("Atmosphere", root.transform, propsLayer);

        var rng = new System.Random(lookSeed * 7919 + 13);
        float NextFloat() => (float)rng.NextDouble();
        float Range(float a, float b) => a + (b - a) * NextFloat();

        int placedPropsCount = 0; // Counts Far + Mid + Frame + FG + Floor + Landmark (Hard cap <= 45)
        int animatedPlaced = 0;

        float minX = playBounds.min.x;
        float maxX = playBounds.max.x;
        float spanX = Mathf.Max(26f, maxX - minX);
        float centerX = (minX + maxX) * 0.5f;
        float minY = playBounds.min.y;
        float maxY = playBounds.max.y;
        float spanY = Mathf.Max(14f, maxY - minY);
        float midY = (minY + maxY) * 0.5f;
        bool isTall = spanY > 36f;

        // --- A. ATMOSPHERE (City Carpet + Horizon Haze + Dust Motes + DoF Volume; does not count toward 45 cap) ---
        // A1. BG_CityCarpet (1 or 2 tiled for mega-wide boss level; starts at Z +68..+488 so wide-zoom CameraZones never see a bottom cutoff)
        float carpetY = (startPos.y - minY > 45f) ? (startPos.y - 46f) : (minY - 30f);
        float carpetZ = 68f;
        int carpetTiles = spanX > 320f ? 2 : 1;
        float carpetMeshW = spanX > 220f ? 840f : 700f;
        Mesh cityMesh = DressingPiecesBuilder.GetOrCreateCityMeshAsset(spec.Seed, carpetMeshW, 430f, 1950);

        for (int t = 0; t < carpetTiles; t++)
        {
            float tileX = carpetTiles == 1
                ? centerX
                : Mathf.Lerp(minX + spanX * 0.28f, maxX - spanX * 0.28f, t);

            GameObject carpet = SpawnPrefab("BG_CityCarpet", atmoParent, propsLayer, palette, spec.World);
            if (carpet != null)
            {
                carpet.name = carpetTiles == 1 ? "BG_CityCarpet" : $"BG_CityCarpet_{t + 1}";
                carpet.transform.position = new Vector3(tileX, carpetY, carpetZ);
                carpet.transform.rotation = Quaternion.identity;
                carpet.transform.localScale = Vector3.one;
                var mf = carpet.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = cityMesh;
                var gen = carpet.GetComponent<CityCarpetGenerator>();
                if (gen != null) { gen.Seed = spec.Seed; gen.Width = carpetMeshW; }
                ApplyWorldSafe(carpet, spec.World, palette);
            }
        }

        // A2. BG_HorizonHaze (soft warm world-tinted band at the horizon where city meets dark void)
        {
            GameObject haze = SpawnPrefab("BG_HorizonHaze", atmoParent, propsLayer, palette, spec.World);
            if (haze != null)
            {
                float hazeW = Mathf.Max(660f, spanX * 2.4f + 420f);
                float hazeH = isTall ? Mathf.Clamp(spanY * 1.6f + 80f, 130f, 250f) : 135f;
                float hazeY = (startPos.y - minY > 45f) ? (startPos.y - 8f) : (minY + spanY * 0.22f + 12f);
                haze.transform.position = new Vector3(centerX, hazeY, 365f);
                haze.transform.rotation = Quaternion.identity;
                haze.transform.localScale = new Vector3(hazeW, hazeH, 1f);
                ApplyWorldSafe(haze, spec.World, palette);
            }
        }

        // A3. FX_DustMotes (3 depth planes: Far +28, Mid +10, Front -3.2 very dim)
        {
            float dustW = Mathf.Max(110f, spanX + 70f);
            float dustH = Mathf.Max(55f, spanY + 40f);
            float[] dustZs = { 28f, 10f, -3.2f };
            string[] dustNames = { "FX_DustMotes_Far", "FX_DustMotes_Mid", "FX_DustMotes_Front" };
            float[] dustScales = { 1.4f, 1.15f, 0.9f };

            for (int d = 0; d < dustZs.Length; d++)
            {
                GameObject dust = SpawnPrefab("FX_DustMotes", atmoParent, propsLayer, palette, spec.World);
                if (dust != null)
                {
                    dust.name = dustNames[d];
                    dust.transform.position = new Vector3(centerX, midY, dustZs[d]);
                    dust.transform.rotation = Quaternion.identity;
                    dust.transform.localScale = new Vector3(dustW * dustScales[d], dustH * dustScales[d], 1f);
                    ApplyWorldSafe(dust, spec.World, palette);
                }
            }
        }

        // A4. Scene-local Depth of Field Volume (per-level profile asset in Assets/Settings/Dressing/)
        // Only when "Camera blur" is ticked: it is the most expensive part of the dressing
        if (GetBlur(sc.name))
        {
            GameObject volGo = new GameObject("Dressing_DoF_Volume");
            volGo.transform.SetParent(atmoParent, false);
            volGo.layer = propsLayer;
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f; // Above Volume_Bloom (0); only overrides DepthOfField
            vol.sharedProfile = LevelDoFProfile(sc.name);
            volGo.AddComponent<DressingDoFFocus>();
        }

        // --- B. FLOOR (1-2 BG_DataGrid_FloorPlane(_B) below KillY) ---
        int floorCount = Mathf.Clamp(spec.TargetFloor, 1, 2);
        string floorPrefab = spanX > 75f ? "BG_DataGrid_FloorPlane_B" : "BG_DataGrid_FloorPlane";
        for (int i = 0; i < floorCount && placedPropsCount < HardPropCap; i++)
        {
            float fx = floorCount == 1 ? centerX : Mathf.Lerp(minX + spanX * 0.25f, maxX - spanX * 0.25f, i);
            float fy = Mathf.Min(killY - 3.5f, minY - 6.5f);
            GameObject fl = SpawnPrefab(floorPrefab, floorParent, propsLayer, palette, spec.World);
            if (fl != null)
            {
                fl.transform.position = new Vector3(fx, fy, 26f);
                fl.transform.rotation = Quaternion.identity;
                fl.transform.localScale = Vector3.one;
                placedPropsCount++;
            }
        }

        // --- C. LANDMARK (1 hero prop near Goal so player runs toward it) ---
        Material farSkyMat = palette.GetFarSkylineMaterial(spec.World);
        if (!string.IsNullOrEmpty(spec.LandmarkPrefab) && placedPropsCount < HardPropCap)
        {
            GameObject lm = SpawnPrefab(spec.LandmarkPrefab, farParent, propsLayer, palette, spec.World);
            if (lm != null)
            {
                lm.name = $"Landmark_{spec.LandmarkPrefab}";
                float lmZ = 56f;
                float lmScale = 2.45f;
                float lmX = goalPos.x + (goalPos.x >= startPos.x ? 4f : -4f);
                float lmY = IsFloatingFarPrefab(spec.LandmarkPrefab) ? (goalPos.y + 4f) : (minY - 18f);
                lm.transform.position = new Vector3(lmX, lmY, lmZ);
                lm.transform.rotation = Quaternion.Euler(0f, Range(-10f, 10f), Range(-4f, 4f));
                lm.transform.localScale = Vector3.one * lmScale;
                ApplyWorldSafe(lm, spec.World, palette);
                ApplyFarSkylineOverride(lm, farSkyMat);
                placedPropsCount++;
                if (IsAnimatedPrefab(spec.LandmarkPrefab)) animatedPlaced++;
            }
        }

        // --- D. FAR SKYLINE (Z +40..+140, uniform scale 1.5..3.0, varied heights, subtle tilts, overlaps) ---
        int farTarget = Mathf.Min(spec.TargetFar, HardPropCap - placedPropsCount - spec.TargetMid - spec.TargetFg);
        farTarget = Mathf.Max(4, farTarget);

        // On ultra-wide boss run (W1_L16), anchor 4 signature skyline pieces around the opening camera vista so it matches target ref
        if (spanX > 250f)
        {
            string[] heroOpening = { "BG_QFPChip", "BG_CapacitorPillar", "BG_RAMStick_Tower", "BG_Heatsink_Fins" };
            float[] heroXs = { startPos.x - 6f, startPos.x + 12f, startPos.x + 26f, startPos.x + 44f };
            float[] heroZs = { 76f, 64f, 88f, 96f };
            for (int h = 0; h < heroOpening.Length && placedPropsCount < HardPropCap; h++)
            {
                GameObject hgo = SpawnPrefab(heroOpening[h], farParent, propsLayer, palette, spec.World);
                if (hgo != null)
                {
                    float hy = IsFloatingFarPrefab(heroOpening[h]) ? (startPos.y + 18f) : (startPos.y - 20f);
                    float hTilt = heroOpening[h].Contains("QFPChip") ? -18f : (heroOpening[h].Contains("RAMStick") ? 7f : 0f);
                    hgo.transform.position = new Vector3(heroXs[h], hy, heroZs[h]);
                    hgo.transform.rotation = Quaternion.Euler(0f, Range(-10f, 10f), hTilt);
                    hgo.transform.localScale = Vector3.one * (heroOpening[h].Contains("QFPChip") ? 2.6f : 2.3f);
                    ApplyWorldSafe(hgo, spec.World, palette);
                    ApplyFarSkylineOverride(hgo, farSkyMat);
                    placedPropsCount++;
                }
            }
            farTarget = Mathf.Max(4, farTarget - 4);
        }

        float farMinX = minX - 18f;
        float farMaxX = maxX + 18f;
        for (int i = 0; i < farTarget && placedPropsCount < HardPropCap; i++)
        {
            float t = (i + 0.5f) / farTarget;
            float x = Mathf.Lerp(farMinX, farMaxX, t) + Range(-4.5f, 4.5f);
            float z = Range(44f, 128f);

            // Pick prefab (inject 1-3 animated far props per level)
            string prefabName;
            if (animatedPlaced < 3 && spec.AnimatedPool.Length > 0 && (i == farTarget / 3 || i == (farTarget * 2) / 3))
            {
                prefabName = spec.AnimatedPool[(animatedPlaced + variation) % spec.AnimatedPool.Length];
                animatedPlaced++;
            }
            else
            {
                prefabName = spec.FarPool[(i + lookSeed) % spec.FarPool.Length];
            }

            float scale = Mathf.Lerp(1.65f, 2.85f, (z - 40f) / 95f) * Range(0.90f, 1.12f);
            scale = Mathf.Clamp(scale, 1.5f, 3.0f);

            // Plant grounded skyline towers solidly below the horizon so they rise OUT of the city carpet (like target ref);
            // keep floating/orbital chips & fans suspended high in the dark upper sky.
            float y;
            if (IsFloatingFarPrefab(prefabName))
                y = isTall ? Mathf.Lerp(minY + 10f, maxY + 6f, Range(0.15f, 0.9f)) : midY + Range(6f, 18f);
            else if (isTall)
                y = Mathf.Lerp(minY - 22f, maxY - 26f, (i % 3) * 0.42f + Range(0f, 0.16f));
            else
                y = minY - Range(16f, 28f);

            // Subtle dramatic tilts on chips/RAM sticks (like dressing_target.webp!) and slight lean on towers
            float tiltZ = (prefabName.Contains("QFPChip") || prefabName.Contains("FloatingWireCube"))
                ? Range(-24f, 24f)
                : (prefabName.Contains("RAMStick") ? Range(-9f, 9f) : Range(-3.5f, 3.5f));
            float rotY = Range(-14f, 14f);

            GameObject go = SpawnPrefab(prefabName, farParent, propsLayer, palette, spec.World);
            if (go != null)
            {
                go.transform.position = new Vector3(x, y, z);
                go.transform.rotation = Quaternion.Euler(0f, rotY, tiltZ);
                go.transform.localScale = Vector3.one * scale;
                ApplyWorldSafe(go, spec.World, palette);
                ApplyFarSkylineOverride(go, farSkyMat);
                placedPropsCount++;
            }
        }

        // --- E. MID DETAIL (Z +8..+20, in quiet moments away from hazards) ---
        int midTarget = Mathf.Min(spec.TargetMid, HardPropCap - placedPropsCount - spec.TargetFg);
        for (int i = 0; i < midTarget && placedPropsCount < HardPropCap; i++)
        {
            float t = (i + 0.5f) / Mathf.Max(1, midTarget);
            float baseX = Mathf.Lerp(minX + 4f, maxX - 4f, t);
            float baseY = isTall ? Mathf.Lerp(minY + 4f, maxY - 4f, t) : midY + Range(-4f, 6f);

            // Nudge away from nearby hazards so mid props sit in quiet moments
            Vector2 chosen = FindQuietSpot(new Vector2(baseX, baseY), hazardPositions, minX, maxX, minY, maxY);
            float z = Range(10f, 19.5f);
            string prefabName = spec.MidPool[(i + lookSeed) % spec.MidPool.Length];

            GameObject go = SpawnPrefab(prefabName, midParent, propsLayer, palette, spec.World);
            if (go != null)
            {
                go.transform.position = new Vector3(chosen.x, chosen.y, z);
                float tiltZ = prefabName.Contains("QFPChip") ? Range(-18f, 18f) : Range(-2f, 2f);
                go.transform.rotation = Quaternion.Euler(0f, Range(-8f, 8f), tiltZ);
                go.transform.localScale = Vector3.one * Range(0.95f, 1.35f);
                ApplyWorldSafe(go, spec.World, palette);
                placedPropsCount++;
            }
        }

        // --- F. FRAME (0-3 behind floating platforms at Z +3..+6) ---
        int framePlaced = 0;
        if (spec.FramePool.Length > 0 && floatingPlatforms.Count > 0)
        {
            int step = Mathf.Max(1, floatingPlatforms.Count / Mathf.Max(1, spec.TargetFrame));
            for (int idx = 0; idx < floatingPlatforms.Count && framePlaced < spec.TargetFrame && placedPropsCount < HardPropCap; idx += step)
            {
                Bounds b = floatingPlatforms[idx];
                string prefabName = spec.FramePool[framePlaced % spec.FramePool.Length];
                GameObject go = SpawnPrefab(prefabName, frameParent, propsLayer, palette, spec.World);
                if (go != null)
                {
                    go.transform.position = new Vector3(b.center.x, b.center.y - 0.5f, Range(3.5f, 5.5f));
                    go.transform.rotation = Quaternion.identity;
                    go.transform.localScale = Vector3.one;
                    ApplyWorldSafe(go, spec.World, palette);
                    framePlaced++;
                    placedPropsCount++;
                }
            }
        }

        // --- G. FG BLURRED (1-2 big hardware pieces at Z -4..-7.5 at screen corners over rest floors/pits, never over jumps) ---
        int fgCount = Mathf.Min(spec.TargetFg, HardPropCap - placedPropsCount);
        Material fgBlurMat = palette.GetFgBlurredMaterial(spec.World);
        bool goalFarEnoughHoriz = Mathf.Abs(goalPos.x - startPos.x) >= 20f;
        for (int i = 0; i < fgCount && placedPropsCount < HardPropCap; i++)
        {
            string prefabName = spec.FgPool[(i + variation) % spec.FgPool.Length];
            GameObject go = SpawnPrefab(prefabName, fgParent, propsLayer, palette, spec.World);
            if (go != null)
            {
                // Tuck cleanly into bottom-left (near start rest floor) / bottom-right (near goal or far-right floor);
                // never place FG #2 vertically above startPos on looping vertical shafts.
                Vector3 anchor = (i == 0)
                    ? startPos
                    : (goalFarEnoughHoriz ? goalPos : new Vector3(maxX - 2f, minY + 1f, 0f));
                float xOff = (i == 0) ? -2.2f : 4.2f;
                float yOff = (i == 0) ? (spanX > 250f ? -4.2f : -5.8f) : -6.6f;
                float z = (i == 0) ? -6.2f : -7.2f;

                go.transform.position = new Vector3(anchor.x + xOff, anchor.y + yOff, z);
                go.transform.rotation = Quaternion.Euler(Range(-5f, 5f), Range(-10f, 10f), i == 0 ? 22f : -20f);
                go.transform.localScale = Vector3.one * (prefabName.Contains("QFPChip") ? 1.85f : 0.78f);

                // Apply depth-writing world-tinted FGBlurred material so Bokeh DoF blurs FG cleanly
                ApplyFgBlurredOverride(go, fgBlurMat);

                // Ensure ForegroundFade exists so if the ball ever passes behind it, it gracefully fades
                if (go.GetComponent<ForegroundFade>() == null)
                    go.AddComponent<ForegroundFade>();

                placedPropsCount++;
            }
        }

        // Enforce rules: Props layer, zero StaticFlags, zero colliders everywhere under PROPS
        SanitizeTree(root, propsLayer);
        Undo.RegisterCreatedObjectUndo(root, "Dress level");

        if (atmoAtRoot)
        {
            Undo.SetTransformParent(atmoParent, null, "Atmosphere at scene root");
            atmoParent.SetAsLastSibling();
        }

        // Hand-made props come back exactly as they were
        if (manualGroups.Count == 0)
            CreateGroup(ManualGroup, root.transform, propsLayer);
        else
            foreach (Transform m in manualGroups)
                Undo.SetTransformParent(m, root.transform, "Keep Manual props");

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(sc);
        if (saveScene)
            EditorSceneManager.SaveScene(sc);

        return $"DRESSED {sc.name} ({spec.World} / {spec.ThemeName}): totalProps={placedPropsCount}/{HardPropCap} (Far={farParent.childCount}, Mid={midParent.childCount}, Frame={frameParent.childCount}, FG={fgParent.childCount}, Floor={floorParent.childCount}, Atmo={atmoParent.childCount}), variation {variation}, density {density:0.0#}, Manual groups kept: {manualGroups.Count}";
    }

    // The depth-of-field settings must be saved INSIDE the profile asset. The first version did not do that, so the
    // profiles on disk are empty and the blur disappeared after an Editor restart (and never reached a build).
    private static VolumeProfile LevelDoFProfile(string sceneName)
    {
        VolumeProfile profile = DressingPiecesBuilder.GetOrCreateLevelDoFProfile(sceneName, 32f, 105f, 1.2f);
        if (profile.TryGet(out DepthOfField dof) && !AssetDatabase.Contains(dof))
        {
            dof.name = "DepthOfField";
            AssetDatabase.AddObjectToAsset(dof, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }
        return profile;
    }

    // Theme for a level that is not in AllSpecs: W<world>_L<number>. The level number picks the theme.
    private static readonly string[] AutoThemes = { "W1_L02", "W1_L01", "W1_L04", "W1_L08", "W1_L09" };
    private static readonly string[] FireOnly = { "BG_HeatRise_Curtain", "BG_WarningBar_Frame", "BG_ThermalPipe_Vertical", "BG_Heatsink_Fins" };

    private static bool TryAutoSpec(string sceneName, out LevelThemeSpec spec)
    {
        spec = default;
        Match m = Regex.Match(sceneName ?? "", @"^W([1-5])_L(\d+)$", RegexOptions.IgnoreCase);
        if (!m.Success) return false;
        PropWorld world = (PropWorld)int.Parse(m.Groups[1].Value);
        int level = int.Parse(m.Groups[2].Value);

        string baseName = AutoThemes[level % AutoThemes.Length];
        spec = AllSpecs.First(a => a.SceneName == baseName);   // struct copy: AllSpecs is not changed
        spec.SceneName = sceneName;
        spec.World = world;
        spec.Seed = (int)world * 100 + level;

        string[] landmarks, far, mid;
        switch (world)
        {
            case PropWorld.Earth:
                landmarks = new[] { "BG_HeavyMonolith_Stack", "BG_DrivePlatter_Ring", "BG_SecurityGate_Frame" };
                far = new[] { "BG_HeavyMonolith_Stack", "BG_Pillar_Cracked" };
                mid = new[] { "BG_DrivePlatter_Ring" };
                break;
            case PropWorld.Air:
                landmarks = new[] { "BG_CoolingFan_BladeHub", "BG_CPUFan_Giant_B", "BG_CPUFan_Giant" };
                far = new[] { "BG_CPUFan_Giant", "BG_CoolingFan_BladeHub" };
                mid = new[] { "BG_VentGrate_Slats", "BG_FloatingRack_Open" };
                break;
            case PropWorld.Water:
                landmarks = new[] { "BG_CoolantTank_Column", "BG_FrostCrystal_Slab" };
                far = new[] { "BG_CoolantTank_Column" };
                mid = new[] { "BG_CoolantPipe_Bend", "BG_FrostCrystal_Slab" };
                break;
            case PropWorld.Aether:
                landmarks = new[] { "BG_NestedHypercube", "BG_InvertedTower", "BG_CoreBus_Radiator" };
                far = new[] { "BG_InvertedTower", "BG_CoreBus_Radiator" };
                mid = new[] { "BG_GlitchFrame_Wire" };
                break;
            default:   // a Fire level that is not in the list
                landmarks = new[] { spec.LandmarkPrefab };
                far = new[] { "BG_Heatsink_Fins" };
                mid = new[] { "BG_ThermalPipe_Vertical" };
                break;
        }
        spec.LandmarkPrefab = landmarks[level % landmarks.Length];
        spec.FarPool = Mix(far, spec.FarPool, world);
        spec.MidPool = Mix(mid, spec.MidPool, world);
        spec.FramePool = Mix(new[] { "BG_SupportBeam_B" }, spec.FramePool, world);
        return true;
    }

    private static string[] Mix(string[] own, string[] shared, PropWorld world)
    {
        return own.Concat(shared.Where(n => world == PropWorld.Fire || !FireOnly.Contains(n))).Distinct().ToArray();
    }

    public static bool TryGetSpec(string sceneName, out LevelThemeSpec spec)
    {
        for (int i = 0; i < AllSpecs.Length; i++)
        {
            if (string.Equals(AllSpecs[i].SceneName, sceneName, StringComparison.OrdinalIgnoreCase))
            {
                spec = AllSpecs[i];
                return true;
            }
        }
        return TryAutoSpec(sceneName, out spec);
    }

    private static Transform CreateGroup(string name, Transform parent, int layer)
    {
        GameObject g = new GameObject(name);
        g.layer = layer;
        g.transform.SetParent(parent, false);
        return g.transform;
    }

    private static readonly string[] PrefabSearchFolders =
    {
        "Assets/Prefabs/Props",
        "Assets/Prefabs/Props/Fire",
        "Assets/Prefabs/Props/Earth",
        "Assets/Prefabs/Props/Air",
        "Assets/Prefabs/Props/Water",
        "Assets/Prefabs/Props/Aether",
        "Assets/Prefabs/Props/Tutorial"
    };

    private static GameObject SpawnPrefab(string prefabName, Transform parent, int layer, PropWorldPalette palette, PropWorld world)
    {
        GameObject asset = null;
        for (int i = 0; i < PrefabSearchFolders.Length; i++)
        {
            string path = $"{PrefabSearchFolders[i]}/{prefabName}.prefab";
            asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset != null) break;
        }
        if (asset == null)
        {
            Debug.LogWarning($"[LevelDresser] Prefab not found in Props folders: {prefabName}");
            return null;
        }
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        inst.layer = layer;
        ApplyWorldSafe(inst, world, palette);
        return inst;
    }

    private static void ApplyWorldSafe(GameObject go, PropWorld world, PropWorldPalette palette)
    {
        foreach (var pt in go.GetComponentsInChildren<PropPaletteTarget>(true))
            pt.ApplyWorld(world, palette);
    }

    private static void ApplyFarSkylineOverride(GameObject go, Material farSkyMat)
    {
        if (farSkyMat == null) return;
        foreach (var pt in go.GetComponentsInChildren<PropPaletteTarget>(true))
        {
            if (pt.SurfaceRenderers == null) continue;
            for (int i = 0; i < pt.SurfaceRenderers.Length; i++)
            {
                Renderer r = pt.SurfaceRenderers[i];
                if (r != null && r is MeshRenderer)
                    r.sharedMaterial = farSkyMat;
            }
        }
        if (go.TryGetComponent<LEDBlink>(out var ledBlink))
            ledBlink.RefreshLitMaterials();
        if (go.TryGetComponent<GlitchFlicker>(out var glitchFlicker))
            glitchFlicker.RefreshBaseMaterials();
    }

    private static void ApplyFgBlurredOverride(GameObject go, Material fgBlurMat)
    {
        if (fgBlurMat == null) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is LineRenderer)
            {
                // Disable LineRenderers on FG blurred props so they never bloom into white streaks
                r.enabled = false;
                continue;
            }
            if (r is MeshRenderer mr)
            {
                mr.sharedMaterial = fgBlurMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }
    }

    private static void SanitizeTree(GameObject root, int propsLayer)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = propsLayer;
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            foreach (Collider col in t.GetComponents<Collider>())
                UnityEngine.Object.DestroyImmediate(col);
            foreach (Collider2D col2d in t.GetComponents<Collider2D>())
                UnityEngine.Object.DestroyImmediate(col2d);
        }
    }

    private static bool IsFloatingFarPrefab(string name)
    {
        return name.Contains("QFPChip") || name.Contains("FloatingWireCube") || name.Contains("DataPyramid") ||
               name.Contains("CPUFan") || name.Contains("CoolingFan") || name.Contains("NestedHypercube") ||
               name.Contains("InvertedTower") || name.Contains("CoreBus");
    }

    private static bool IsAnimatedPrefab(string name)
    {
        return name.Contains("LED") || name.Contains("Fan") || name.Contains("Pyramid") ||
               name.Contains("Floating") || name.Contains("Hypercube") || name.Contains("Pedestal") ||
               name.Contains("Vein") || name.Contains("Glitch");
    }

    private static Vector2 FindQuietSpot(Vector2 candidate, List<Vector3> hazards, float minX, float maxX, float minY, float maxY)
    {
        if (hazards.Count == 0) return candidate;
        Vector2 best = candidate;
        float bestMinDistSq = MinDistSq(candidate, hazards);
        if (bestMinDistSq >= 36f) return candidate; // Already >= 6u away from all hazards

        float[] offsetsX = { -6f, 6f, -10f, 10f, 0f, 0f };
        float[] offsetsY = { 4f, 4f, 6f, 6f, 7f, -5f };
        for (int k = 0; k < offsetsX.Length; k++)
        {
            Vector2 p = new Vector2(
                Mathf.Clamp(candidate.x + offsetsX[k], minX + 2f, maxX - 2f),
                Mathf.Clamp(candidate.y + offsetsY[k], minY + 1f, maxY + 4f));
            float dSq = MinDistSq(p, hazards);
            if (dSq > bestMinDistSq)
            {
                bestMinDistSq = dSq;
                best = p;
            }
        }
        return best;
    }

    private static float MinDistSq(Vector2 p, List<Vector3> pts)
    {
        float best = float.MaxValue;
        for (int i = 0; i < pts.Count; i++)
        {
            float dx = p.x - pts[i].x;
            float dy = p.y - pts[i].y;
            float d = dx * dx + dy * dy;
            if (d < best) best = d;
        }
        return best;
    }

    private static void AnalyzeScene(
        int propsLayer,
        out Bounds playBounds,
        out Vector3 startPos,
        out Vector3 goalPos,
        out float killY,
        out List<Vector3> hazardPositions,
        out List<Bounds> floatingPlatforms)
    {
        startPos = Vector3.zero;
        goalPos = new Vector3(30f, 5f, 0f);
        killY = -8f;
        hazardPositions = new List<Vector3>();
        floatingPlatforms = new List<Bounds>();

        var ls = UnityEngine.Object.FindFirstObjectByType<LevelStart>();
        if (ls != null) startPos = ls.transform.position;
        var lg = UnityEngine.Object.FindFirstObjectByType<LevelGoal>();
        if (lg != null) goalPos = lg.transform.position;

        var rm = UnityEngine.Object.FindFirstObjectByType<RespawnManager>();
        if (rm != null)
        {
            if (ls == null && rm.SpawnPoint != null) startPos = rm.SpawnPoint.position;
            var f = typeof(RespawnManager).GetField("KillY", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f != null) killY = Convert.ToSingle(f.GetValue(rm));
        }

        float minX = Mathf.Min(startPos.x, goalPos.x);
        float maxX = Mathf.Max(startPos.x, goalPos.x);
        float minY = Mathf.Min(startPos.y, goalPos.y);
        float maxY = Mathf.Max(startPos.y, goalPos.y);

        foreach (var h in UnityEngine.Object.FindObjectsByType<Hazard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Vector3 p = h.transform.position;
            hazardPositions.Add(p);
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
        }

        foreach (var d in UnityEngine.Object.FindObjectsByType<Diamond>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Vector3 p = d.transform.position;
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
        }

        // Collect interior platforms (skip giant outer boundary frame walls > 12u tall & wide)
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r.gameObject.layer == propsLayer) continue;
            if (Mathf.Abs(r.bounds.center.z) > 2.5f) continue;
            Vector3 sz = r.bounds.size;
            if (sz.x > 16f && sz.y > 12f) continue; // Outer solid border wall
            if (sz.y > 2.5f && sz.x < 2f) continue; // Thin vertical wall

            if (sz.x >= 3f && sz.x <= 24f && sz.y >= 0.4f && sz.y <= 3.0f && r.bounds.center.y > minY + 2f)
                floatingPlatforms.Add(r.bounds);
        }

        playBounds = new Bounds();
        playBounds.SetMinMax(new Vector3(minX - 2f, minY - 2f, 0f), new Vector3(maxX + 2f, maxY + 4f, 0f));
    }
}
#endif