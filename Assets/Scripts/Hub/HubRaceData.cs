using System;
using UnityEngine;

// One asset per hub race: everything that changes from one world to the other is here, not in code.
// The "atoms" of this file are the electric charges to take (the name stays: it is saved in the asset). The reward is the travel ring (HubRing > Race).
// Create it with: right-click in the Project window > Create > Elemento > Hub Race.
// After changing blocks, walls, extras or atoms, run Elemento > Hub > Build Races (with HUB.unity open).
// Atom positions are read when the race starts: you can move them (handles in the Scene view while this asset is selected) and press Play
// to try them, but the light on the ground only follows after a new build.
[CreateAssetMenu(fileName = "Race_New", menuName = "Elemento/Hub Race")]
public class HubRaceData : ScriptableObject
{
    [Serializable]
    public struct AtomPoint
    {
        [Tooltip("The floor under the charge (it is drawn Atom Height above).")]
        public Vector3 Position;
        [Tooltip("Where the ball comes back after a death, once this charge is taken: a solid floor.")]
        public Vector3 ReturnPoint;
        [Tooltip("Taken when the middle of the ball is closer than this. 0 = Pickup Radius. Smaller for a charge inside a flame, so it cannot be taken from the side.")]
        [Min(0f)] public float Reach;
        [Tooltip("The charge is drawn this much higher than the others: above a raised fire jet (its collar is 0.4 high).")]
        [Min(0f)] public float Lift;
        [Tooltip("Floor points the light on the ground goes through on the way to this charge (a step, a corner). Usually empty.")]
        public Vector3[] Via;
    }

    [Serializable]
    public struct Block
    {
        [Tooltip("Unique: it is the name of the object in the scene.")]
        public string Name;
        public Vector3 Centre;
        [Tooltip("Whole numbers (1 grid box = 1 unit).")]
        public Vector3Int Size;
    }

    [Serializable]
    public struct Wall
    {
        public Vector3 Centre;
        public Vector3 Size;
    }

    [Serializable]
    public struct Extra
    {
        [Tooltip("Any level prefab that exists only during the race (dash wall, crumbling block, hazard...).")]
        public GameObject Prefab;
        public Vector3 Position;
        [Tooltip("Degrees.")]
        public Vector3 Rotation;
        [Tooltip("Boxes for a Neon Block, scale for the rest. 0 = as in the prefab.")]
        public Vector3 Size;
        [Tooltip("Fire Jet only: shifts its rhythm (seconds).")]
        public float TimeOffset;
        [Tooltip("A danger: switched off once every charge is taken.")]
        public bool OffWhenWon;
    }

    [Header("Race")]
    [Tooltip("Unique, never change it: the best time is saved under BestTime_RACE_<Id>.")]
    public string Id = "FIRE";
    [Tooltip("The name on the card.")]
    public string RaceName = "COMBUSTION EXHAUST";
    [Tooltip("Gives the color.")]
    public WorldData World;
    [Tooltip("The Id of the HubLock that must be revealed before the vortex shows (Fire, Earth, Air, Water).")]
    public string LockId = "Fire";
    [Tooltip("Seconds to take every charge. The clock stops at the last one.")]
    [Min(1f)] public float TimeLimit = 60f;
    [Tooltip("Powers that work during the race, even if the player owns more. The wall jump is a base skill: it always works.")]
    public PowerMask AllowedPowers = PowerMask.None;

    [Header("Place")]
    [Tooltip("Floor position of the start, of the vortex and of the big spark.")]
    public Vector3 StartPoint;
    [Tooltip("The hole in the sky opens at this height above the start (under the ceiling). The ball comes out of it.")]
    [Min(0f)] public float DropHeight = 28f;
    [Tooltip("The closed zone. The 4 outer walls and the ceiling are made from it.")]
    public Bounds Bounds;

    [Header("Track")]
    [Tooltip("In trail order. The player can take them in any order.")]
    public AtomPoint[] Atoms = new AtomPoint[0];
    [Tooltip("Height of a charge above its floor position.")]
    public float AtomHeight = 1f;
    [Tooltip("A charge is taken when the middle of the ball is closer than this.")]
    [Min(0.1f)] public float PickupRadius = 1.2f;

    [Header("Built by Elemento > Hub > Build Races")]
    [Tooltip("Solid blocks that exist only during the race.")]
    public Block[] Blocks = new Block[0];
    [Tooltip("Extra see-through walls inside the bounds (to close a shortcut).")]
    public Wall[] Walls = new Wall[0];
    [Tooltip("Existing prefabs that exist only during the race. Resettable ones come back as new at each death, retry and race.")]
    public Extra[] Extras = new Extra[0];

    public Color Color => World != null ? World.Color : Color.white;

    public Vector3 AtomPosition(int index) => Atoms[index].Position + Vector3.up * (AtomHeight + Atoms[index].Lift);

    public float ReachOf(int index) => Atoms[index].Reach > 0f ? Atoms[index].Reach : PickupRadius;

    // ------------------------------------------------------------------
    // SAVED DATA
    // ------------------------------------------------------------------
    private static string Key(string id) => "BestTime_RACE_" + id;

    public bool HasBest => SaveFile.HasKey(Key(Id));

    // seconds used (0 = never won)
    public float BestTime => SaveFile.GetFloat(Key(Id), 0f);

    // true = a new best time
    public bool SaveTime(float seconds)
    {
        if (!LevelManager.MaySaveRecords) return false;   // a cheat of the Debug Menu was used
        if (HasBest && seconds >= BestTime) return false;

        SaveFile.SetFloat(Key(Id), seconds);
        SaveFile.Save();
        return true;
    }
}
