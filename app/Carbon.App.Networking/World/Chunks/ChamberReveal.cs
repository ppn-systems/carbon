// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Networking.Core;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Math;

namespace Carbon.App.Networking.World.Chunks;

/// <summary>
/// A hidden chamber comes into the picture when its wall falls (ADR-228 D11): the chunks of its floor are drawn and mapped
/// anew, since what they showed as rock is floor now.
/// </summary>
internal static class ChamberReveal
{
    /// <summary>Gets the chamber of the mine around a tile, when it has one.</summary>
    public static HiddenChamberSite? Near(ChunkWorld2D world, int tileX, int tileY) =>
        world.Generator is ICavernPocketSites sites
            ? sites.HiddenChamberOf(
                DeterministicMath.FloorDiv(tileX, sites.PocketStride), DeterministicMath.FloorDiv(tileY, sites.PocketStride))
            : null;

    /// <summary>Queues every chunk the chamber's floor shows in.</summary>
    public static void Queue(ChangedChunks changed, HiddenChamberSite chamber)
    {
        foreach ((int x, int y) in chamber.Floor)
        {
            // A wall is drawn a tile high, so the row above a floor tile shows it too.
            changed.QueueMeshesAround(x, y, 1);
            changed.AddMap(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
        }
    }
}
