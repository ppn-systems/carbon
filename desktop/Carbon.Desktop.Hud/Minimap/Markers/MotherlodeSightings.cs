// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Math;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>
/// The mark of a motherlode (ADR-194 D10): made when the hero has seen the mass, taken off once it is found spent, and made
/// again when it has grown back and is seen anew. Allocates nothing in steady state.
/// </summary>
internal static class MotherlodeSightings
{
    /// <summary>The distance in tiles from which the hero makes out the mass.</summary>
    public const int SightTiles = 14;

    /// <summary>Marks or unmarks the motherlode of the mine around <paramref name="playerWorldPos"/>.</summary>
    /// <returns><see langword="true"/> when a mark was made or taken off.</returns>
    public static bool Look(ChunkWorld2D world, Vector2 playerWorldPos, ExploredChunks explored)
    {
        if (world.Generator is not ICavernPocketSites sites)
        {
            return false;
        }

        float tileSize = MathF.Max(1f, world.TileSize);
        int x = (int)MathF.Floor(playerWorldPos.X / tileSize);
        int y = (int)MathF.Floor(playerWorldPos.Y / tileSize);
        MotherlodeSite? found = sites.MotherlodeOf(
            DeterministicMath.FloorDiv(x, sites.PocketStride), DeterministicMath.FloorDiv(y, sites.PocketStride));

        // A chunk that is not loaded tells nothing about whether the mass still stands.
        if (found is null || !world.Chunks.TryGet(Chunk2D.ToChunkCoord(found.TileX), Chunk2D.ToChunkCoord(found.TileY), out _))
        {
            return false;
        }

        if (!world.Props.TryPeekPropAt(found.TileX, found.TileY, out MapProp prop) || prop.Type != MapPropKind.Motherlode)
        {
            return explored.Unmark(found.TileX, found.TileY);
        }

        long dx = found.TileX - x;
        long dy = found.TileY - y;
        return (dx * dx) + (dy * dy) <= SightTiles * SightTiles &&
            explored.Mark(found.TileX, found.TileY, Pins.MapLandmarkKind.Motherlode);
    }
}
