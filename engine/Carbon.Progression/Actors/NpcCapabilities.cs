// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Progression.Actors;

/// <summary>Capability flags governing NPC services such as forging and healing shrines.</summary>
[Flags]
public enum NpcCapabilities : ushort
{
    /// <summary>Standard dialogue or patrol NPC.</summary>
    None = 0,

    /// <summary>Town guard keeping watch over a settlement.</summary>
    TownGuard = 1 << 0,

    /// <summary>Master artisan unlocking nearby Gear Enhancement Forging.</summary>
    ForgeArtisan = 1 << 1,

    /// <summary>Auctioneer of the auction house (ADR-086).</summary>
    Auction = 1 << 2,

    /// <summary>Sanctuary healing shrine keeper.</summary>
    Shrine = 1 << 3,

    /// <summary>Trades from a stock that the server restocks (ADR-025).</summary>
    Trader = 1 << 4,

    /// <summary>Skill Master teaching and training 7-rank timed skills (ADR-080).</summary>
    SkillMaster = 1 << 5,

    /// <summary>Celestial Fortune Teller operating the Lucky Wheel prize spinner (ADR-082).</summary>
    LuckyWheel = 1 << 6,

    /// <summary>Tower Keeper opening the challenge tower (ADR-095).</summary>
    Tower = 1 << 7,

    /// <summary>Rift Keeper opening party rifts (ADR-106).</summary>
    Rift = 1 << 8,

    /// <summary>Quest giver of the main chain (ADR-107 D2).</summary>
    Quest = 1 << 9,

    /// <summary>Festival keeper trading event tokens for seasonal goods (ADR-109).</summary>
    Festival = 1 << 10,
}
