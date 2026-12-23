// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Auction;

/// <summary>Where the auctioneer of the auction house stands (ADR-086 D2): on Skyhaven's plaza.</summary>
public static class AuctionSite
{
    /// <summary>Id of the world the auctioneer stands in.</summary>
    public const string WorldId = "skyhaven";

    /// <summary>NPC archetype of the auctioneer (<c>npcs.json</c>).</summary>
    public const ushort AuctioneerArchetypeId = 211;

    /// <summary>Tile X of the auctioneer.</summary>
    public const int TileX = 4;

    /// <summary>Tile Y of the auctioneer.</summary>
    public const int TileY = 2;
}
