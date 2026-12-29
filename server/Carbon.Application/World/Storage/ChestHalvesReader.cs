// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Storage;

/// <summary>
/// Which tiles are chests and what each resolves to: its pairing into a double chest (ADR-072) and the stored state of each
/// half. It writes nothing. Call under the world lock.
/// </summary>
internal sealed class ChestHalvesReader
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly Func<int, int, ulong> _ownerOf;

    /// <summary>Initializes a new instance of the <see cref="ChestHalvesReader"/> class.</summary>
    /// <param name="chunkWorld">The tiles.</param>
    public ChestHalvesReader(ChunkWorld2D chunkWorld)
    {
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _ownerOf = this.OwnerOf;
    }

    /// <summary>Gets whether a structure of the kind holds a chest's slots.</summary>
    public static bool IsChestKind(StructureKind kind) =>
        kind is StructureKind.WoodChest or StructureKind.CryptChest or StructureKind.MinerCache or StructureKind.OldChest or StructureKind.SeaChest;

    /// <summary>Gets the owner of the structure on the tile, or 0 when it has none.</summary>
    public ulong OwnerOf(int tileX, int tileY) =>
        _chunkWorld.Records.TryGetRecord(tileX, tileY, out StructureRecord record) ? record.OwnerId : 0UL;

    /// <summary>Gets the chest standing on the tile, ruined or not.</summary>
    public bool TryGetChest(int tileX, int tileY, out StructureTile structure) =>
        _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out structure) && IsChestKind(structure.Type);

    /// <summary>Gets whether the chest on the tile lets the actor in: one that names who may open it lets only them.</summary>
    public bool LetsIn(ulong actorId, int tileX, int tileY) =>
        !this.TryGetContents(tileX, tileY, out ChestState? chest) || chest!.Openers.Length == 0 || chest.Openers.AsSpan().Contains(actorId);

    /// <summary>Gets the pairing of the wooden chest on the tile.</summary>
    public ChestPair PairOf(int tileX, int tileY) => ChestPairing.Resolve(_chunkWorld.Buildings, tileX, tileY, _ownerOf);

    /// <summary>
    /// Resolves a chest tile to its halves: a double chest only while both chunks are there; <see langword="false"/> when
    /// the chunk of its primary half is not.
    /// </summary>
    public bool TryGetHalves(int tileX, int tileY, StructureKind kind, out ChestHalves halves)
    {
        halves = default;
        ChestPair single = new(tileX, tileY, tileX, tileY, false, ChestHalfKind.Standalone);
        ChestPair pair = kind == StructureKind.WoodChest ? this.PairOf(tileX, tileY) : single;
        ChunkDelta? secondaryDelta = null;
        if (pair.IsDouble && !this.TryGetDelta(pair.SecondaryX, pair.SecondaryY, out secondaryDelta))
        {
            pair = single;
            secondaryDelta = null;
        }

        if (!this.TryGetDelta(pair.PrimaryX, pair.PrimaryY, out ChunkDelta? primaryDelta))
        {
            return false;
        }

        _ = primaryDelta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(pair.PrimaryX), Chunk2D.ToLocalCoord(pair.PrimaryY), out ChestState? primary);
        ChestState? secondary = null;
        if (pair.IsDouble && secondaryDelta is not null)
        {
            _ = secondaryDelta.Contents.TryGetChest(Chunk2D.ToLocalCoord(pair.SecondaryX), Chunk2D.ToLocalCoord(pair.SecondaryY), out secondary);
        }

        halves = new ChestHalves(pair, primaryDelta, primary, secondaryDelta, secondary);
        return true;
    }

    /// <summary>Gets the chunk of the tile, when it holds any change.</summary>
    public bool TryGetDelta(int tileX, int tileY, out ChunkDelta? delta) =>
        _chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out delta) && delta is not null;

    /// <summary>Gets what the tile alone stores; <see langword="false"/> when nothing was ever put in it.</summary>
    public bool TryGetContents(int tileX, int tileY, out ChestState? chest)
    {
        chest = null;
        return this.TryGetDelta(tileX, tileY, out ChunkDelta? delta) &&
               delta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out chest) &&
               chest is not null;
    }
}
