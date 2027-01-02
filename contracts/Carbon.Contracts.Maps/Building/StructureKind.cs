// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Contracts.Maps.Building;

/// <summary>
/// Domain enum identifying the architectural blueprint type of a constructible structure.
/// </summary>
public enum StructureKind : byte
{
    /// <summary>
    /// No structure occupying this grid tile.
    /// </summary>
    None = 0,

    /// <summary>
    /// Constructed timber wall (Medium affordance, 150 HP).
    /// </summary>
    WoodWall = 1,

    /// <summary>
    /// Constructed stone wall (Heavy affordance, 400 HP).
    /// </summary>
    StoneWall = 2,

    /// <summary>
    /// Constructed timber door (Medium affordance, 100 HP).
    /// </summary>
    WoodDoor = 3,

    /// <summary>
    /// Constructed stone door (Heavy affordance, 250 HP).
    /// </summary>
    StoneDoor = 4,

    /// <summary>
    /// Constructed timber floor planking (+15% movement speed, Light affordance).
    /// </summary>
    WoodFloor = 5,

    /// <summary>
    /// Constructed flagstone/slate floor (+20% movement speed, Light affordance).
    /// </summary>
    StoneFloor = 6,

    /// <summary>
    /// Constructed roof support column (Heavy affordance, 300 HP).
    /// </summary>
    RoofPillar = 7,

    /// <summary>
    /// Placeable blacksmith anvil workstation enabling field gear enhancement (+1..+10).
    /// </summary>
    ForgeAnvil = 8,

    /// <summary>
    /// Constructed iron-plated wall (Heavy affordance, 550 HP).
    /// </summary>
    MetalWall = 9,

    /// <summary>
    /// Constructed iron-plated door (Heavy affordance, 350 HP).
    /// </summary>
    MetalDoor = 10,

    /// <summary>
    /// Crafting workbench (2x1 footprint, rotatable).
    /// </summary>
    Workbench = 11,

    /// <summary>
    /// Cooking stove (requires floor support).
    /// </summary>
    Stove = 12,

    /// <summary>
    /// Open cooking campfire.
    /// </summary>
    Campfire = 13,

    /// <summary>
    /// Wooden storage chest.
    /// </summary>
    WoodChest = 14,

    /// <summary>
    /// Wooden bed (1x2 footprint, rotatable, requires floor support).
    /// </summary>
    WoodBed = 15,

    /// <summary>
    /// Cut sandstone block wall of desert settlements (Heavy affordance, 320 HP).
    /// </summary>
    SandstoneWall = 16,

    /// <summary>
    /// Wooden table (1x1 furniture).
    /// </summary>
    WoodTable = 17,

    /// <summary>
    /// Wooden storage shelf standing against a wall (1x1 furniture).
    /// </summary>
    WoodShelf = 18,

    /// <summary>
    /// Canopied market stall counter where a village merchant trades (2x1, rotatable).
    /// </summary>
    MarketStall = 19,

    /// <summary>
    /// Raised plank deck on stilts used by swamp settlements (floor, +10% movement speed).
    /// </summary>
    PlankDeck = 20,

    /// <summary>
    /// Wooden plank bridge constructed over shallow water tiles, enabling dry crossing and construction.
    /// </summary>
    WoodBridge = 21,

    /// <summary>
    /// Low timber perimeter fence providing light cover and slowing movement across the tile.
    /// </summary>
    WoodFence = 22,

    /// <summary>
    /// Reinforced wooden chest-high combat barricade providing cover and slowing advancing foes.
    /// </summary>
    Barricade = 23,

    /// <summary>
    /// Concealed spring-loaded floor spikes dealing trap damage to hostile creatures stepping on it.
    /// </summary>
    SpikeTrap = 24,

    /// <summary>
    /// Anchored hot-air balloon / airship portal linking Skyhaven and world zones (ADR-050).
    /// </summary>
    AirshipBalloon = 25,

    /// <summary>
    /// Stone smelting furnace: input, fuel and output slots that smelt ore into ingots over time (ADR-053). Lit while
    /// smelting; the lit state travels in <c>StructureTile.DoorState</c> (<c>DoorState.Open</c>).
    /// </summary>
    Furnace = 26,

    /// <summary>
    /// Natural stone cave mouth on the Overworld linking down into a subterranean cavern (ADR-076).
    /// </summary>
    CaveEntrance = 27,

    /// <summary>
    /// Subterranean timber-and-stone ladder shaft climbing back to the Overworld cave entrance (ADR-076).
    /// </summary>
    CaveExit = 28,

    /// <summary>
    /// Non-solid 1x1 standing brazier torch emitting warm flickering light (ADR-077).
    /// </summary>
    StandingTorch = 29,

