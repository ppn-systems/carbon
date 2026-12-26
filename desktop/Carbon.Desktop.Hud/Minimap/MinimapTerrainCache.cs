// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Desktop.VectorArt;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>
/// Minimap terrain cached per chunk in a toroidal atlas of <see cref="RingSize"/>² chunk slots (chunk <c>(cx, cy)</c>
/// lives in slot <c>(cx mod RingSize, cy mod RingSize)</c>). A chunk is baked when it first enters the view, again after
/// <see cref="Invalidate"/> marks it dirty (a terrain edit), and once more when a neighbour it was baked without has come,
/// so shores and ledges at its border are right. Only chunks the client already streamed
/// are baked: nothing is sampled or generated for the minimap. Baking reuses one pixel buffer: no per-frame allocation.
/// </summary>
internal sealed class MinimapTerrainCache
{
    /// <summary>Chunk slots per atlas axis; must exceed the widest view in chunks (see <see cref="MinimapView"/>).</summary>
    internal const int RingSize = 8;

    /// <summary>Atlas side in texels (one texel per tile).</summary>
    internal const int AtlasSize = RingSize * Chunk2D.Size;

    private const long NoChunk = long.MinValue;

    private readonly long[] _slotKeys = new long[RingSize * RingSize];
    private readonly bool[] _slotDirty = new bool[RingSize * RingSize];
    private readonly LoadedSides[] _slotSides = new LoadedSides[RingSize * RingSize];
    private readonly byte[] _ground = new byte[ChunkPicture.PixelByteCount];
    private readonly byte[] _biomes = new byte[Chunk2D.Size * Chunk2D.Size];
    private readonly byte[] _picture = new byte[ChunkPicture.PixelByteCount];

    public MinimapTerrainCache() => this.Clear();

    /// <summary>Gets how many chunks were baked since construction (diagnostics and tests).</summary>
    public int BakeCount { get; private set; }

    /// <summary>Forgets every cached chunk (new world or new art).</summary>
    public void Clear()
    {
        Array.Fill(_slotKeys, NoChunk);
        Array.Clear(_slotDirty);
    }

    /// <summary>Marks chunk <c>(chunkX, chunkY)</c> for a re-bake if it is cached; other chunks bake when first seen anyway.</summary>
    public void Invalidate(int chunkX, int chunkY)
    {
        int slot = SlotIndex(chunkX, chunkY);
        if (_slotKeys[slot] == Chunk2D.PackKey(chunkX, chunkY))
        {
            _slotDirty[slot] = true;
        }
    }

    /// <summary>Returns whether chunk <c>(chunkX, chunkY)</c> has pixels in its slot (possibly stale while a re-bake waits).</summary>
    public bool TryGetSlot(int chunkX, int chunkY, out int slotX, out int slotY)
    {
        slotX = chunkX & (RingSize - 1);
        slotY = chunkY & (RingSize - 1);
        return _slotKeys[(slotY * RingSize) + slotX] == Chunk2D.PackKey(chunkX, chunkY);
    }

    /// <summary>Returns whether chunk <c>(chunkX, chunkY)</c> is cached and waiting for a re-bake.</summary>
    internal bool IsDirty(int chunkX, int chunkY)
    {
        int slot = SlotIndex(chunkX, chunkY);
        return _slotKeys[slot] == Chunk2D.PackKey(chunkX, chunkY) && _slotDirty[slot];
    }

    /// <summary>
    /// Bakes the chunks of the inclusive range that are loaded in <paramref name="world"/>, at most
    /// <paramref name="maxBakes"/> of them, and uploads each to <paramref name="sink"/>: first those without a picture or
    /// with a dirty one, then those baked without a neighbour that has come since.
    /// </summary>
    /// <returns>The number of chunks baked by this call.</returns>
    public int Prepare(
        ChunkWorld2D world,
        IVectorArtLibrary? art,
        (int MinX, int MinY, int MaxX, int MaxY) range,
        IMinimapTextureSink sink,
        int maxBakes)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        int baked = this.BakeWhere(world, art, range, sink, maxBakes, mend: false);
        return baked + this.BakeWhere(world, art, range, sink, maxBakes - baked, mend: true);
    }

    private int BakeWhere(
        ChunkWorld2D world, IVectorArtLibrary? art, (int MinX, int MinY, int MaxX, int MaxY) range, IMinimapTextureSink sink, int maxBakes, bool mend)
    {
        int baked = 0;
        for (int cy = range.MinY; cy <= range.MaxY && baked < maxBakes; cy++)
        {
            for (int cx = range.MinX; cx <= range.MaxX && baked < maxBakes; cx++)
            {
                int slot = SlotIndex(cx, cy);
                long key = Chunk2D.PackKey(cx, cy);
                bool held = _slotKeys[slot] == key && !_slotDirty[slot];
                if (mend ? !(held && this.HasNewSide(world, slot, cx, cy)) : held)
                {
                    continue;
                }

                if (!world.Chunks.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null)
                {
                    continue; // not streamed yet: the slot keeps whatever it had and the map shows its background there
                }

                this.Bake(world, art, chunk, slot, sink);
                baked++;
            }
        }

        return baked;
    }

    // A chunk baked with all four sides is never asked about again; a side that left changes nothing.
    private bool HasNewSide(ChunkWorld2D world, int slot, int chunkX, int chunkY) =>
        _slotSides[slot] != LoadedSides.All && (ChunkSides.LoadedAround(world, chunkX, chunkY) & ~_slotSides[slot]) != 0;

    private void Bake(ChunkWorld2D world, IVectorArtLibrary? art, Chunk2D chunk, int slot, IMinimapTextureSink sink)
    {
        int cx = chunk.ChunkX;
        int cy = chunk.ChunkY;
        LoadedSides sides = ChunkSides.LoadedAround(world, cx, cy);
        ChunkBaker.Bake(chunk, world, art, _ground, _biomes);

        // The minimap counts every neighbour as explored: it has no paper and no ragged edge.
        ChunkPicture.Compose(new ChunkGround(_ground, _biomes, cx, cy, ExploredNeighbours.All), _picture);
        sink.UploadChunk(cx & (RingSize - 1), cy & (RingSize - 1), _picture);
        _slotKeys[slot] = Chunk2D.PackKey(cx, cy);
        _slotDirty[slot] = false;
        _slotSides[slot] = sides;
        this.BakeCount++;
    }

    private static int SlotIndex(int chunkX, int chunkY) => ((chunkY & (RingSize - 1)) * RingSize) + (chunkX & (RingSize - 1));
}
