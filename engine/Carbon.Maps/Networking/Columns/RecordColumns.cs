// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Networking.Columns;

/// <summary>The ownership records of a chunk on the wire.</summary>
internal sealed class RecordColumns
{
    private int _count;
    private ushort[] _indices = [];
    private ulong[] _ownerIds = [];
    private byte[] _anchorOffsets = [];
    private byte[] _rotations = [];
    private byte[] _floorsBeneath = [];

    public void Fill(BuildingChanges buildings)
    {
        _count = buildings.RecordEntries.Count;
        if (_indices.Length < _count)
        {
            int capacity = ColumnCapacity.For(_count);
            _indices = new ushort[capacity];
            _ownerIds = new ulong[capacity];
            _anchorOffsets = new byte[capacity];
            _rotations = new byte[capacity];
            _floorsBeneath = new byte[capacity];
        }

        int i = 0;
        foreach (KeyValuePair<int, StructureRecord> entry in buildings.RecordEntries)
        {
            StructureRecord record = entry.Value;
            _indices[i] = (ushort)entry.Key;
            _ownerIds[i] = record.OwnerId;
            _anchorOffsets[i] = (byte)((record.AnchorOffsetX & 0x0F) | ((record.AnchorOffsetY & 0x0F) << 4));
            _rotations[i] = (byte)record.Rotation;
            _floorsBeneath[i] = (byte)record.FloorBeneath;
            i++;
        }
    }

    public void ApplyTo(FetchMapChunkReply target)
    {
        target.RecordIndices = _indices.AsMemory(0, _count);
        target.RecordOwnerIds = _ownerIds.AsMemory(0, _count);
        target.RecordAnchorOffsets = _anchorOffsets.AsMemory(0, _count);
        target.RecordRotations = _rotations.AsMemory(0, _count);
        target.RecordFloorsBeneath = _floorsBeneath.AsMemory(0, _count);
    }

    public static void Clear(FetchMapChunkReply target)
    {
        target.RecordIndices = ReadOnlyMemory<ushort>.Empty;
        target.RecordOwnerIds = ReadOnlyMemory<ulong>.Empty;
        target.RecordAnchorOffsets = ReadOnlyMemory<byte>.Empty;
        target.RecordRotations = ReadOnlyMemory<byte>.Empty;
        target.RecordFloorsBeneath = ReadOnlyMemory<byte>.Empty;
    }

    public void ResetForPool()
    {
        _count = 0;
        if (_indices.Length > ChunkDeltaColumns.MaxRetainedCapacity)
        {
            _indices = [];
            _ownerIds = [];
            _anchorOffsets = [];
            _rotations = [];
            _floorsBeneath = [];
        }
    }

    public static void ReadFrom(FetchMapChunkReply packet, BuildingChanges buildings)
    {
        ReadOnlySpan<ushort> indices = packet.RecordIndices.Span;
        ReadOnlySpan<ulong> ownerIds = packet.RecordOwnerIds.Span;
        ReadOnlySpan<byte> anchorOffsets = packet.RecordAnchorOffsets.Span;
        ReadOnlySpan<byte> rotations = packet.RecordRotations.Span;
        ReadOnlySpan<byte> floorsBeneath = packet.RecordFloorsBeneath.Span;
        if (ownerIds.Length != indices.Length || anchorOffsets.Length != indices.Length ||
            rotations.Length != indices.Length || floorsBeneath.Length != indices.Length)
        {
            throw new ArgumentException("Record array lengths in FetchMapChunkReply must match RecordIndices.", nameof(packet));
        }

        for (int i = 0; i < indices.Length; i++)
        {
            if (!LocalTile.TryGet(indices[i], out int x, out int y))
            {
                continue;
            }

            byte offsets = anchorOffsets[i];
            StructureRecord record = new(
                ownerIds[i],
                (byte)(offsets & 0x0F),
                (byte)(offsets >> 4),
                (StructureRotation)rotations[i],
                (StructureKind)floorsBeneath[i]);
            buildings.SetStructureRecord(x, y, record);
        }
    }
}
