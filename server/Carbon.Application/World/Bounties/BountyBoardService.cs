// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Persistence;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Common;
using Carbon.Economy.Bounties;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// The bounty board of one world (ADR-077): loads the hero's day outside the world lock, runs the request on the tick
/// (<see cref="BountyCommands"/>) and answers with the board as it is then.
/// </summary>
internal sealed class BountyBoardService(
    Lock gate,
    PlayerRegistry players,
    BountyProgressBook? book,
    BountyToday today,
    BountyGoldCap goldCap,
    WorldCommandQueue commands,
    ILogger logger)
    : IWorldBountyService
{
    public async ValueTask<WorldBountyOutcome> SubmitBountyActionAsync(
        ulong connectionId,
        BountyActionKind action,
        byte slotIndex,
        int tileX,
        int tileY,
        CancellationToken ct = default)
    {
        Guid characterId;
        int dayNumber;
        lock (gate)
        {
            if (book is null || !players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return new WorldBountyOutcome(OpStatus.NotFound, 0, []);
            }

            characterId = state.SourceCharacter.Id;
            dayNumber = today.Day;
        }

        try
        {
            await book.Loader.EnsureAsync(characterId, dayNumber, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException && ex is not OperationCanceledException)
        {
            logger.StoreFailed(ex, "Bounty", characterId);
            return new WorldBountyOutcome(OpStatus.NotFound, dayNumber, []);
        }

        OpStatus status = action switch
        {
            BountyActionKind.Query => OpStatus.Ok,
            BountyActionKind.Accept => await this.RunOnTickAsync(WorldCommandKind.BountyAccept, connectionId, slotIndex, tileX, tileY, dayNumber).ConfigureAwait(false),
            BountyActionKind.Abandon => await this.RunOnTickAsync(WorldCommandKind.BountyAbandon, connectionId, slotIndex, tileX, tileY, dayNumber).ConfigureAwait(false),
            BountyActionKind.Claim => await this.RunOnTickAsync(WorldCommandKind.BountyClaim, connectionId, slotIndex, tileX, tileY, dayNumber).ConfigureAwait(false),
            BountyActionKind.None or _ => OpStatus.Invalid,
        };

        // A claim is not written here: its board is saved with the pay, by the world's save (ADR-175 D7).
        if (status == OpStatus.Ok && action is BountyActionKind.Accept or BountyActionKind.Abandon)
        {
            try
            {
                await book.Writer.FlushAsync(only: null, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException && ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Immediate bounty persistence flush failed for character {CharacterId}; dirty records remain queued for tick flush.", characterId);
            }
        }

        // The board as it is now, a read like any other.
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return new WorldBountyOutcome(OpStatus.NotFound, dayNumber, []);
            }

            (int shown, byte turnsUsed, BountyContractEntry[] entries) = book.Show(characterId, players, dayNumber, goldCap.Of(state.Power));
            return new WorldBountyOutcome(status, shown, entries, turnsUsed, BountyDay.MaxTurns);
        }
    }

    private async ValueTask<OpStatus> RunOnTickAsync(WorldCommandKind kind, ulong connectionId, byte slotIndex, int tileX, int tileY, int dayNumber)
    {
        WorldMutationOutcome outcome = await commands.SubmitTileSlotAsync(kind, connectionId, tileX, tileY, slotIndex, dayNumber).ConfigureAwait(false);
        return outcome.Status;
    }
}
