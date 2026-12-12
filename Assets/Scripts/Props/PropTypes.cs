// Shared enums for Elemento's 2.5D prop system.
// Append-only: never reorder serialized enum values.

public enum PropWorld
{
    Tutorial = 0,
    Fire = 1,
    Earth = 2,
    Air = 3,
    Water = 4,
    Aether = 5
}

public enum PropBand
{
    FG = 0,
    Frame = 1,
    Mid = 2,
    Far = 3,
    Floor = 4
}

public enum PropShapeType
{
    RAMStickTower = 0,
    CapacitorPillar = 1,
    QFPChip = 2,
    RibbonCableBundle = 3,
    HeatsinkWall = 4,
    ChassisPost = 5,

    // Phase 4 — Shared Props
    ChipMonolith = 6,
    CPUFanGiant = 7,
    FloatingWireCube = 8,
    DataPyramid = 9,
    DataGridFloorPlane = 10,
    ServerRack = 11,
    Resistor = 12,
    InductorRing = 13,
    LEDRow = 14,
    CircuitTrace = 15,
    TrussPillar = 16,
    SupportBeam = 17,
    CornerBracket = 18,
    CabinetFrame = 19,
    CableSwoop = 20,
    CapacitorEdge = 21,
    HeatsinkCorner = 22,
    PinHeader = 23,

    // Phase 4 — User Additions
    PyramidCluster = 24,
    PyramidStack = 25,
    ServerTowerLED = 26,
    ServerTowerCluster = 27,
    CircuitBoardPanel = 28,
    NodeFlare = 29,
    ChipPedestal = 30,
    PCBFloorTiles = 31,
    ConduitBundle = 32,
    ElementVein = 33,
    HorizonGlow = 34,
    GlowPool = 35,

    // Phase 5 — World Signature Props
    DeadRackUnlit = 36,
    BrokenBusLine = 37,
    LooseCableSpark = 38,
    DistantGuideFrame = 39,
    ThermalPipeVertical = 40,
    HeatRiseCurtain = 41,
    WarningBarFrame = 42,
    DrivePlatterRing = 43,
    HeavyMonolithStack = 44,
    SecurityGateFrame = 45,
    PillarCracked = 46,
    VentGrateSlats = 47,
    AirflowStream = 48,
    FloatingRackOpen = 49,
    CoolantPipeBend = 50,
    CoolantTankColumn = 51,
    FrostCrystalSlab = 52,
    CascadeStrip = 53,
    CoreBusRadiator = 54,
    GlitchFrameWire = 55,
    InvertedTower = 56
}
