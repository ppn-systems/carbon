// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Networking.Columns;

/// <summary>The built structures of a chunk on the wire.</summary>
internal sealed class StructureColumns
{
    private int _count;
    private ushort[] _indices = [];
    private byte[] _types = [];
    private float[] _durabilities = [];
    private byte[] _doorStates = [];
    private byte[] _connectivities = [];

    public void Fill(BuildingChanges buildings)
    {
        _count = buildings.StructureEntries.Count;
        if (_indices.Length < _count)
        {
            int capacity = ColumnCapacity.For(_count);
            _indices = new ushort[capacity];
            _types = new byte[capacity];
            _durabilities = new float[capacity];
            _doorStates = new byte[capacity];
            _connectivities = new byte[capacity];
        }

        int i = 0;
        foreach (KeyValuePair<int, StructureTile> structure in buildings.StructureEntries)
        {
            _indices[i] = (ushort)structure.Key;
            _types[i] = (byte)structure.Value.Type;
            _durabilities[i] = structure.Value.CurrentDurability;
            _doorStates[i] = (byte)structure.Value.DoorState;
            _connectivities[i] = (byte)structure.Value.Connectivity;
            i++;
        }
    }

    public void ApplyTo(FetchMapChunkReply target)
    {
        target.StructureIndices = _indices.AsMemory(0, _count);
        target.StructureTypes = _types.AsMemory(0, _count);
        target.StructureDurabilities = _durabilities.AsMemory(0, _count);
        target.StructureDoorStates = _doorStates.AsMemory(0, _count);
        target.StructureConnectivities = _connectivities.AsMemory(0, _count);
    }

    public static void Clear(FetchMapChunkReply target)
    {
        target.StructureIndices = ReadOnlyMemory<ushort>.Empty;
        target.StructureTypes = ReadOnlyMemory<byte>.Empty;
        target.StructureDurabilities = ReadOnlyMemory<float>.Empty;
        target.StructureDoorStates = ReadOnlyMemory<byte>.Empty;
        target.StructureConnectivities = ReadOnlyMemory<byte>.Empty;
    }

    public void ResetForPool()
    {
        _count = 0;
        if (_indices.Length > ChunkDeltaColumns.MaxRetainedCapacity)
        {
            _indices = [];
            _types = [];
            _durabilities = [];
            _doorStates = [];
            _connectivities = [];
        }
    }

    public static void ReadFrom(FetchMapChunkReply packet, BuildingChanges buildings, StructureCatalog catalog)
    {
        ReadOnlySpan<ushort> indices = packet.StructureIndices.Span;
        ReadOnlySpan<byte> types = packet.StructureTypes.Span;
        ReadOnlySpan<float> durabilities = packet.StructureDurabilities.Span;
        ReadOnlySpan<byte> doorStates = packet.StructureDoorStates.Span;
        ReadOnlySpan<byte> connectivities = packet.StructureConnectivities.Span;
        if (types.Length != indices.Length || durabilities.Length != indices.Length ||
            doorStates.Length != indices.Length || connectivities.Length != indices.Length)
        {
            throw new ArgumentException("Structure array lengths in FetchMapChunkReply must match StructureIndices.", nameof(packet));
        }

        for (int i = 0; i < indices.Length; i++)
        {
            if (!LocalTile.TryGet(indices[i], out int x, out int y))
            {
                continue;
            }

            if (!catalog.TryGet((StructureKind)types[i], out StructureDefinition definition))
            {
                buildings.LeaveOutStructure(indices[i]);
                continue;
            }

            float durability = MathF.Max(0f, durabilities[i]);
            StructureTile structure = definition.RestoreTile(
                durability,
                destroyed: durability <= 0f,
                (DoorState)doorStates[i],
                (WallConnectivityMask)connectivities[i]);
            buildings.SetStructure(x, y, in structure);
        }
    }
}
