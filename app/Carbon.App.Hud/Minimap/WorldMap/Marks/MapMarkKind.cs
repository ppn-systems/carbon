// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Minimap.WorldMap.Marks;

/// <summary>What a mark on the World Map is.</summary>
internal enum MapMarkKind : byte
{
    Actor,
    Pin,
    Death,
    Village,
    Shrine,
    CaveEntrance,
    CaveExit,
    Airship,
    Motherlode,
    OutpostHeld,
    OutpostFreed,

    /// <summary>A wayfarer inn (ADR-212).</summary>
    Inn,

    /// <summary>A lighthouse (ADR-210).</summary>
    Lighthouse,

    /// <summary>A hot spring.</summary>
    HotSpring,

    /// <summary>A wreck under the sea (ADR-211).</summary>
    Shipwreck,

    /// <summary>A temple under the sea (ADR-211).</summary>
    SunkenTemple,
    KeeperLair,
    Party,
    Boss,
    Quest,
    Ping,
    Hero,
    HeroRim,

    /// <summary>An arrow on the rim of the plot toward something one looks for.</summary>
    Rim,

    /// <summary>A name with nothing drawn at it (the treasure circle's).</summary>
    Label,

    /// <summary>A waystone of the player's list.</summary>
    Waystone,

    /// <summary>The player's home bed.</summary>
    HomeBed,

    /// <summary>The deep shaft of a mine (ADR-227).</summary>
    DeepShaft,

    /// <summary>An ascent of the underworld (ADR-227).</summary>
    DeepAscent,

    /// <summary>A home of those left below (ADR-227 D12).</summary>
    LeftHome,

    /// <summary>A camp of miners below (ADR-227 D12).</summary>
    MinersCamp,

    /// <summary>A small temple of the Root Fire (ADR-227 D12).</summary>
    RootTemple,

    /// <summary>A great temple of the Root Fire (ADR-227 D12).</summary>
    GreatTemple,
}
