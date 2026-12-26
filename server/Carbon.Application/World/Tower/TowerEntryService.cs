// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Tower;

namespace Carbon.Application.World.Tower;

/// <summary>The challenge tower as the Tower Keeper offers it, in whichever world the player stands (ADR-095).</summary>
internal sealed class TowerEntryService
{
    private readonly IWorldJourneys _journeys;
    private readonly IReadOnlyDictionary<string, TowerKeeperService> _keepers;
    private readonly string _towerWorldId;
    private readonly TowerAdmission _tower;
    private readonly ShutdownDoors _doors;

    /// <summary>Initializes the way into one tower.</summary>
    /// <param name="journeys">Takes a climber into the tower.</param>
    /// <param name="keepers">The Keeper of each world, by world id.</param>
    /// <param name="towerWorldId">The tower world.</param>
    /// <param name="tower">The way into its runs.</param>
    /// <param name="doors">A stopping server starts no new run.</param>
    public TowerEntryService(
        IWorldJourneys journeys,
        IReadOnlyDictionary<string, TowerKeeperService> keepers,
        string towerWorldId,
        TowerAdmission tower,
        ShutdownDoors doors)
    {
        _journeys = journeys;
        _keepers = keepers;
        _towerWorldId = towerWorldId;
        _tower = tower;
        _doors = doors;
    }

    /// <summary>Answers one request of a player about the tower.</summary>
    public async ValueTask<TowerStatusSnapshot> SubmitAsync(ulong connectionId, TowerAction action, ulong npcNetworkId, byte floor)
    {
        string sourceId = _journeys.WorldIdOf(connectionId);
        TowerKeeperService keeper = _keepers[sourceId];
        bool inTower = string.Equals(sourceId, _towerWorldId, StringComparison.OrdinalIgnoreCase);
        if (action == TowerAction.Leave)
        {
            return inTower && _tower.TryLeaveTower(connectionId)
                ? new TowerStatusSnapshot(OpStatus.Ok, TowerError.None, IsReply: true, TowerPhase.Ended, TowerEndReason.Left, 0, 0, 0)
                : TowerStatusSnapshot.Refused(OpStatus.Invalid, TowerError.InvalidRequest);
        }

        if (action is not (TowerAction.Query or TowerAction.Enter or TowerAction.Claim) || inTower)
        {
            return TowerStatusSnapshot.Refused(OpStatus.Invalid, TowerError.InvalidRequest);
        }

        TowerError error = keeper.ValidateTowerKeeper(connectionId, npcNetworkId, out Guid characterId);
        if (error != TowerError.None)
        {
            return TowerStatusSnapshot.Refused(error == TowerError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Invalid, error);
        }

        if (action == TowerAction.Claim)
        {
            return await keeper.ClaimTowerRewardAsync(connectionId, npcNetworkId, floor).ConfigureAwait(false);
        }

        return action == TowerAction.Enter
            ? await this.EnterTowerAsync(keeper, connectionId, characterId, floor).ConfigureAwait(false)
            : await keeper.QueryTowerAsync(characterId).ConfigureAwait(false);
    }

    private async ValueTask<TowerStatusSnapshot> EnterTowerAsync(
        TowerKeeperService keeper,
        ulong connectionId,
        Guid characterId,
        byte floor)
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
            WorldTransferOutcome transfer = await _journeys.TravelAsync(
                new WorldJourney(connectionId, _towerWorldId, WorldTransferPurpose.Tower) { Destination = entry }).ConfigureAwait(false);
            started = transfer.Status == OpStatus.Ok && _tower.StartTowerRun(characterId, connectionId);
        }
        finally
        {
            // A climber who did arrive is picked up by StartTowerRun; otherwise the arena is freed again.
            if (!started)
            {
                if (string.Equals(_journeys.WorldIdOf(connectionId), _towerWorldId, StringComparison.OrdinalIgnoreCase))
                {
                    started = _tower.StartTowerRun(characterId, connectionId);
                }
                else
                {
                    _tower.ReleaseTowerRun(characterId);
                }
            }
        }

        return started
            ? new TowerStatusSnapshot(OpStatus.Ok, TowerError.None, IsReply: true, TowerPhase.Fighting, TowerEndReason.None, floor, 0, 0)
            : TowerStatusSnapshot.Refused(OpStatus.Conflict, TowerError.InvalidRequest);
    }
}
