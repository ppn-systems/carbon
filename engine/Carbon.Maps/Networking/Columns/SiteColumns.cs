// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Networking.Columns;

/// <summary>The construction sites of a chunk on the wire.</summary>
internal sealed class SiteColumns
{
    private int _count;
    private ushort[] _indices = [];
    private byte[] _types = [];
    private byte[] _rotations = [];
    private byte[] _stages = [];
    private byte[] _sizes = [];
    private float[] _workDone = [];
    private ulong[] _ownerIds = [];

    public void Fill(BuildingChanges buildings)
    {
        _count = buildings.SiteEntries.Count;
        if (_indices.Length < _count)
        {
            int capacity = ColumnCapacity.For(_count);
            _indices = new ushort[capacity];
            _types = new byte[capacity];
            _rotations = new byte[capacity];
            _stages = new byte[capacity];
            _sizes = new byte[capacity];
            _workDone = new float[capacity];
            _ownerIds = new ulong[capacity];
        }

        int i = 0;
        foreach (KeyValuePair<int, ConstructionSite> entry in buildings.SiteEntries)
        {
            ConstructionSite site = entry.Value;
            _indices[i] = (ushort)entry.Key;
            _types[i] = (byte)site.Type;
            _rotations[i] = (byte)site.Rotation;
            _stages[i] = (byte)site.Stage;
            _sizes[i] = (byte)(site.Footprint.Width | (site.Footprint.Height << 4));
            _workDone[i] = site.WorkDone;
            _ownerIds[i] = site.OwnerId;
            i++;
        }
    }

    public void ApplyTo(FetchMapChunkReply target)
    {
        target.SiteIndices = _indices.AsMemory(0, _count);
        target.SiteTypes = _types.AsMemory(0, _count);
        target.SiteRotations = _rotations.AsMemory(0, _count);
        target.SiteStages = _stages.AsMemory(0, _count);
        target.SiteSizes = _sizes.AsMemory(0, _count);
        target.SiteWorkDone = _workDone.AsMemory(0, _count);
        target.SiteOwnerIds = _ownerIds.AsMemory(0, _count);
    }

    public static void Clear(FetchMapChunkReply target)
    {
        target.SiteIndices = ReadOnlyMemory<ushort>.Empty;
        target.SiteTypes = ReadOnlyMemory<byte>.Empty;
        target.SiteRotations = ReadOnlyMemory<byte>.Empty;
        target.SiteStages = ReadOnlyMemory<byte>.Empty;
        target.SiteSizes = ReadOnlyMemory<byte>.Empty;
        target.SiteWorkDone = ReadOnlyMemory<float>.Empty;
        target.SiteOwnerIds = ReadOnlyMemory<ulong>.Empty;
    }

    public void ResetForPool()
    {
        _count = 0;
        if (_indices.Length > ChunkDeltaColumns.MaxRetainedCapacity)
        {
            _indices = [];
            _types = [];
            _rotations = [];
            _stages = [];
            _sizes = [];
            _workDone = [];
            _ownerIds = [];
        }
    }

    public static void ReadFrom(FetchMapChunkReply packet, BuildingChanges buildings)
    {
        ReadOnlySpan<ushort> indices = packet.SiteIndices.Span;
        ReadOnlySpan<byte> types = packet.SiteTypes.Span;
        ReadOnlySpan<byte> rotations = packet.SiteRotations.Span;
        ReadOnlySpan<byte> stages = packet.SiteStages.Span;
        ReadOnlySpan<byte> sizes = packet.SiteSizes.Span;
        ReadOnlySpan<float> workDone = packet.SiteWorkDone.Span;
        ReadOnlySpan<ulong> ownerIds = packet.SiteOwnerIds.Span;
        if (types.Length != indices.Length || rotations.Length != indices.Length || stages.Length != indices.Length ||
            sizes.Length != indices.Length || workDone.Length != indices.Length || ownerIds.Length != indices.Length)
        {
            throw new ArgumentException("Site array lengths in FetchMapChunkReply must match SiteIndices.", nameof(packet));
        }

        for (int i = 0; i < indices.Length; i++)
        {
            int width = sizes[i] & 0x0F;
            int height = sizes[i] >> 4;
            ConstructionStage stage = (ConstructionStage)stages[i];
            if (!LocalTile.TryGet(indices[i], out int x, out int y) || width == 0 || height == 0 ||
                stage is not (ConstructionStage.Blueprint or ConstructionStage.Frame))
            {
                continue;
            }

            // Delivered quantities stay server-side; clients only render stage and progress.
            Footprint footprint = ChunkDelta.FootprintAt(packet.ChunkX, packet.ChunkY, indices[i], width, height);
            ConstructionSite site = new((StructureKind)types[i], (StructureRotation)rotations[i], ownerIds[i], footprint)
            {
                Stage = stage,
                WorkDone = MathF.Max(0f, workDone[i])
            };
            buildings.SetSite(x, y, site);
        }
    }
}
