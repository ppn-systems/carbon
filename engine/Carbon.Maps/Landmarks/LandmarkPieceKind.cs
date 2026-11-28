// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Landmarks;

/// <summary>Kind of an upright structure inside a point of interest. Append only.</summary>
public enum LandmarkPieceKind : byte
{
    /// <summary>Timber-framed house.</summary>
    House = 0,

    /// <summary>Harbour warehouse.</summary>
    Warehouse = 1,

    /// <summary>Roofed village well.</summary>
    Well = 2,

    /// <summary>Canvas tent.</summary>
    Tent = 3,

    /// <summary>Campfire ringed by stones.</summary>
    Campfire = 4,

    /// <summary>Shrine gate (two posts and lintels; only the posts block).</summary>
    ShrineGate = 5,

    /// <summary>Stone lantern.</summary>
    StoneLantern = 6,

    /// <summary>Shrine altar.</summary>
    Altar = 7,

    /// <summary>Stack of barrels.</summary>
    Barrel = 8,

    /// <summary>Trunk of a World Tree (its canopy is drawn above everything).</summary>
    WorldTree = 9,

    /// <summary>A timbered mine portal cut into the rock.</summary>
    MineEntrance = 10,

    /// <summary>An ore cart on a short stretch of rail.</summary>
    OreCart = 11,

    /// <summary>A weathered stone pillar found in ancient ruins and boss arenas.</summary>
    RuinedPillar = 12,

    /// <summary>A tall timber frontier watchtower.</summary>
    Watchtower = 13,
}
