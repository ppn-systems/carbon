// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Players;
using Carbon.Application.World.SeaPlaces;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

using Carbon.Economy.Vault;

namespace Carbon.Application.World.Storage;

/// <summary>
/// Who may open which chest (ADR-072): a living player within station reach of one they may use. A crypt chest stays shut
/// while its warden lives (ADR-126), a sea chest while a guard of its place does (ADR-211), and the guild chest holds the guild vault (ADR-085), never a shared world chest. Call
/// under the world lock.
/// </summary>
internal sealed class ChestAccess(
    LivingPlayers living,
    ChunkWorld2D chunkWorld,
    IBuildPermissions permissions,
    ChestHalvesReader halves,
    CryptBossLock bossLock,
    SeaChestLock seaLock,
    string worldId)
{
    private readonly LivingPlayers _living = living ?? throw new ArgumentNullException(nameof(living));
    private readonly ChunkWorld2D _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
    private readonly IBuildPermissions _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
    private readonly ChestHalvesReader _halves = halves ?? throw new ArgumentNullException(nameof(halves));
    private readonly CryptBossLock _bossLock = bossLock ?? throw new ArgumentNullException(nameof(bossLock));
    private readonly SeaChestLock _seaLock = seaLock ?? throw new ArgumentNullException(nameof(seaLock));
    private readonly string _worldId = worldId ?? throw new ArgumentNullException(nameof(worldId));

    /// <summary>Judges a request for the chest on a tile.</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the chest.</param>
    /// <param name="tileY">World tile Y of the chest.</param>
    /// <param name="state">The player.</param>
    /// <param name="chest">What the tile resolves to.</param>
    /// <returns><see cref="OpStatus.Ok"/> or the refusal.</returns>
    public OpStatus Resolve(ulong connectionId, int tileX, int tileY, out PlayerState? state, out ChestHalves chest)
    {
        chest = default;
        if (!_living.TryGet(connectionId, out state, out Vector2 position))
        {
            return OpStatus.Forbidden;
        }

        if (!_halves.TryGetChest(tileX, tileY, out StructureTile structure) || structure.IsDestroyed)
        {
            return OpStatus.NotFound;
        }

        if (!_chunkWorld.Hand.ReachesTile(position, tileX, tileY, InteractionReach.Station))
        {
            return OpStatus.OutOfRange;
        }

        // A closed chest says why: the warden still lives, or it is not this player's.
        if (this.IsSealed(tileX, tileY, structure.Type))
        {
            return OpStatus.Conflict;
        }

        if (!this.MayOpen(StructureOwners.OwnerIdOf(state.SourceCharacter.Id), tileX, tileY, structure.Type))
        {
            return OpStatus.Forbidden;
        }

        return _halves.TryGetHalves(tileX, tileY, structure.Type, out chest) ? OpStatus.Ok : OpStatus.NotFound;
    }

    /// <summary>Gets whether the player may have what the chest on the tile holds, wherever they stand.</summary>
    public bool HoldsRight(PlayerState state, int tileX, int tileY) =>
        _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) &&
        this.MayOpen(StructureOwners.OwnerIdOf(state.SourceCharacter.Id), tileX, tileY, structure.Type);

    /// <summary>
    /// Gets whether work of the player may draw from the tile without opening it: a wooden chest that is theirs to open and
    /// not a faction's.
    /// </summary>
    public bool MayDrawFrom(ulong actorId, int tileX, int tileY) =>
        _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) &&
        structure.Type == StructureKind.WoodChest &&
        !structure.IsDestroyed &&
        !StructureOwners.IsFaction(_halves.OwnerOf(tileX, tileY)) &&
        this.MayOpen(actorId, tileX, tileY, structure.Type);

    /// <summary>Gets whether a player may put into the chest: nothing goes into a chest the world fills (ADR-126 D3).</summary>
    public bool TakesDeposits(int tileX, int tileY) =>
        !_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) || !WorldChests.Fills(structure.Type);

    private bool IsSealed(int tileX, int tileY, StructureKind kind) =>
        (kind == StructureKind.CryptChest && _bossLock.IsLocked(tileX, tileY)) ||
        (kind == StructureKind.SeaChest && _seaLock.IsShut(tileX, tileY));

    private bool MayOpen(ulong actorId, int tileX, int tileY, StructureKind kind) =>
        !GuildVaultSite.IsChest(_worldId, tileX, tileY) &&
        !this.IsSealed(tileX, tileY, kind) &&
        _halves.LetsIn(actorId, tileX, tileY) &&
        StructureAccess.MayUse(_chunkWorld.Records, _permissions, actorId, tileX, tileY);
}
