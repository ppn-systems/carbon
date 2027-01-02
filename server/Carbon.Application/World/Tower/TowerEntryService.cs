// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core.Spatial;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;
using Carbon.Items.Tower;

namespace Carbon.Application.World.Tower;

/// <summary>The challenge tower as the Tower Keeper offers it, in whichever world the player stands (ADR-095).</summary>
internal sealed class TowerEntryService
{
    private readonly IWorldJourneys _journeys;
    private readonly ArenaEntry _entry;
    private readonly IReadOnlyDictionary<string, TowerKeeperService> _keepers;
    private readonly string _towerWorldId;
    private readonly TowerAdmission _tower;
    private readonly ShutdownDoors _doors;

    /// <summary>Initializes the way into one tower.</summary>
    /// <param name="journeys">Says which world a climber stands in.</param>
    /// <param name="entry">Takes a climber into the tower.</param>
    /// <param name="keepers">The Keeper of each world, by world id.</param>
    /// <param name="towerWorldId">The tower world.</param>
    /// <param name="tower">The way into its runs.</param>
    /// <param name="doors">A stopping server starts no new run.</param>
    public TowerEntryService(
        IWorldJourneys journeys,
        ArenaEntry entry,
        IReadOnlyDictionary<string, TowerKeeperService> keepers,
        string towerWorldId,
        TowerAdmission tower,
        ShutdownDoors doors)
    {
        _journeys = journeys;
        _entry = entry;
        _keepers = keepers;
        _towerWorldId = towerWorldId;
        _tower = tower;
        _doors = doors;
    }

    /// <summary>Answers with the player's progress and rewards, at the keeper.</summary>
    public async ValueTask<TowerStatusSnapshot> ViewAsync(ulong connectionId, ulong npcNetworkId) =>
        this.TryAtKeeper(connectionId, npcNetworkId, out TowerKeeperService keeper, out Guid characterId, out TowerStatusSnapshot refused)
            ? await keeper.QueryTowerAsync(characterId).ConfigureAwait(false)
            : refused;

    /// <summary>Starts a run on <paramref name="floor"/>.</summary>
    public async ValueTask<TowerStatusSnapshot> EnterAsync(ulong connectionId, ulong npcNetworkId, ushort floor) =>
        this.TryAtKeeper(connectionId, npcNetworkId, out TowerKeeperService keeper, out Guid characterId, out TowerStatusSnapshot refused)
            ? await this.StartAsync(keeper, connectionId, characterId, floor).ConfigureAwait(false)
            : refused;

    /// <summary>Takes what waits at the keeper.</summary>
    public async ValueTask<TowerStatusSnapshot> ClaimAsync(ulong connectionId, ulong npcNetworkId) =>
        this.TryAtKeeper(connectionId, npcNetworkId, out TowerKeeperService keeper, out _, out TowerStatusSnapshot refused)
            ? await keeper.ClaimTowerRewardAsync(connectionId, npcNetworkId).ConfigureAwait(false)
            : refused;

    /// <summary>Ends the rest before the next floor.</summary>
    public TowerStatusSnapshot StartNextFloor(ulong connectionId)
    {
        TowerError error = this.IsInTower(_journeys.WorldIdOf(connectionId))
            ? _tower.TryStartNextFloor(connectionId)
            : TowerError.InvalidRequest;
        return error == TowerError.None
            ? new TowerStatusSnapshot(OpStatus.Ok, TowerError.None, IsReply: true, TowerPhase.Break, TowerEndReason.None, 0, 0, 0)
            : TowerStatusSnapshot.Refused(OpStatus.Invalid, error);
    }

    /// <summary>Takes the player out of its run.</summary>
    public TowerStatusSnapshot Leave(ulong connectionId) =>
        this.IsInTower(_journeys.WorldIdOf(connectionId)) && _tower.TryLeaveTower(connectionId)
            ? new TowerStatusSnapshot(OpStatus.Ok, TowerError.None, IsReply: true, TowerPhase.Ended, TowerEndReason.Left, 0, 0, 0)
            : TowerStatusSnapshot.Refused(OpStatus.Invalid, TowerError.InvalidRequest);

    private bool IsInTower(string worldId) => string.Equals(worldId, _towerWorldId, StringComparison.OrdinalIgnoreCase);

    // Asked from outside the tower, in reach of its keeper.
    private bool TryAtKeeper(ulong connectionId, ulong npcNetworkId, out TowerKeeperService keeper, out Guid characterId, out TowerStatusSnapshot refused)
    {
        string sourceId = _journeys.WorldIdOf(connectionId);
        keeper = _keepers[sourceId];
        characterId = default;
        if (this.IsInTower(sourceId))
        {
            refused = TowerStatusSnapshot.Refused(OpStatus.Invalid, TowerError.InvalidRequest);
            return false;
        }

        TowerError error = keeper.ValidateTowerKeeper(connectionId, npcNetworkId, out characterId);
        refused = error == TowerError.None
            ? default
            : TowerStatusSnapshot.Refused(error == TowerError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Invalid, error);
        return error == TowerError.None;
    }

    private async ValueTask<TowerStatusSnapshot> StartAsync(
        TowerKeeperService keeper,
        ulong connectionId,
        Guid characterId,
        ushort floor)
    {
        TowerStatusSnapshot progress = await keeper.QueryTowerAsync(characterId).ConfigureAwait(false);
        if (progress.Status != OpStatus.Ok)
        {
            return progress;
        }

        if (!TowerRules.CanStartAt(floor, progress.HighestFloor))
        {
            return TowerStatusSnapshot.Refused(OpStatus.Conflict, TowerError.FloorLocked);
        }

        if (_doors.IsClosed)
        {
            return TowerStatusSnapshot.Refused(OpStatus.Forbidden, TowerError.InvalidRequest);
        }

        // ADR-085 D5: a climber whose saves a commit holds, or whose bag a trade or duel locks, stays where they are.
        if (keeper.IsTowerEntryLocked(connectionId))
        {
            return TowerStatusSnapshot.Refused(OpStatus.Forbidden, TowerError.BagFrozen);
        }

        TowerError error = _tower.TryReserveTowerArena(characterId, floor, out Vector2 entry);
        if (error != TowerError.None)
        {
            return TowerStatusSnapshot.Refused(OpStatus.Conflict, error);
        }

        bool started = false;
        try
        {
            started = await _entry.TryEnterAsync(connectionId, entry).ConfigureAwait(false) && _tower.StartTowerRun(characterId, connectionId);
        }
        finally
        {
            // Whoever is not in a run leaves the arena free again.
            if (!started)
            {
                _tower.ReleaseTowerRun(characterId);
            }
        }

        return started
            ? new TowerStatusSnapshot(OpStatus.Ok, TowerError.None, IsReply: true, TowerPhase.Fighting, TowerEndReason.None, floor, 0, 0)
            : TowerStatusSnapshot.Refused(OpStatus.Conflict, TowerError.InvalidRequest);
    }
}