    /// <summary>
    /// Non-solid 1x1 wall or post sconce torch emitting warm flickering light (ADR-077).
    /// </summary>
    WallTorch = 30,

    /// <summary>
    /// Carved runic waystone enabling fast travel between owned waystones, home bed, and Skyhaven (ADR-077).
    /// </summary>
    Waystone = 31,

    /// <summary>
    /// Rotatable 2x1 alchemy apparatus workstation enabling potion and elixir brewing (ADR-077).
    /// </summary>
    AlchemyBench = 32,

    /// <summary>
    /// Iron cauldron over embers enabling hot meal cooking without requiring a floor (ADR-077).
    /// </summary>
    CookingPot = 33,

    /// <summary>
    /// Non-buildable 2x1 settlement notice board offering daily rotating bounty contracts (ADR-077).
    /// </summary>
    BountyBoard = 34,

    /// <summary>
    /// Non-buildable ancient stone-and-iron subterranean treasure chest guarded by cavern bosses (ADR-077).
    /// </summary>
    CryptChest = 35,

    /// <summary>
    /// Decorative small rug that adds cosiness to a closed room (ADR-092).
    /// </summary>
    RugSmall = 36,

    /// <summary>
    /// Decorative large rug (2x2) that adds cosiness to a closed room (ADR-092).
    /// </summary>
    RugLarge = 37,

    /// <summary>
    /// Decorative chair that adds cosiness to a closed room (ADR-092).
    /// </summary>
    Chair = 38,

    /// <summary>
    /// Decorative bench (2x1) that adds cosiness to a closed room (ADR-092).
    /// </summary>
    Bench = 39,

    /// <summary>
    /// Decorative framed painting that adds cosiness to a closed room (ADR-092).
    /// </summary>
    Painting = 40,

    /// <summary>
    /// Decorative hanging banner that adds cosiness to a closed room (ADR-092).
    /// </summary>
    Banner = 41,

    /// <summary>
    /// Decorative potted plant that adds cosiness to a closed room (ADR-092).
    /// </summary>
    PottedPlant = 42,

    /// <summary>
    /// Decorative flower vase that adds cosiness to a closed room (ADR-092).
    /// </summary>
    FlowerVase = 43,

    /// <summary>
    /// Decorative stone fireplace that adds cosiness to a closed room (ADR-092).
    /// </summary>
    Fireplace = 44,

    /// <summary>
    /// Decorative chandelier that adds cosiness to a closed room (ADR-092).
    /// </summary>
    Chandelier = 45,

    /// <summary>
    /// Decorative weapon rack that adds cosiness to a closed room (ADR-092).
    /// </summary>
    WeaponRack = 46,

    /// <summary>
    /// Decorative fish tank that adds cosiness to a closed room (ADR-092).
    /// </summary>
    FishTank = 47,

    /// <summary>
    /// Guard post a war horn starts a base defence battle beside (ADR-096).
    /// </summary>
    GuardPost = 48,

    /// <summary>Tilled bed that grows one crop (ADR-103).</summary>
    FarmPlot = 49,

    /// <summary>
    /// Festival decoration: peach blossom branch (ADR-109).
    /// </summary>
    PeachBlossom = 50,

    /// <summary>
    /// Festival decoration: kumquat tree (ADR-109).
    /// </summary>
    KumquatTree = 51,

    /// <summary>
    /// Festival decoration: bronze drum (ADR-109).
    /// </summary>
    BronzeDrum = 52,

    /// <summary>
    /// Festival decoration: star lantern (ADR-109).
    /// </summary>
    StarLantern = 53,

    /// <summary>
    /// Festival decoration: lion dance head (ADR-109).
    /// </summary>
    LionHead = 54,

    /// <summary>
    /// Festival decoration: jack-o'-lantern (ADR-109).
    /// </summary>
    JackOLantern = 55,

    /// <summary>
    /// Festival decoration: Christmas tree (ADR-109).
    /// </summary>
    ChristmasTree = 56,

    /// <summary>
    /// Festival decoration: snowman (ADR-109).
    /// </summary>
    Snowman = 57,

    /// <summary>
    /// The Skyhaven mailbox letters are sent and read at (ADR-110 D1); players cannot build it.
    /// </summary>
    Mailbox = 58,

    /// <summary>Waters the 8 farm plots around it (ADR-125).</summary>
    Sprinkler = 59,

    /// <summary>Waters the farm plots of the 5x5 area around it (ADR-125).</summary>
    SteelSprinkler = 60,

    /// <summary>The name board at the entrance of a village (ADR-152 D4); only villages place it.</summary>
    VillageSign = 61,

    /// <summary>
    /// A miner's cache in an ore alcove of a cavern: a small world-owned chest that fills again by itself (ADR-194 D5).
    /// </summary>
    MinerCache = 62,

