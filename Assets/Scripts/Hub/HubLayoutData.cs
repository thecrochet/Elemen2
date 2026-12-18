using System;
using System.Collections.Generic;
using UnityEngine;

// The hub's greybox as a list you can edit in the Inspector.
// After changing it, run the menu Elemento > Hub > Build Layout (with HUB.unity open).
// Y is up, the lobby centre is (0, 0, 0), North is +Z.
[CreateAssetMenu(menuName = "Elemento/Hub Layout", fileName = "HubLayout")]
public class HubLayoutData : ScriptableObject
{
    // Add new kinds at the END only (the asset saves the number, not the name).
    public enum Kind
    {
        Floor,          // solid block: a zone floor, a lid, the CPU cube
        Bridge,         // solid block: a connector between the lobby and a chip
        Step,           // solid block: a stepping block
        Wall,           // solid block: a wall or a pillar
        ShaftMarker,    // outline of a gravity shaft volume (no collider)
        Checkpoint,     // trigger box with a Checkpoint; the ball comes back on the box's bottom face
        DashBlock,      // breakable by a dash only (an instance of Dash Block Prefab)
        PoundBlock      // breakable by a ground pound only (an instance of Pound Block Prefab), with down arrows on it
    }

    [Serializable]
    public class Entry
    {
        public string Name;        // must be unique: it is the object's name in the scene
        public string Group;       // parent object under HUB_LAYOUT
        public Kind Kind;
        public Vector3 Position;   // CENTRE of the box
        public Vector3 Rotation;   // degrees
        public Vector3 Size;       // solid blocks need whole numbers (1 grid box = 1 unit)
        public Color Colour = Color.white;   // alpha = how solid the faces look. 1 = really solid (hides what is behind it)
        public int Cracks;         // breakable blocks only: how cracked it looks from the start (0 to 3)
    }

    // NeonGrid material the colours are applied on (it gives the line widths and glow)
    public Material BaseMaterial;

    // how far the blocks stay visible (world units from the camera). The base material's own values when End is 0.
    public float FadeStart;
    public float FadeEnd;

    [Header("Breakable blocks")]
    public GameObject DashBlockPrefab;
    public GameObject PoundBlockPrefab;
    public Material CrackMaterial;    // the glowing cracks (shader Elemento/Hub/HubCrack)
    public Material ArrowMaterial;    // the down arrows of the pound blocks (shader Elemento/Hub/HubConductorPad, Arrow = 1)

    public List<Entry> Entries = new List<Entry>();
}
