// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Networking.Columns;

/// <summary>The planted trees of a chunk on the wire.</summary>
internal sealed class PlantedColumns
{
    private int _count;
    private ushort[] _indices = [];
    private byte[] _types = [];

    public void Fill(PropChanges props)
    {
        _count = props.PlantedEntries.Count;
        if (_indices.Length < _count)
        {
            int capacity = ColumnCapacity.For(_count);
            _indices = new ushort[capacity];
            _types = new byte[capacity];
        }

        int i = 0;
        foreach (KeyValuePair<int, MapPropKind> planted in props.PlantedEntries)
        {
            _indices[i] = (ushort)planted.Key;
            _types[i] = (byte)planted.Value;
            i++;
        }
    }

    public void ApplyTo(FetchMapChunkReply target)
    {
        target.PlantedIndices = _indices.AsMemory(0, _count);
        target.PlantedTypes = _types.AsMemory(0, _count);
    }

    public static void Clear(FetchMapChunkReply target)
    {
        target.PlantedIndices = ReadOnlyMemory<ushort>.Empty;
        target.PlantedTypes = ReadOnlyMemory<byte>.Empty;
    }

    public void ResetForPool()
    {
        _count = 0;
        if (_indices.Length > ChunkDeltaColumns.MaxRetainedCapacity)
        {
            _indices = [];
            _types = [];
        }
    }

    public static void ReadFrom(FetchMapChunkReply packet, PropChanges props)
    {
        ReadOnlySpan<ushort> indices = packet.PlantedIndices.Span;
        ReadOnlySpan<byte> types = packet.PlantedTypes.Span;
        if (types.Length != indices.Length)
        {
            throw new ArgumentException("Planted array lengths in FetchMapChunkReply must match PlantedIndices.", nameof(packet));
        }

        for (int i = 0; i < indices.Length; i++)
        {
            MapPropKind type = (MapPropKind)types[i];
            if (LocalTile.TryGet(indices[i], out int x, out int y) && MapProp.IsTree(type))
            {
                props.SetPlanted(x, y, type);
            }
        }
    }
}
