// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Nalix.Abstractions;

namespace Carbon.Maps.Networking;

/// <summary>
/// Poolable structure-of-arrays staging columns for <see cref="MapChunkDelta"/>, managed by Nalix
/// <c>TypedObjectPool&lt;ChunkDeltaColumns&gt;</c> and exposed as exact-length <see cref="ReadOnlyMemory{T}"/> slices.
/// </summary>
public sealed class ChunkDeltaColumns : IPoolable, IPoolStateTracked
{
    /// <summary>
    /// Per-category capacity ceiling retained across pool returns so one unusually dense chunk does not pin large arrays.
    /// </summary>
    public const int MaxRetainedCapacity = 1024;

    private int _poolState;
    private int _chunkX;
    private int _chunkY;
    private uint _revision;

    private int _tileCount;
    private ushort[] _tileIndices = [];
    private byte[] _tileBiomes = [];
    private byte[] _tileHeightLevels = [];
    private byte[] _tileVariants = [];
    private byte[] _tileTraits = [];

    private int _propCount;
    private ushort[] _propIndices = [];
    private float[] _propDurabilities = [];
    private bool[] _propDestroyed = [];
    private byte[] _propGrowthStages = [];

    private int _plantedCount;
    private ushort[] _plantedIndices = [];
    private byte[] _plantedTypes = [];

    private int _structCount;
    private ushort[] _structIndices = [];
    private byte[] _structTypes = [];
    private float[] _structDurabilities = [];
    private byte[] _structDoorStates = [];
    private byte[] _structConnectivities = [];

    private int _siteCount;
    private ushort[] _siteIndices = [];
    private byte[] _siteTypes = [];
    private byte[] _siteRotations = [];
    private byte[] _siteStages = [];
    private byte[] _siteSizes = [];
    private float[] _siteWorkDone = [];
    private ulong[] _siteOwnerIds = [];

    private int _recordCount;
    private ushort[] _recordIndices = [];
    private ulong[] _recordOwnerIds = [];
    private byte[] _recordAnchorOffsets = [];
    private byte[] _recordRotations = [];
    private byte[] _recordFloorsBeneath = [];

    private int _noRoofCount;
    private ushort[] _noRoofIndices = [];

    /// <inheritdoc/>
    ref int IPoolStateTracked.PoolState => ref _poolState;

