// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;

namespace Carbon.Economy.Trading;

/// <summary>
/// The stable key of a trader (ADR-025): a mix of the settlement's centre tile and the trader's post. It seeds the
/// trader's stock and restock jitter and keys its persisted sales, so it never changes for a given world.
/// </summary>
public static class TraderKey
{
    /// <summary>The post of a village's scroll merchant, who has no building of their own.</summary>
    public const byte ScrollMerchantPost = 8;

    /// <summary>The post of a village's wandering trader (ADR-089).</summary>
    public const byte WandererPost = 32;

    /// <summary>The post of the keeper of a wayfarer inn (ADR-212).</summary>
    public const byte InnkeeperPost = 33;

    /// <summary>The post of the old angler at a lighthouse (ADR-210).</summary>
    public const byte AnglerPost = 34;

    /// <summary>Gets the key of the trader at a post of the settlement centred on a tile.</summary>
    /// <param name="tileX">Tile X of the settlement's centre.</param>
    /// <param name="tileY">Tile Y of the settlement's centre.</param>
    /// <param name="post">The building role the trader works in, or a post of this class.</param>
    public static ulong Of(int tileX, int tileY, byte post)
    {
        ulong x = (ulong)TileKey.Pack(tileX, tileY);
        x ^= (post + 1UL) * 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }
}
