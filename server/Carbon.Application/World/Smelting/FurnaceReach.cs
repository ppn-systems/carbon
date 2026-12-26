// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;
using System;
using System.Numerics;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Smelting;

/// <summary>
/// Who may use which furnace from where: a living player within station reach of a furnace that they may use, which for an
/// owned one is decided by <see cref="StructureAccess"/> as for a chest (ADR-053). Call under the world lock.
/// </summary>
internal sealed class FurnaceReach(
    PlayerRegistry players,
    WorldSimulation simulation,
    ChunkWorld2D chunkWorld,
    IBuildPermissions permissions,
    FurnaceTiles tiles,
    float tileSize)
{
    private readonly PlayerRegistry _players = players ?? throw new ArgumentNullException(nameof(players));
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly ChunkWorld2D _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
    private readonly IBuildPermissions _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
    private readonly FurnaceTiles _tiles = tiles ?? throw new ArgumentNullException(nameof(tiles));

    /// <summary>Judges a request for the furnace on a tile.</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the furnace.</param>
    /// <param name="tileY">World tile Y of the furnace.</param>
    /// <param name="state">The player.</param>
    /// <param name="delta">The delta of the furnace tile.</param>
    /// <param name="furnace">What the furnace holds.</param>
    /// <returns><see cref="OpStatus.Ok"/> or the refusal.</returns>
    public OpStatus Resolve(
        ulong connectionId, int tileX, int tileY, out PlayerState? state, out ChunkDelta? delta, out FurnaceState furnace)
    {
        delta = null;
        furnace = default;
        if (!_players.TryGetByConnection(connectionId, out state) || state.IsDead || !_simulation.Entities.HasTransform(state.Entity))
        {
            return OpStatus.Forbidden;
        }

        if (!_tiles.TryGet(tileX, tileY, out delta, out FurnaceState standing))
        {
            return OpStatus.NotFound;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        if (!StationReach.CanReachTile(_chunkWorld.Buildings, position, tileSize, tileX, tileY, StationReach.StructureTiles))
        {
            return OpStatus.OutOfRange;
        }

        if (!this.MayUse(state, tileX, tileY))
        {
            return OpStatus.Forbidden;
        }

        furnace = standing;
        return OpStatus.Ok;
    }

    /// <summary>Gets whether the player may use the furnace on the tile, near or far.</summary>
    public bool MayUse(PlayerState state, int tileX, int tileY) =>
        StructureAccess.MayUse(_chunkWorld.Construction, _permissions, StructureOwners.OwnerIdOf(state.SourceCharacter.Id), tileX, tileY);
}
