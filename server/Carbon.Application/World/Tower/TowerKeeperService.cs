// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Tower;

/// <summary>The desk of one world's Tower Keeper (ADR-095): the progress it tells and the weekly milestones it pays.</summary>
internal sealed class TowerKeeperService(
    Lock gate,
    TowerKeeperReach reach,
    TowerPayout payout,
    TowerLedger ledger,
    BagLocks bags,
    TimeProvider time,
    ILogger logger)
{
    private readonly ConcurrentQueue<PendingPayment> _payments = new();

    /// <summary>Checks that the player is alive and next to the Tower Keeper of this world.</summary>
    public TowerError ValidateTowerKeeper(ulong connectionId, ulong npcNetworkId, out Guid characterId)
    {
        lock (gate)
        {
            TowerError error = reach.ValidateLocked(connectionId, npcNetworkId, out PlayerState? state);
            characterId = state?.SourceCharacter.Id ?? Guid.Empty;
            return error;
        }
    }

    /// <summary>Whether a frozen bag keeps the player from starting a run.</summary>
    public bool IsTowerEntryLocked(ulong connectionId)
    {
        lock (gate)
        {
            return bags.IsBagLocked(connectionId);
        }
    }

    /// <summary>The progress and weekly rewards shown in the tower window.</summary>
    public async Task<TowerStatusSnapshot> QueryTowerAsync(Guid characterId)
    {
        TowerTable? table;
        lock (gate)
        {
            table = reach.Table;
        }

        if (table is null)
        {
            return TowerStatusSnapshot.Refused(OpStatus.NotFound, TowerError.Unavailable);
        }

        TowerProgressRecord row;
        try
        {
            row = await ledger.LoadTowerProgressAsync(characterId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.StoreFailed(ex, "Tower progress");
            return TowerStatusSnapshot.Refused(OpStatus.Conflict, TowerError.Unavailable);
        }

        return Progress(table, row.HighestFloor, row.ClaimedIn(TowerRules.WeekOf(time.GetUtcNow())));
    }

    private static TowerStatusSnapshot Progress(TowerTable table, int highestFloor, int claimedMask)
    {
        TowerRewardWire[] rewards = new TowerRewardWire[TowerRules.MilestoneCount];
        for (int i = 0; i < rewards.Length; i++)
        {
            rewards[i] = Reward(table.Bands[i]);
        }

        return new TowerStatusSnapshot(
            OpStatus.Ok,
            TowerError.None,
            IsReply: true,
            TowerPhase.None,
            TowerEndReason.None,
            0,
            0,
            0,
            (byte)highestFloor,
            (byte)claimedMask,
            rewards);
    }

    // A band holds at most two items; a missing one is 0 of item 0.
    private static (ushort Id, ushort Count) ItemAt(TowerBand band, int index) =>
        index < band.Items.Count ? ((ushort)band.Items[index].ItemId, (ushort)band.Items[index].Count) : default;

    private static TowerRewardWire Reward(TowerBand band)
    {
        (ushort firstId, ushort firstCount) = ItemAt(band, 0);
        (ushort secondId, ushort secondCount) = ItemAt(band, 1);
        return new TowerRewardWire
        {
            Gold = (int)Math.Min(band.Gold, int.MaxValue),
            FirstItemId = firstId,
            FirstItemCount = firstCount,
            SecondItemId = secondId,
            SecondItemCount = secondCount,
        };
    }

    /// <summary>
    /// Pays this week's reward of one milestone. The claim is marked in the store first, so two requests cannot both be paid;
    /// a reward that then cannot be paid takes the mark back.
    /// </summary>
    public async Task<TowerStatusSnapshot> ClaimTowerRewardAsync(ulong connectionId, ulong npcNetworkId, byte floor)
    {
        if (floor == 0 || floor > TowerRules.FloorCount || !TowerRules.IsBossFloor(floor))
        {
            return TowerStatusSnapshot.Refused(OpStatus.Invalid, TowerError.InvalidRequest);
        }

        int index = (floor / TowerRules.MilestoneFloors) - 1;
        Guid characterId;
        TowerTable table;
        TowerBand band;
        lock (gate)
        {
            TowerError error = reach.ValidateLocked(connectionId, npcNetworkId, out PlayerState? state);
            if (error != TowerError.None)
            {
                return Refuse(error);
            }

            characterId = state!.SourceCharacter.Id;
            table = reach.Table!;
            band = table.Bands[index];
            error = payout.Check(connectionId, state, band);
            if (error != TowerError.None)
            {
                return Refuse(error);
            }
        }

        int week = TowerRules.WeekOf(time.GetUtcNow());
        TowerProgressRecord row;
        try
        {
            row = await ledger.LoadTowerProgressAsync(characterId).ConfigureAwait(false);
            if (row.HighestFloor < floor)
            {
                return Refuse(TowerError.NotReached);
            }

            if (!await ledger.TryClaimAsync(characterId, week, 1 << index).ConfigureAwait(false))
            {
                return Refuse(TowerError.AlreadyClaimed);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.StoreFailed(ex, "Tower progress");
            return Refuse(TowerError.Unavailable);
        }

        // ADR-017: the wallet and the bag change on the tick.
        PendingPayment payment = new(connectionId, npcNetworkId, characterId, band);
        _payments.Enqueue(payment);
        TowerError paid = await payment.Completion.Task.ConfigureAwait(false);
        if (paid != TowerError.None)
        {
            try
            {
                await ledger.ReleaseClaimAsync(characterId, week, 1 << index).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger.StoreFailed(ex, "Tower progress");
            }

            return Refuse(paid);
        }

        TowerStatusSnapshot progress = await this.QueryTowerAsync(characterId).ConfigureAwait(false);

        // The reward is in the bag: a progress read that fails now must not answer that nothing happened.
        return progress.Status == OpStatus.Ok
            ? progress
            : Progress(table, row.HighestFloor, row.ClaimedIn(week) | (1 << index));

        static TowerStatusSnapshot Refuse(TowerError error)
        {
            OpStatus status = OpStatus.Conflict;
            if (error == TowerError.OutOfRange)
            {
                status = OpStatus.OutOfRange;
            }
            else if (error == TowerError.InventoryFull)
            {
                status = OpStatus.InventoryFull;
            }
            else if (error == TowerError.BagFrozen)
            {
                status = OpStatus.Forbidden;
            }

            return TowerStatusSnapshot.Refused(status, error);
        }
    }

    /// <summary>Pays the claims that are marked and wait for a tick.</summary>
    public void DrainTowerPaymentsLocked()
    {
        while (_payments.TryDequeue(out PendingPayment? payment))
        {
            TowerError error = reach.ValidateLocked(payment.ConnectionId, payment.NpcNetworkId, out PlayerState? state);
            if (error == TowerError.None)
            {
                error = state!.SourceCharacter.Id == payment.CharacterId
                    ? payout.Pay(payment.ConnectionId, state, payment.Band)
                    : TowerError.InvalidRequest;
            }

            _ = payment.Completion.TrySetResult(error);
        }
    }

    /// <summary>Answers the claims a stopping world pays no more, so they are given back.</summary>
    public void FailPendingTowerPayments()
    {
        while (_payments.TryDequeue(out PendingPayment? payment))
        {
            _ = payment.Completion.TrySetResult(TowerError.Unavailable);
        }
    }

    private sealed class PendingPayment(ulong connectionId, ulong npcNetworkId, Guid characterId, TowerBand band)
    {
        public ulong ConnectionId { get; } = connectionId;

        public ulong NpcNetworkId { get; } = npcNetworkId;

        public Guid CharacterId { get; } = characterId;

        public TowerBand Band { get; } = band;

        public TaskCompletionSource<TowerError> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
