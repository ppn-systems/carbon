// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.S2C;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Networking.Columns;

/// <summary>The tiles of a chunk left open to the sky, on the wire.</summary>
internal sealed class NoRoofColumns
{
    private int _count;
    private ushort[] _indices = [];

    public void Fill(ChunkDelta delta)
    {
        _count = delta.RawNoRoof.Count;
        if (_indices.Length < _count)
        {
            _indices = new ushort[ColumnCapacity.For(_count)];
        }

        int i = 0;
        foreach (int index in delta.RawNoRoof)
        {
            _indices[i++] = (ushort)index;
        }
    }

    public void ApplyTo(MapChunkDelta target) => target.NoRoofIndices = _indices.AsMemory(0, _count);

    public static void Clear(MapChunkDelta target) => target.NoRoofIndices = ReadOnlyMemory<ushort>.Empty;

    public void ResetForPool()
    {
        _count = 0;
        if (_indices.Length > ChunkDeltaColumns.MaxRetainedCapacity)
        {
            _indices = [];
        }
    }

    public static void ReadFrom(MapChunkDelta packet, ChunkDelta delta)
    {
        ReadOnlySpan<ushort> indices = packet.NoRoofIndices.Span;
        for (int i = 0; i < indices.Length; i++)
        {
            if (LocalTile.TryGet(indices[i], out int x, out int y))
            {
                delta.SetNoRoof(x, y, noRoof: true);
            }
        }
    }
}
