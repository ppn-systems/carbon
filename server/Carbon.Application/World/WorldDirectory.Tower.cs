// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Tower;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

/// <summary>Routes the challenge tower between the hub and the tower world (ADR-095).</summary>
public sealed partial class WorldDirectory
{
    private AuthoritativeWorld? _towerWorld;

    private void AttachTower()
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].IsTowerWorld)
            {
                _towerWorld = _worldList[i];
                _towerWorld.SetTowerReturnCallback(this.ReturnFromTowerAsync);
            }
        }
    }

    /// <summary>
    /// Sends a character saved in the tower to Skyhaven unless their run is still waiting for them (ADR-095 D4, D8).
    /// </summary>
    private CharacterRecord LeaveEndedTowerRun(CharacterRecord character)
    {
        if (_towerWorld is null ||
            !string.Equals(character.WorldId, _towerWorld.WorldId, StringComparison.OrdinalIgnoreCase) ||
            _towerWorld.HasTowerRun(character.Id))
        {
            return character;
        }

        Vector2 spawn = this.DefaultWorld.DefaultSpawnWorldPosition;
        return character with { WorldId = _defaultWorldId, PositionX = spawn.X, PositionY = spawn.Y };
    }

    private async Task ReturnFromTowerAsync(ulong connectionId)
    {
        if (!ReferenceEquals(this.ResolveForConnection(connectionId), _towerWorld))
        {
            return;
        }

        try
        {
            _ = await this.ExecuteWorldTransferAsync(
                connectionId,
                _defaultWorldId,
                requirePortalTile: null,
                this.DefaultWorld.DefaultSpawnWorldPosition,
                notifyOutbound: true,
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The player has arrived; only the save failed, and the next flush retries it.
            _logger?.LogWarning(ex, "Saving a player returned from the tower failed.");
        }
    }

    /// <inheritdoc/>
    public async ValueTask<TowerStatusSnapshot> SubmitTowerCommandAsync(ulong connectionId, TowerAction action, ulong npcNetworkId, byte floor)
    {
        AuthoritativeWorld source = this.ResolveForConnection(connectionId);
        if (_towerWorld is null)
        {
            return TowerStatusSnapshot.Refused(OpStatus.NotFound, TowerError.Unavailable);
        }

        if (action == TowerAction.Leave)
        {
            return ReferenceEquals(source, _towerWorld) && _towerWorld.TryLeaveTower(connectionId)
                ? new TowerStatusSnapshot(OpStatus.Ok, TowerError.None, IsReply: true, TowerPhase.Ended, TowerEndReason.Left, 0, 0, 0)
                : TowerStatusSnapshot.Refused(OpStatus.Invalid, TowerError.InvalidRequest);
        }

        if (action is not (TowerAction.Query or TowerAction.Enter or TowerAction.Claim) || ReferenceEquals(source, _towerWorld))
        {
            return TowerStatusSnapshot.Refused(OpStatus.Invalid, TowerError.InvalidRequest);
        }

        TowerError error = source.ValidateTowerKeeper(connectionId, npcNetworkId, out Guid characterId);
        if (error != TowerError.None)
        {
            return TowerStatusSnapshot.Refused(error == TowerError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Invalid, error);
        }

        int unsavedBest = _towerWorld.GetUnsavedTowerBest(characterId);
        if (action == TowerAction.Claim)
        {
            return await source.ClaimTowerRewardAsync(connectionId, npcNetworkId, floor, unsavedBest).ConfigureAwait(false);
        }

        return action == TowerAction.Enter
            ? await this.EnterTowerAsync(source, connectionId, characterId, floor, unsavedBest).ConfigureAwait(false)
            : await source.QueryTowerAsync(characterId, unsavedBest).ConfigureAwait(false);
    }

    private async ValueTask<TowerStatusSnapshot> EnterTowerAsync(
        AuthoritativeWorld source,
        ulong connectionId,
        Guid characterId,
        byte floor,
        int unsavedBest)
    {
        TowerStatusSnapshot progress = await source.QueryTowerAsync(characterId, unsavedBest).ConfigureAwait(false);
        if (progress.Status != OpStatus.Ok)
        {
            return progress;
        }

        if (!TowerRules.CanStartAt(floor, progress.HighestFloor))
        {
            return TowerStatusSnapshot.Refused(OpStatus.Conflict, TowerError.FloorLocked);
        }

        if (_shutdownDoors.IsClosed)
        {
            return TowerStatusSnapshot.Refused(OpStatus.Forbidden, TowerError.InvalidRequest);
        }

        // ADR-085 D5: a climber whose saves a commit holds, or whose bag a trade or duel locks, stays where they are.
        if (source.IsTowerEntryLocked(connectionId))
        {
            return TowerStatusSnapshot.Refused(OpStatus.Forbidden, TowerError.BagFrozen);
        }

        AuthoritativeWorld tower = _towerWorld!;
        TowerError error = tower.TryReserveTowerArena(characterId, floor, out Vector2 entry);
        if (error != TowerError.None)
        {
            return TowerStatusSnapshot.Refused(OpStatus.Conflict, error);
        }

        bool started = false;
        try
        {
            WorldTransferOutcome transfer = await this.ExecuteWorldTransferAsync(
                connectionId,
                tower.WorldId,
                requirePortalTile: null,
                entry,
                notifyOutbound: true,
                CancellationToken.None,
                intoTower: true).ConfigureAwait(false);
            started = transfer.Status == OpStatus.Ok && tower.StartTowerRun(characterId, connectionId);
        }
        finally
        {
            // A climber who did arrive is picked up by StartTowerRun; otherwise the arena is freed again.
            if (!started)
            {
                if (ReferenceEquals(this.ResolveForConnection(connectionId), tower))
                {
                    started = tower.StartTowerRun(characterId, connectionId);
                }
                else
                {
                    tower.ReleaseTowerRun(characterId);
                }
            }
        }

        return started
            ? new TowerStatusSnapshot(OpStatus.Ok, TowerError.None, IsReply: true, TowerPhase.Fighting, TowerEndReason.None, floor, 0, 0)
            : TowerStatusSnapshot.Refused(OpStatus.Conflict, TowerError.InvalidRequest);
    }
}
