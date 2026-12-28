// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Data;

namespace Carbon.Maps.Caverns.Motherlodes;

/// <summary>
/// Which broken stages wake a pack and how near a player it may come out (ADR-194 D9), for the server that brings the pack
/// and the client that shows its warning.
/// </summary>
public static class MotherlodePackRules
{
    /// <summary>No monster of a pack comes out within this many tiles of a player.</summary>
    public const int QuietTiles = 11;

    /// <summary>Gets how many packs wake when a mass goes from <paramref name="was"/> to <paramref name="now"/> broken stages.</summary>
    public static int PacksBetween(int was, int now)
    {
        int packs = 0;
        for (int stage = was + 1; stage <= now; stage++)
        {
            packs += MotherlodeStages.WakesPack(stage) ? 1 : 0;
        }

        return packs;
    }

    /// <summary>Gets whether a player at <paramref name="player"/> keeps a pack from coming out on a tile.</summary>
    public static bool IsQuiet(Vector2 player, int tileX, int tileY, float tileSize) =>
        TileCircle.Holds(player, tileX, tileY, QuietTiles, tileSize);
}