    /// <summary>
    /// The war banner in the middle of an outpost (ADR-205 D5): a blow harms it only once the place's leader is dead;
    /// players cannot build it.
    /// </summary>
    WarBanner = 63,

    /// <summary>
    /// A hide tent of a gnoll camp (ADR-205).
    /// </summary>
    GnollTent = 64,

    /// <summary>
    /// The palisade of a gnoll camp (ADR-205).
    /// </summary>
    SharpStake = 65,

    /// <summary>
    /// What a gnoll camp has plundered (ADR-205).
    /// </summary>
    SupplyCrates = 66,

    /// <summary>
    /// A standing stone round an ashen altar (ADR-205).
    /// </summary>
    RunedStone = 67,

    /// <summary>
    /// A broken wall of a fallen watchtower (ADR-205).
    /// </summary>
    RuinedWall = 68,

    /// <summary>
    /// Stones fallen from a ruin; walked over (ADR-205).
    /// </summary>
    Rubble = 69,

    /// <summary>
    /// The slab of an ashen altar (ADR-205).
    /// </summary>
    AltarSlab = 70,

    /// <summary>
    /// The old chest a fallen outpost gives up (ADR-205 D9): the world fills it once, and only who fought there opens it.
    /// </summary>
    OldChest = 71,

    /// <summary>The tower of a lighthouse (ADR-210), one piece three tiles wide and two deep; players cannot build it.</summary>
    Lighthouse = 72,

    /// <summary>The planks of a lighthouse's pier (ADR-210 D2), a deck over the water; players cannot build it.</summary>
    PierDeck = 73,

    /// <summary>The post boats tie up at, with a lamp (ADR-210 D2); players cannot build it.</summary>
    MooringPost = 74,

    /// <summary>The stacked barrels of the day's catch (ADR-210 D2); players cannot build it.</summary>
    FishBarrels = 75,

    /// <summary>A net hung on a rack to dry (ADR-210 D2); players cannot build it.</summary>
    DryingNet = 76,

    /// <summary>The chest of a wreck or a drowned temple (ADR-211 D4): shut while a guard lives; players cannot build it.</summary>
    SeaChest = 77,

    /// <summary>A wreck on the bed of the sea, one piece the whole picture is drawn from (ADR-211 D2).</summary>
    Shipwreck = 78,

    /// <summary>A drowned temple, one piece the whole picture is drawn from (ADR-211 D2).</summary>
    SunkenTemple = 79,

    /// <summary>The board of a wayfarer inn, which says the way (ADR-212 D5); players cannot build it.</summary>
    InnBoard = 82,

    /// <summary>The hanging sign by the door of a wayfarer inn (ADR-212 D2); players cannot build it.</summary>
    InnSign = 83,

    /// <summary>The pool of a hot spring (ADR-213 D1), one piece walked into; players cannot build it.</summary>
    HotSpring = 84,

    /// <summary>The stone lantern beside a hot spring (ADR-213 D1); players cannot build it.</summary>
    SpringLantern = 85,

    /// <summary>The bench of a hot spring, with its towel and bucket (ADR-213 D1); players cannot build it.</summary>
    SpringBench = 86,

    /// <summary>The long counter of a wayfarer inn (ADR-212 D2), one piece; players cannot build it.</summary>
    InnCounter = 87,

    /// <summary>The shaft of a mine that leads further down (ADR-227 D1). Only the world builds it.</summary>
    DeepShaft = 88,

    /// <summary>The way back up from the underworld, above the shaft it leads to (ADR-227 D2). Only the world builds it.</summary>
    DeepAscent = 89,

    /// <summary>A broken gable with a cold hearth in the back wall of a left home, three tiles wide (ADR-227 D12); only the world builds it.</summary>
    HomeHearth = 90,

    /// <summary>A thick column of a ruin: tall, snapped or a stump (ADR-227 D12); only the world builds it.</summary>
    RootColumn = 91,

    /// <summary>The great bowl of a small temple, three tiles wide (ADR-227 D12); only the world builds it.</summary>
    EmberBowl = 92,

    /// <summary>The pillar on each side of a gate of a great temple (ADR-227 D12); only the world builds it.</summary>
    GatePillar = 93,

    /// <summary>Canvas or hide over poles in a miners' camp, three tiles wide (ADR-227 D12); only the world builds it.</summary>
    MinersShelter = 94,

    /// <summary>A thing left behind in a ruin: a table with bowls, a cot or a shelf with one jar (ADR-227 D12); only the world builds it.</summary>
    LeftThing = 95,

    /// <summary>A stone figure that kneels towards the fire of a great temple (ADR-227 D12); only the world builds it.</summary>
    KneelingFigure = 96,
}
