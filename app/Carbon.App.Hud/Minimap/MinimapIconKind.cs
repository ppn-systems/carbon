// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Minimap;

/// <summary>What a minimap marker stands for.</summary>
internal enum MinimapIconKind : byte
{
    /// <summary>A village (from the seed-generated points of interest the client already renders).</summary>
    Village,

    /// <summary>A mountain summit sanctuary shrine.</summary>
    Shrine,

    /// <summary>A trading NPC (merchant or general trader) inside the area of interest.</summary>
    Trader,

    /// <summary>A blacksmith NPC (forge artisan) inside the area of interest.</summary>
    Blacksmith,

    /// <summary>Any other friendly NPC inside the area of interest.</summary>
    Npc,

    /// <summary>Another player inside the area of interest.</summary>
    Player,

    /// <summary>A standard monster inside the area of interest.</summary>
    Monster,

    /// <summary>An elite monster inside the area of interest.</summary>
    MonsterElite,

    /// <summary>A boss monster inside the area of interest.</summary>
    MonsterBoss,

    /// <summary>An Overworld cave entrance leading down into a subterranean cavern.</summary>
    CaveEntrance,

    /// <summary>A subterranean cavern exit ladder leading back up to the Overworld.</summary>
    CaveExit,

    /// <summary>The wandering trader inside the area of interest (ADR-089).</summary>
    WanderingTrader,

    /// <summary>The airship balloon between Skyhaven and the Overworld (ADR-050).</summary>
    Airship,

    /// <summary>A motherlode the hero has seen (ADR-194 D10).</summary>
    Motherlode,

    /// <summary>An outpost whose banner stands (ADR-205 D12).</summary>
    OutpostHeld,

    /// <summary>A freed outpost and its fire.</summary>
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

    /// <summary>The lair of the keeper of the Root Fire.</summary>
    KeeperLair,
}
