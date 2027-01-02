// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Data;

/// <summary>
/// Identifies natural physical and decorative environmental props, trees, flora,
/// and mineral ore deposits scattered throughout procedural biomes.
/// </summary>
public enum MapPropKind : byte
{
    /// <summary>
    /// No prop occupying this tile.
    /// </summary>
    None = 0,

    // --- Trees & Flora ---

    /// <summary>
    /// Broadleaf oak tree with dense green canopy (Lush Plains, Ancient Forest).
    /// </summary>
    OakTree = 1,

    /// <summary>
    /// Coniferous pine tree with needle foliage (Highlands, Ancient Forest).
    /// </summary>
    PineTree = 2,

    /// <summary>
    /// Snow-dusted glacial pine tree (Frozen Tundra).
    /// </summary>
    SnowPine = 3,

    /// <summary>
    /// Tropical palm tree with slender trunk and fronds (Beach Sand, Tropical Jungle).
    /// </summary>
    PalmTree = 4,

    /// <summary>
    /// Slender white-barked birch tree with golden-green foliage (Lush Plains, Ancient Forest).
    /// </summary>
    BirchTree = 5,

    /// <summary>
    /// Gnarled weeping willow tree with drooping canopy (Misty Swamp, Riverbanks).
    /// </summary>
    WillowTree = 6,

    /// <summary>
    /// Gnarled, leafless swamp or desert tree (Misty Swamp, Volcanic Ashland, Dune Desert).
    /// </summary>
    DeadTree = 7,

    /// <summary>
    /// Multi-branched desert saguaro cactus (Dune Desert, Red Mesa).
    /// </summary>
    Cactus = 8,

    /// <summary>
    /// Low green foliage bush / shrub (Lush Plains, Forest undergrowth, Tropical Jungle).
    /// </summary>
    Bush = 9,

    /// <summary>
    /// Earthy mushroom cluster growing in shaded damp soil (Ancient Forest, Misty Swamp).
    /// </summary>
    MushroomCluster = 10,

    // --- Ores & Minerals ---

    /// <summary>
    /// Copper ore outcrop with verdigris greenish-bronze specks (Lush Plains, Red Mesa, Highlands).
    /// </summary>
    CopperVein = 11,

    /// <summary>
    /// Iron ore deposit with slate grey stone and rust-orange veins (Ancient Forest, Misty Swamp, Red Mesa).
    /// </summary>
    IronVein = 12,

    /// <summary>
    /// Precious gold ore outcrop with glistening yellow flakes (Red Mesa, Volcanic Ashland, Dune Desert).
    /// </summary>
    GoldVein = 13,

    /// <summary>
    /// Coal deposit with rough charcoal black facets (Ancient Forest, Highlands, Frozen Tundra).
    /// </summary>
    CoalDeposit = 14,

    /// <summary>
    /// Silverthorn ore outcrop: pale blue-white spines of metal in grey rock (Frozen Tundra, Alpine Peaks). Drops
    /// <c>silverthorn_ore</c> and needs a tier 3 pickaxe (ADR-053).
    /// </summary>
    SilverVein = 15,

    /// <summary>
    /// Luminous crystal / gem geode cluster (Volcanic Ashland, Frozen Tundra, Mystical Landmarks).
    /// </summary>
    CrystalCluster = 16,

    // --- Rocks & Landmarks ---

    /// <summary>
    /// Solid natural rock boulder obstacle (All land biomes).
    /// </summary>
    Boulder = 17,

    /// <summary>
    /// Impassable hexagonal basalt volcanic column (Volcanic Ashland).
    /// </summary>
    BasaltPillar = 18,

    /// <summary>
    /// Ancient mystical stone shrine obelisk (Wilderness POI).
    /// </summary>
    AncientShrine = 19,

    /// <summary>
    /// Wide umbrella-canopied acacia tree (Savanna).
    /// </summary>
    AcaciaTree = 20,

    /// <summary>
    /// Flowering cherry blossom tree with vibrant pink sakura canopy (Blossom Woods).
    /// </summary>
    CherryBlossomTree = 21,

    /// <summary>
    /// Faceted pale-cyan glacial ice crystal spire with perpetual frost glow (Alpine Peaks).
    /// </summary>
    GlacialCrystal = 22,

    /// <summary>
    /// Low wiry shrub of dry twigs and sparse leaves (Dune Desert, Red Mesa, Savanna open ground).
    /// </summary>
    DryBush = 23,

    /// <summary>
    /// Tall clump of marram grass binding the sand (Beach Sand dunes).
    /// </summary>
    DuneGrass = 24,

    /// <summary>
    /// A few loose stones lying on the ground, gathered by hand; once picked up they are gone.
    /// </summary>
    LooseStones = 25,

    /// <summary>
    /// A fallen branch lying on the ground, gathered by hand; once picked up it is gone.
    /// </summary>
    FallenBranch = 26,

    /// <summary>
    /// Emberite ore outcrop: black basalt split by glowing ember-red seams (Volcanic Ashland, Red Mesa). Needs a tier 4
    /// pickaxe (ADR-053).
    /// </summary>
    EmberiteVein = 27,

    /// <summary>
    /// Starfall ore: a rare fallen-star rock of violet glass and pale light, only in the endgame band (2500+ tiles out)
    /// of any land biome. Needs a tier 5 pickaxe (ADR-053).
    /// </summary>
    StarfallVein = 28,

