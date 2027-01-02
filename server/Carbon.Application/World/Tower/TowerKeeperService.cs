// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.Persistence;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;
using Carbon.Economy.Tower;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Tower;

/// <summary>
/// The desk of one world's Tower Keeper (ADR-225): the progress it tells, what waits and is taken there, and, in the tower
/// world, the pay of a floor handed to its climber.
/// </summary>
internal sealed class TowerKeeperService(
    Lock gate,
    TowerKeeperReach reach,
    TowerPayout payout,
    TowerLedger ledger,
    TowerPayNews news,
    TowerHolds holds,
    ILogger logger) : IClosesWithWorld
{
    private readonly AnsweredQueue<Payment, Paid> _payments = new();
    private Func<Payment, Paid>? _pay;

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
            return payout.IsLocked(connectionId);
        }
    }

    /// <summary>The progress, what waits and the gold and bags of the heights, as the tower window shows them.</summary>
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

        return Progress(table, row);
    }

    /// <summary>
    /// Takes everything that waits. It leaves the store first, so two requests cannot both be paid; what then does not fit
    /// is put back.
    /// </summary>
    public async Task<TowerStatusSnapshot> ClaimTowerRewardAsync(ulong connectionId, ulong npcNetworkId)
    {
        Guid characterId;
        lock (gate)
        {
            TowerError error = reach.ValidateLocked(connectionId, npcNetworkId, out PlayerState? state);
            if (error == TowerError.None && payout.IsLocked(connectionId))
            {
                error = TowerError.BagFrozen;
            }

            if (error != TowerError.None)
            {
                return Refuse(error);
            }

            characterId = state!.SourceCharacter.Id;
        }

        TowerProgressRecord taken;
        try
        {
            taken = await ledger.TakeWaitingAsync(characterId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.StoreFailed(ex, "Tower progress");
            return Refuse(TowerError.Unavailable);
        }

        if (!taken.HasWaiting)
        {
            return Refuse(TowerError.NothingWaiting);
        }

        // ADR-017: the wallet and the bag change on the tick.
        Paid paid = await _payments.SubmitAsync(new Payment(connectionId, npcNetworkId, characterId, taken)).ConfigureAwait(false);
        TowerProgressRecord rest = paid.Ran ? paid.Rest : taken;
        bool held = await holds.TryHoldAsync(characterId, 0, rest).ConfigureAwait(false);
        TowerError refused = TowerError.None;
        if (!paid.Ran || !held)
        {
            refused = TowerError.Unavailable;
        }
        else if (paid.Error != TowerError.None)
        {
            refused = paid.Error;
        }
        else if (rest.HasWaiting)
        {
            refused = rest.WaitingItems is { Count: > 0 } ? TowerError.InventoryFull : TowerError.WalletCapReached;
        }

        TowerStatusSnapshot progress = await this.QueryTowerAsync(characterId).ConfigureAwait(false);
        return progress with { Error = refused, Status = refused == TowerError.None ? OpStatus.Ok : StatusOf(refused) };
    }

    /// <summary>Hands a floor's pay to its climber; what cannot be held, or has no climber any more, waits at the keeper.</summary>
    public async Task DeliverAsync(Guid characterId, TowerPaidFloor floor)
    {
        try
        {
            TowerProgressRecord taken = await ledger.TakeWaitingAsync(characterId, floor.Pay).ConfigureAwait(false);
            if (!taken.HasWaiting)
            {
                return;
            }

            Paid paid = await _payments.SubmitAsync(new Payment(0UL, 0UL, characterId, taken)).ConfigureAwait(false);
            bool held = await holds.TryHoldAsync(characterId, floor.Floor, paid.Ran ? paid.Rest : taken).ConfigureAwait(false);

            // Without the write there is nothing true to say of what waits.
            if (paid.Handed && held)
            {
                // Told only now: what the climber hears waits at the keeper is there to be taken.
                lock (gate)
                {
                    news.TellLocked(characterId, floor, paid.Rest.HasWaiting);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.StoreFailed(ex, "Tower pay");
        }
    }

    /// <summary>Pays what waits for a tick.</summary>
    public void DrainTowerPaymentsLocked() => _payments.Drain(_pay ??= this.PayLocked);

    /// <summary>Answers the payments a stopping world makes no more, waiting or later, so they are put back.</summary>
    public void FailPending() => _payments.Close(default);

    /// <inheritdoc/>
    public void CloseLocked()
    {
    }

    private Paid PayLocked(Payment payment)
    {
        if (payment.NpcNetworkId != 0UL)
        {
            TowerError error = reach.ValidateLocked(payment.ConnectionId, payment.NpcNetworkId, out PlayerState? asker);
            if (error == TowerError.None && asker!.SourceCharacter.Id != payment.CharacterId)
            {
                error = TowerError.InvalidRequest;
            }

            return error == TowerError.None
                ? new Paid(true, TowerError.None, payout.Pay(payment.ConnectionId, asker!, payment.Owed))
                : new Paid(true, error, payment.Owed);
        }

        return news.TryFindClimber(payment.CharacterId, out ulong connectionId, out PlayerState climber)
            ? new Paid(true, TowerError.None, payout.Pay(connectionId, climber, payment.Owed), Handed: true)
            : new Paid(true, TowerError.None, payment.Owed);
    }

    private static TowerStatusSnapshot Progress(TowerTable table, TowerProgressRecord row)
    {
        return new TowerStatusSnapshot(
            OpStatus.Ok,
            TowerError.None,
            IsReply: true,
            TowerPhase.None,
            TowerEndReason.None,
            0,
            0,
            0,
            LimitSeconds: (ushort)Math.Min(table.FloorSeconds, ushort.MaxValue),
            HighestFloor: (ushort)Math.Clamp(row.HighestFloor, 0, ushort.MaxValue),
            Gold: (int)Math.Min(row.WaitingGold, int.MaxValue),
            Items: TowerPayNews.Wire(row.WaitingItems),
            Heights: Heights(table));
    }

    // The gold and the bags of each height: what a bag holds is not told (ADR-230 D5).
    private static TowerHeightWire[] Heights(TowerTable table)
    {
        TowerHeightWire[] heights = new TowerHeightWire[table.Heights.Count];
        for (int i = 0; i < heights.Length; i++)
        {
            TowerHeight height = table.Heights[i];
            heights[i] = new TowerHeightWire
            {
                FromFloor = (ushort)height.FromFloor,
                Gold = (int)height.Gold,
                ChestGold = (int)height.ChestGold,
                Bag = (ushort)height.Bag,
                GemBag = (ushort)height.GemBag,
            };
        }

        return heights;
    }

    private static OpStatus StatusOf(TowerError error)
    {
        if (error == TowerError.OutOfRange)
        {
            return OpStatus.OutOfRange;
        }

        if (error == TowerError.InventoryFull)
        {
            return OpStatus.InventoryFull;
        }

        return error == TowerError.BagFrozen ? OpStatus.Forbidden : OpStatus.Conflict;
    }

    private static TowerStatusSnapshot Refuse(TowerError error) => TowerStatusSnapshot.Refused(StatusOf(error), error);

    // With an NPC it is a claim at the keeper; without one, a floor's pay on its way to the climber.
    private readonly record struct Payment(ulong ConnectionId, ulong NpcNetworkId, Guid CharacterId, TowerProgressRecord Owed);

    // Not run is the answer of a closed queue: nothing was handed over. Handed says a floor's pay found its climber.
    private readonly record struct Paid(bool Ran, TowerError Error, TowerProgressRecord Rest, bool Handed = false);
}
