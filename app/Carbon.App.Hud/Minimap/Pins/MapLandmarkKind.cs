// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Minimap.Pins;

/// <summary>
/// Kinds of permanently discovered landmarks kept in <see cref="Exploration.ExploredMap"/>.
/// Numeric values <c>0..7</c> match <see cref="Carbon.Maps.Data.PointOfInterestKind"/> so a landmark has one number in
/// the game and in the <c>.cmap</c> file.
/// </summary>
public enum MapLandmarkKind : byte
{
    /// <summary>No landmark.</summary>
    None = 0,

    /// <summary>Farming village beside a river.</summary>
    RiverVillage = 1,

    /// <summary>Shrine on a mountain summit.</summary>
    MountainShrine = 3,

    /// <summary>Adobe village at a desert oasis.</summary>
    DesertVillage = 5,

    /// <summary>Log-cabin village in frozen tundra.</summary>
    SnowVillage = 6,

    /// <summary>Stilt-house village in a misty swamp.</summary>
    SwampVillage = 7,

    /// <summary>Overworld cave entrance leading down into a subterranean cavern.</summary>
    CaveEntrance = 8,

    /// <summary>Subterranean cavern exit ladder leading back to the Overworld.</summary>
    CaveExit = 9,

    /// <summary>A hot-air balloon moored out in the country (ADR-187 D13).</summary>
    Balloon = 10,

    /// <summary>The motherlode of a mine, marked once seen and gone once spent (ADR-194 D10).</summary>
    Motherlode = 11,

    /// <summary>An outpost whose banner stands, an enemy's sign from the moment it is seen (ADR-205 D12).</summary>
    OutpostHeld = 12,

    /// <summary>An outpost whose banner has fallen, with a fire for its sign (ADR-205 D12).</summary>
    OutpostFreed = 13,

    /// <summary>A wayfarer inn, marked once seen (ADR-212 D7).</summary>
    Inn = 14,

    /// <summary>A lighthouse with its pier, marked once seen (ADR-210 D4).</summary>
    Lighthouse = 15,

    /// <summary>A hot spring, marked once seen (ADR-213 D6).</summary>
    HotSpring = 16,

    /// <summary>A wreck under the sea, marked once seen (ADR-211 D7).</summary>
    Shipwreck = 17,

    /// <summary>A temple under the sea, marked once seen (ADR-211 D7).</summary>
    SunkenTemple = 18,

    /// <summary>The deep shaft of a mine, marked once seen (ADR-227).</summary>
    DeepShaft = 19,

    /// <summary>An ascent of the underworld, marked once seen (ADR-227).</summary>
    DeepAscent = 20,

    /// <summary>A home of those left below, marked once seen (ADR-227 D12).</summary>
    LeftHome = 21,

    /// <summary>A camp of miners below, marked once seen (ADR-227 D12).</summary>
    MinersCamp = 22,

    /// <summary>A small temple of the Root Fire, marked once seen (ADR-227 D12).</summary>
    RootTemple = 23,

    /// <summary>A great temple of the Root Fire, marked once seen (ADR-227 D12).</summary>
    GreatTemple = 24,

    /// <summary>The lair of the keeper of the Root Fire, once the keeper was seen.</summary>
    KeeperLair = 25,
}
