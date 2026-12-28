// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Networking.Columns;

/// <summary>The tiles of a chunk whose banner has fallen, on the wire.</summary>
internal sealed class FallenColumns
{
    private int _count;
    private ushort[] _indices = [];

    public void Fill(BuildingChanges buildings)
    {
        _count = buildings.FallenEntries.Count;
        if (_indices.Length < _count)
        {
            _indices = new ushort[ColumnCapacity.For(_count)];
        }

        int i = 0;
        foreach (int index in buildings.FallenEntries)
        {
            _indices[i++] = (ushort)index;
        }
    }

    public void ApplyTo(FetchMapChunkReply target) => target.FallenIndices = _indices.AsMemory(0, _count);

    public static void Clear(FetchMapChunkReply target) => target.FallenIndices = ReadOnlyMemory<ushort>.Empty;

    public void ResetForPool()
    {
        _count = 0;
        if (_indices.Length > ChunkDeltaColumns.MaxRetainedCapacity)
        {
            _indices = [];
        }
    }

    public static void ReadFrom(FetchMapChunkReply packet, BuildingChanges buildings)
    {
        ReadOnlySpan<ushort> indices = packet.FallenIndices.Span;
        for (int i = 0; i < indices.Length; i++)
        {
            if (LocalTile.TryGet(indices[i], out int x, out int y))
            {
                buildings.SetFallen(x, y);
            }
        }
    }
}
