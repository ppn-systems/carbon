// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Biomes;

/// <summary>
/// Identifies the ecological biome classification of a map tile.
/// </summary>
public enum BiomeKind : byte
{
    /// <summary>Deep ocean water, impassable natural boundary.</summary>
    DeepOcean = 0,

    /// <summary>Shallow coastal water, walkable with speed penalty.</summary>
    ShallowWater = 1,

    /// <summary>Sandy coastline and beach.</summary>
    BeachSand = 2,

    /// <summary>Fertile grassy plains and meadows (starter territory).</summary>
    LushPlains = 3,

    /// <summary>Dense woodland with ancient trees and shade.</summary>
    AncientForest = 4,

    /// <summary>Murky wetlands and swamps with muddy slowness.</summary>
    MistySwamp = 5,

    /// <summary>Arid sandy desert with dunes and heat.</summary>
    DuneDesert = 6,

    /// <summary>Red clay canyons and rocky mesa plateaus.</summary>
    RedMesa = 7,

    /// <summary>Humid, overgrown tropical jungle.</summary>
    TropicalJungle = 8,

    /// <summary>Sub-zero snowfields and frozen tundra.</summary>
    FrozenTundra = 9,

    /// <summary>Scorched volcanic badlands with basalt and lava.</summary>
    VolcanicAshland = 10,

    /// <summary>Jagged glaciated mountain peaks with blue ice and perpetual snowdrifts.</summary>
    AlpinePeaks = 11,

    /// <summary>Warm amber savanna grasslands with flat-topped acacia trees.</summary>
    Savanna = 12,

    /// <summary>Enchanted temperate forest with blooming cherry blossoms and mystical springs.</summary>
    BlossomWoods = 13,

    /// <summary>Open sky-cloud abyss surrounding floating islands such as Skyhaven (ADR-050).</summary>
    SkyAbyss = 14,

    /// <summary>Subterranean stone caverns and underground ore-rich chambers (ADR-076).</summary>
    Cavern = 15,

    /// <summary>The Glowcap Forest of the underworld: blue-green moss under giant glowing caps (ADR-227 D6).</summary>
    GlowcapForest = 16,

    /// <summary>The Sunless Shore of the underworld: pale silt round its largest lakes (ADR-227 D6).</summary>
    SunlessShore = 17,

    /// <summary>The Crystal Forest of the underworld: violet stone with glittering veins (ADR-227 D6).</summary>
    CrystalForest = 18,

    /// <summary>The Sea of Fire of the underworld: black crust between lakes of lava (ADR-227 D6).</summary>
    SeaOfFire = 19
}
