// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>
/// The painted art pixels of the tiles of lava and of their shores, kept so that a chunk can be painted over several frames
/// before it is baked, and baked again without painting. What a tile shows follows from its place and from what the
/// signature names, so a kept tile is right as long as both are. The oldest tile makes room. Owned by one baker; not
/// thread-safe.
/// </summary>
internal sealed class LavaTiles
{
    /// <summary>The most art pixels along one side of a tile: a tile's side is no whole number of them.</summary>
    public const int Side = (int)(TileCanvas.Side / Common.ArtPixels.Size) + 2;

    // Four chunks of open lava, about 8 MB; a lake's chunks hold far fewer tiles of it.
    private const int Most = 4096;

    private readonly Dictionary<long, int> _slots = new(Most);
    private readonly long[] _keys = new long[Most];
    private readonly uint[] _signatures = new uint[Most];
    private readonly ColorRgba[]?[] _pixels = new ColorRgba[]?[Most];
    private int _next;

    /// <summary>Drops every kept tile: another world's tile at the same place shows other things.</summary>
    public void Clear()
    {
        _slots.Clear();
        _next = 0;
    }

    /// <summary>Gets the pixels of a tile, if they are kept and were painted for this signature.</summary>
    public bool TryGet(long key, uint signature, out ReadOnlySpan<ColorRgba> pixels)
    {
        if (_slots.TryGetValue(key, out int slot) && _signatures[slot] == signature)
        {
            pixels = _pixels[slot];
            return true;
        }

        pixels = default;
        return false;
    }

    /// <summary>Gets the room for a tile's pixels, row by row, to be painted now.</summary>
    public Span<ColorRgba> Keep(long key, uint signature)
    {
        if (!_slots.TryGetValue(key, out int slot))
        {
            slot = _next;
            _next = (_next + 1) % Most;
            // A slot used before may still name its old tile, unless the tiles were dropped since.
            if (_pixels[slot] is not null && _slots.TryGetValue(_keys[slot], out int held) && held == slot)
            {
                _ = _slots.Remove(_keys[slot]);
            }

            _slots[key] = slot;
            _keys[slot] = key;
        }

        _signatures[slot] = signature;
        return _pixels[slot] ??= new ColorRgba[Side * Side];
    }
}