    /// <summary>Copies all six column groups from <paramref name="delta"/> into grow-only backing arrays.</summary>
    /// <param name="delta">Source domain chunk delta.</param>
    public void PopulateFrom(ChunkDelta delta)
    {
        ArgumentNullException.ThrowIfNull(delta);

        _chunkX = delta.ChunkX;
        _chunkY = delta.ChunkY;
        _revision = delta.Revision;

        _tileCount = delta.Tiles.Count;
        if (_tileCount > 0)
        {
            if (_tileIndices.Length < _tileCount)
            {
                int cap = ComputeCapacity(_tileCount);
                _tileIndices = new ushort[cap];
                _tileBiomes = new byte[cap];
                _tileHeightLevels = new byte[cap];
                _tileVariants = new byte[cap];
                _tileTraits = new byte[cap];
            }

            int ti = 0;
            foreach (KeyValuePair<int, MapTile> kvp in delta.Tiles)
            {
                _tileIndices[ti] = (ushort)kvp.Key;
                _tileBiomes[ti] = (byte)kvp.Value.Biome;
                _tileHeightLevels[ti] = kvp.Value.HeightLevel;
                _tileVariants[ti] = kvp.Value.Variant;
                _tileTraits[ti] = (byte)(kvp.Value.IsSolid ? MapTileTraits.Solid : MapTileTraits.None);
                ti++;
            }
        }

        _propCount = delta.PropStates.Count;
        if (_propCount > 0)
        {
            if (_propIndices.Length < _propCount)
            {
                int cap = ComputeCapacity(_propCount);
                _propIndices = new ushort[cap];
                _propDurabilities = new float[cap];
                _propDestroyed = new bool[cap];
                _propGrowthStages = new byte[cap];
            }

            int pi = 0;
            foreach (KeyValuePair<int, PropDestructibility> kvp in delta.PropStates)
            {
                _propIndices[pi] = (ushort)kvp.Key;
                _propDurabilities[pi] = kvp.Value.CurrentDurability;
                _propDestroyed[pi] = kvp.Value.IsDestroyed;
                _propGrowthStages[pi] = (byte)delta.GrowthStageAt(kvp.Key);
                pi++;
            }
        }

        _plantedCount = delta.PlantedProps.Count;
        if (_plantedCount > 0)
        {
            if (_plantedIndices.Length < _plantedCount)
            {
                int cap = ComputeCapacity(_plantedCount);
                _plantedIndices = new ushort[cap];
                _plantedTypes = new byte[cap];
            }

            int pl = 0;
            foreach (KeyValuePair<int, MapPropKind> kvp in delta.PlantedProps)
            {
                _plantedIndices[pl] = (ushort)kvp.Key;
                _plantedTypes[pl] = (byte)kvp.Value;
                pl++;
            }
        }

        _structCount = delta.Structures.Count;
        if (_structCount > 0)
        {
            if (_structIndices.Length < _structCount)
            {
                int cap = ComputeCapacity(_structCount);
                _structIndices = new ushort[cap];
                _structTypes = new byte[cap];
                _structDurabilities = new float[cap];
                _structDoorStates = new byte[cap];
                _structConnectivities = new byte[cap];
            }

            int si = 0;
            foreach (KeyValuePair<int, StructureTile> kvp in delta.Structures)
            {
                _structIndices[si] = (ushort)kvp.Key;
                _structTypes[si] = (byte)kvp.Value.Type;
                _structDurabilities[si] = kvp.Value.CurrentDurability;
                _structDoorStates[si] = (byte)kvp.Value.DoorState;
                _structConnectivities[si] = (byte)kvp.Value.Connectivity;
                si++;
            }
        }

        _siteCount = delta.Sites.Count;
        if (_siteCount > 0)
        {
            if (_siteIndices.Length < _siteCount)
            {
                int cap = ComputeCapacity(_siteCount);
                _siteIndices = new ushort[cap];
                _siteTypes = new byte[cap];
                _siteRotations = new byte[cap];
                _siteStages = new byte[cap];
                _siteSizes = new byte[cap];
                _siteWorkDone = new float[cap];
                _siteOwnerIds = new ulong[cap];
            }

            int ci = 0;
            foreach (KeyValuePair<int, ConstructionSite> kvp in delta.Sites)
            {
                ConstructionSite site = kvp.Value;
                _siteIndices[ci] = (ushort)kvp.Key;
                _siteTypes[ci] = (byte)site.Type;
                _siteRotations[ci] = (byte)site.Rotation;
                _siteStages[ci] = (byte)site.Stage;
                _siteSizes[ci] = (byte)(site.Width | (site.Height << 4));
                _siteWorkDone[ci] = site.WorkDone;
                _siteOwnerIds[ci] = site.OwnerId;
                ci++;
            }
        }

        _recordCount = delta.StructureRecords.Count;
        if (_recordCount > 0)
        {
            if (_recordIndices.Length < _recordCount)
            {
                int cap = ComputeCapacity(_recordCount);
                _recordIndices = new ushort[cap];
                _recordOwnerIds = new ulong[cap];
                _recordAnchorOffsets = new byte[cap];
                _recordRotations = new byte[cap];
                _recordFloorsBeneath = new byte[cap];
            }

            int ri = 0;
            foreach (KeyValuePair<int, StructureRecord> kvp in delta.StructureRecords)
            {
                StructureRecord record = kvp.Value;
                _recordIndices[ri] = (ushort)kvp.Key;
                _recordOwnerIds[ri] = record.OwnerId;
                _recordAnchorOffsets[ri] = (byte)((record.AnchorOffsetX & 0x0F) | ((record.AnchorOffsetY & 0x0F) << 4));
                _recordRotations[ri] = (byte)record.Rotation;
                _recordFloorsBeneath[ri] = (byte)record.FloorBeneath;
                ri++;
            }
        }

        _noRoofCount = delta.NoRoofTiles.Count;
        if (_noRoofCount > 0)
        {
            if (_noRoofIndices.Length < _noRoofCount)
            {
                _noRoofIndices = new ushort[ComputeCapacity(_noRoofCount)];
            }

            int ni = 0;
            foreach (int idx in delta.NoRoofTiles)
            {
                _noRoofIndices[ni++] = (ushort)idx;
            }
        }
    }

