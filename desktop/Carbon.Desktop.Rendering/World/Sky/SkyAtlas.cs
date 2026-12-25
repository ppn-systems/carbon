// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// The sky's memory of the world, a table of fixed size: a chunk is surveyed when the view first reaches it and again
/// only when its tiles change, so a standing view asks the world nothing.
/// </summary>
internal sealed class SkyAtlas
{
    // Eight chunks a side hold any view without two of its chunks meeting in one slot.
    private const int Side = 8;

    private readonly ChunkSky?[] _slots = new ChunkSky?[Side * Side];
    private ChunkWorld2D? _world;

    /// <summary>Gets what is kept of a chunk, surveying it first if need be.</summary>
    public ChunkSky At(ChunkWorld2D world, int chunkX, int chunkY)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!ReferenceEquals(_world, world))
        {
            _world = world;
            this.InvalidateAll();
        }

        long key = Chunk2D.PackKey(chunkX, chunkY);
        ChunkSky sky = _slots[SlotOf(chunkX, chunkY)] ??= new ChunkSky();
        if (!sky.Live || sky.Key != key)
        {
            ChunkSkySurvey.Survey(sky, world, chunkX, chunkY);
            (sky.Key, sky.Live) = (key, true);
        }

        return sky;
    }

    /// <summary>Returns the byte <see cref="ChunkSky.Tiles"/> keeps of a tile.</summary>
    public byte TileAt(ChunkWorld2D world, int x, int y) =>
        this.At(world, Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)).Tiles[(Chunk2D.ToLocalCoord(y) * Chunk2D.Size) + Chunk2D.ToLocalCoord(x)];

    public BiomeKind BiomeAt(ChunkWorld2D world, int x, int y) => ChunkSkySurvey.BiomeOf(this.TileAt(world, x, y));

    public bool IsOpen(ChunkWorld2D world, int x, int y) => ChunkSkySurvey.IsOpen(this.TileAt(world, x, y));

    /// <summary>Forgets a chunk whose tiles changed, and its neighbours, whose edges may run on into it.</summary>
    public void Invalidate(int chunkX, int chunkY)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                ChunkSky? sky = _slots[SlotOf(chunkX + dx, chunkY + dy)];
                if (sky is not null && sky.Key == Chunk2D.PackKey(chunkX + dx, chunkY + dy))
                {
                    sky.Live = false;
                }
            }
        }
    }

    public void InvalidateAll()
    {
        foreach (ChunkSky? sky in _slots)
        {
            sky?.Live = false;
        }
    }

    private static int SlotOf(int chunkX, int chunkY) => ((chunkY & (Side - 1)) * Side) + (chunkX & (Side - 1));
}
