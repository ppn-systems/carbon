// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Items.Catalog;

/// <summary>Capability flags governing NPC services such as forging and healing shrines.</summary>
[Flags]
public enum NpcCapabilities : byte
{
    /// <summary>Standard dialogue or patrol NPC.</summary>
    None = 0,

    /// <summary>Town guard providing equipment mending.</summary>
    TownGuard = 1 << 0,

    /// <summary>Master artisan unlocking nearby Gear Enhancement Forging.</summary>
    ForgeArtisan = 1 << 1,

    /// <summary>Harbour logistics NPC.</summary>
    Harbour = 1 << 2,

    /// <summary>Sanctuary healing shrine keeper.</summary>
    Shrine = 1 << 3,

    /// <summary>Trades from a stock that the server restocks (ADR-025).</summary>
    Trader = 1 << 4,
}