    /// <summary>Assigns exact-length slices from these columns onto <paramref name="target"/>.</summary>
    /// <param name="target">Destination <see cref="MapChunkDelta"/> packet.</param>
    /// <param name="isEndOfStream">Whether this packet concludes the stream batch.</param>
    public void ApplyTo(MapChunkDelta target, bool isEndOfStream = true)
    {
        ArgumentNullException.ThrowIfNull(target);

        target.IsEndOfStream = isEndOfStream;
        target.IsTerminator = false;
        target.ChunkX = _chunkX;
        target.ChunkY = _chunkY;
        target.Revision = _revision;

        target.TileIndices = _tileIndices.AsMemory(0, _tileCount);
        target.TileBiomes = _tileBiomes.AsMemory(0, _tileCount);
        target.TileHeightLevels = _tileHeightLevels.AsMemory(0, _tileCount);
        target.TileVariants = _tileVariants.AsMemory(0, _tileCount);
        target.TileTraits = _tileTraits.AsMemory(0, _tileCount);

        target.PropIndices = _propIndices.AsMemory(0, _propCount);
        target.PropDurabilities = _propDurabilities.AsMemory(0, _propCount);
        target.PropDestroyed = _propDestroyed.AsMemory(0, _propCount);
        target.PropGrowthStages = _propGrowthStages.AsMemory(0, _propCount);

        target.PlantedIndices = _plantedIndices.AsMemory(0, _plantedCount);
        target.PlantedTypes = _plantedTypes.AsMemory(0, _plantedCount);

        target.StructureIndices = _structIndices.AsMemory(0, _structCount);
        target.StructureTypes = _structTypes.AsMemory(0, _structCount);
        target.StructureDurabilities = _structDurabilities.AsMemory(0, _structCount);
        target.StructureDoorStates = _structDoorStates.AsMemory(0, _structCount);
        target.StructureConnectivities = _structConnectivities.AsMemory(0, _structCount);

        target.SiteIndices = _siteIndices.AsMemory(0, _siteCount);
        target.SiteTypes = _siteTypes.AsMemory(0, _siteCount);
        target.SiteRotations = _siteRotations.AsMemory(0, _siteCount);
        target.SiteStages = _siteStages.AsMemory(0, _siteCount);
        target.SiteSizes = _siteSizes.AsMemory(0, _siteCount);
        target.SiteWorkDone = _siteWorkDone.AsMemory(0, _siteCount);
        target.SiteOwnerIds = _siteOwnerIds.AsMemory(0, _siteCount);

        target.RecordIndices = _recordIndices.AsMemory(0, _recordCount);
        target.RecordOwnerIds = _recordOwnerIds.AsMemory(0, _recordCount);
        target.RecordAnchorOffsets = _recordAnchorOffsets.AsMemory(0, _recordCount);
        target.RecordRotations = _recordRotations.AsMemory(0, _recordCount);
        target.RecordFloorsBeneath = _recordFloorsBeneath.AsMemory(0, _recordCount);
        target.NoRoofIndices = _noRoofIndices.AsMemory(0, _noRoofCount);
    }