    /// <summary>
    /// Scattered skeletal remains, cracked skulls, and rusted weapon shards on subterranean cavern floors.
    /// </summary>
    BonePile = 29,

    /// <summary>
    /// Stretched cavern spiderwebs and hanging silk-wrapped prey cocoons clinging near cave walls.
    /// </summary>
    CobwebCluster = 30,

    /// <summary>
    /// Ancient rusted iron and skull brazier burning with eerie spectral soul-fire in subterranean chambers.
    /// </summary>
    SoulBrazier = 31,

    /// <summary>
    /// Jagged dripping cavern stalagmite cluster with rare bioluminescent blood-quartz veins.
    /// </summary>
    StalagmiteSpire = 32,

    /// <summary>
    /// Concealed pressure-plate iron floor spikes in subterranean caverns that injure and bleed intruders; can be smashed with tools.
    /// </summary>
    FloorSpikeTrap = 33,

    /// <summary>
    /// Subterranean fungal fissure venting poisonous spores onto nearby explorers; can be smashed clear.
    /// </summary>
    ToxicSporeVent = 34,

    /// <summary>
    /// Icicles hanging from a frost mine's walls down to its floor.
    /// </summary>
    IcicleCluster = 35,

    /// <summary>
    /// Bones locked in a sheet of ice, in frost mines.
    /// </summary>
    FrozenBones = 36,

    /// <summary>
    /// The broken top of a pillar buried in the sand of a sand mine.
    /// </summary>
    BuriedPillar = 37,

    /// <summary>
    /// Sand drifted against the walls of a sand mine.
    /// </summary>
    SandDrift = 38,

    /// <summary>
    /// Roots breaking through the walls of a bog mine.
    /// </summary>
    CaveRoots = 39,

    /// <summary>
    /// Glowing caps of a bog mine.
    /// </summary>
    GlowCaps = 40,

    /// <summary>
    /// A crack in the floor of an ember mine with embers in it.
    /// </summary>
    EmberCrack = 41,

    /// <summary>
    /// Short basalt columns of an ember mine.
    /// </summary>
    BasaltShards = 42,

    /// <summary>
    /// A rime of ice needles on the floor that hurts and slows; can be smashed.
    /// </summary>
    FrostRimeTrap = 43,

    /// <summary>
    /// Blades buried in sand that cut and leave a bleeding wound; can be smashed.
    /// </summary>
    SandBladeTrap = 44,

    /// <summary>
    /// A vent in the floor that spits fire and sets who steps on it alight; can be smashed.
    /// </summary>
    EmberVent = 45,

    /// <summary>
    /// A mine's motherlode: a mass of one ore three tiles wide that breaks in four stages (ADR-194 D7, D8).
    /// </summary>
    Motherlode = 46,

    /// <summary>A cap far taller than a hero (Glowcap Forest).</summary>
    GiantGlowcap = 47,

    /// <summary>A boulder under moss (Glowcap Forest).</summary>
    MossyBoulder = 48,

    /// <summary>Pods full of spores (Glowcap Forest).</summary>
    SporePods = 49,

    /// <summary>Drips of stone (Glowcap Forest).</summary>
    DripstoneCluster = 50,

    /// <summary>A bed of small caps, gathered later (Glowcap Forest).</summary>
    GlowcapBed = 51,

    /// <summary>A pillar of a drowned building (Sunless Shore).</summary>
    DrownedPillar = 52,

    /// <summary>Reeds that give light (Sunless Shore).</summary>
    LightReeds = 53,

    /// <summary>A rock the water wore (Sunless Shore).</summary>
    WaveWornRock = 54,

    /// <summary>A heap of shells (Sunless Shore).</summary>
    ShellHeap = 55,

    /// <summary>A clam with a pearl, gathered later (Sunless Shore).</summary>
    PearlClam = 56,

    /// <summary>A spire of crystal (Crystal Forest).</summary>
    CrystalSpire = 57,

    /// <summary>A fan of crystal (Crystal Forest).</summary>
    CrystalFan = 58,

    /// <summary>A boulder split on crystal (Crystal Forest).</summary>
    GeodeBoulder = 59,

    /// <summary>Shards that ring (Crystal Forest).</summary>
    SingingShards = 60,

    /// <summary>A ringing vein, gathered later (Crystal Forest).</summary>
    ResonantVein = 61,

    /// <summary>A chimney that smokes (Sea of Fire).</summary>
    CinderChimney = 62,

    /// <summary>Blades of black glass (Sea of Fire).</summary>
    ObsidianBlades = 63,

    /// <summary>A flow gone cold (Sea of Fire).</summary>
    CooledFlow = 64,

    /// <summary>A stone with an ember inside (Sea of Fire).</summary>
    EmberGeode = 65,

    /// <summary>A vein of the fire below, gathered later (Sea of Fire).</summary>
    SlagheartVein = 66,

    /// <summary>
    /// A large rock of a mine: nobody knows what is in it before it breaks (ADR-228 D1, D2).
    /// </summary>
    GreatRock = 67,

    /// <summary>
    /// A cracked wall in the mouth of a side chamber; only a strong charge brings it down (ADR-228 D11).
    /// </summary>
    CrackedWall = 68,
}
