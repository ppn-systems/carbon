// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>Asks a streamed world which sides of a chunk are loaded.</summary>
internal static class ChunkSides
{
    /// <summary>Gets the neighbours of chunk <c>(chunkX, chunkY)</c> that are loaded in <paramref name="world"/>.</summary>
    public static LoadedSides LoadedAround(ChunkWorld2D world, int chunkX, int chunkY)
    {
        LoadedSides sides = LoadedSides.None;
        if (world.Chunks.TryGet(chunkX, chunkY - 1, out _))
        {
            sides |= LoadedSides.North;
        }

        if (world.Chunks.TryGet(chunkX, chunkY + 1, out _))
        {
            sides |= LoadedSides.South;
        }

        if (world.Chunks.TryGet(chunkX - 1, chunkY, out _))
        {
            sides |= LoadedSides.West;
        }

        if (world.Chunks.TryGet(chunkX + 1, chunkY, out _))
        {
            sides |= LoadedSides.East;
        }

        return sides;
    }
}