    /// <summary>Detaches all slice references from <paramref name="target"/> before returning columns to the pool.</summary>
    public static void ClearPacket(MapChunkDelta target)
    {
        ArgumentNullException.ThrowIfNull(target);

        target.TileIndices = ReadOnlyMemory<ushort>.Empty;
        target.TileBiomes = ReadOnlyMemory<byte>.Empty;
        target.TileHeightLevels = ReadOnlyMemory<byte>.Empty;
        target.TileVariants = ReadOnlyMemory<byte>.Empty;
        target.TileTraits = ReadOnlyMemory<byte>.Empty;

        target.PropIndices = ReadOnlyMemory<ushort>.Empty;
        target.PropDurabilities = ReadOnlyMemory<float>.Empty;
        target.PropDestroyed = ReadOnlyMemory<bool>.Empty;
        target.PropGrowthStages = ReadOnlyMemory<byte>.Empty;

        target.PlantedIndices = ReadOnlyMemory<ushort>.Empty;
        target.PlantedTypes = ReadOnlyMemory<byte>.Empty;

        target.StructureIndices = ReadOnlyMemory<ushort>.Empty;
        target.StructureTypes = ReadOnlyMemory<byte>.Empty;
        target.StructureDurabilities = ReadOnlyMemory<float>.Empty;
        target.StructureDoorStates = ReadOnlyMemory<byte>.Empty;
        target.StructureConnectivities = ReadOnlyMemory<byte>.Empty;

        target.SiteIndices = ReadOnlyMemory<ushort>.Empty;
        target.SiteTypes = ReadOnlyMemory<byte>.Empty;
        target.SiteRotations = ReadOnlyMemory<byte>.Empty;
        target.SiteStages = ReadOnlyMemory<byte>.Empty;
        target.SiteSizes = ReadOnlyMemory<byte>.Empty;
        target.SiteWorkDone = ReadOnlyMemory<float>.Empty;
        target.SiteOwnerIds = ReadOnlyMemory<ulong>.Empty;

        target.RecordIndices = ReadOnlyMemory<ushort>.Empty;
        target.RecordOwnerIds = ReadOnlyMemory<ulong>.Empty;
        target.RecordAnchorOffsets = ReadOnlyMemory<byte>.Empty;
        target.RecordRotations = ReadOnlyMemory<byte>.Empty;
        target.RecordFloorsBeneath = ReadOnlyMemory<byte>.Empty;
        target.NoRoofIndices = ReadOnlyMemory<ushort>.Empty;
    }

    /// <inheritdoc/>
#pragma warning disable NALIX120 // IPoolStateTracked._poolState is owned and reset exclusively by TypedObjectPool<ChunkDeltaColumns>.
    public void ResetForPool()
    {
        _chunkX = 0;
        _chunkY = 0;
        _revision = 0;
        _tileCount = 0;
        if (_tileIndices.Length > MaxRetainedCapacity)
        {
            _tileIndices = [];
            _tileBiomes = [];
            _tileHeightLevels = [];
            _tileVariants = [];
            _tileTraits = [];
        }

        _propCount = 0;
        if (_propIndices.Length > MaxRetainedCapacity)
        {
            _propIndices = [];
            _propDurabilities = [];
            _propDestroyed = [];
            _propGrowthStages = [];
        }

        _plantedCount = 0;
        if (_plantedIndices.Length > MaxRetainedCapacity)
        {
            _plantedIndices = [];
            _plantedTypes = [];
        }

        _structCount = 0;
        if (_structIndices.Length > MaxRetainedCapacity)
        {
            _structIndices = [];
            _structTypes = [];
            _structDurabilities = [];
            _structDoorStates = [];
            _structConnectivities = [];
        }

        _siteCount = 0;
        if (_siteIndices.Length > MaxRetainedCapacity)
        {
            _siteIndices = [];
            _siteTypes = [];
            _siteRotations = [];
            _siteStages = [];
            _siteSizes = [];
            _siteWorkDone = [];
            _siteOwnerIds = [];
        }

        _recordCount = 0;
        if (_recordIndices.Length > MaxRetainedCapacity)
        {
            _recordIndices = [];
            _recordOwnerIds = [];
            _recordAnchorOffsets = [];
            _recordRotations = [];
            _recordFloorsBeneath = [];
        }

        _noRoofCount = 0;
        if (_noRoofIndices.Length > MaxRetainedCapacity)
        {
            _noRoofIndices = [];
        }
    }
#pragma warning restore NALIX120

    private static int ComputeCapacity(int needed) =>
        needed <= MaxRetainedCapacity
            ? Math.Min(MaxRetainedCapacity, Math.Max(16, (int)BitOperations.RoundUpToPowerOf2((uint)needed)))
            : needed;
}
