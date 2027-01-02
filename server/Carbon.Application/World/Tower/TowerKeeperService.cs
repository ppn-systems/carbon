// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.Persistence;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Replication;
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
    BagLocks bags,
    PlayerRegistry players,
    OutboundTickBuffer outbound,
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
            return bags.IsBagLocked(connectionId);
        }
    }

    /// <summary>The progress, what waits and what the heights pay, as the tower window shows them.</summary>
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
            if (error == TowerError.None && bags.IsBagLocked(connectionId))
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
        Paid paid = await _payments.SubmitAsync(new Payment(connectionId, npcNetworkId, characterId, taken, Floor: 0, default)).ConfigureAwait(false);
        TowerProgressRecord rest = paid.Ran ? paid.Rest : taken;
        await this.HoldAsync(characterId, rest).ConfigureAwait(false);
        TowerError refused = TowerError.None;
        if (!paid.Ran)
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

            Paid paid = await _payments.SubmitAsync(new Payment(0UL, 0UL, characterId, taken, floor.Floor, floor.Pay)).ConfigureAwait(false);
            await this.HoldAsync(characterId, paid.Ran ? paid.Rest : taken).ConfigureAwait(false);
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

    private async Task HoldAsync(Guid characterId, TowerProgressRecord rest)
    {
        if (!rest.HasWaiting)
        {
            return;
        }

        try
        {
            await ledger.HoldAsync(characterId, rest).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // What was taken is lost rather than paid twice.
            logger.StoreFailed(ex, "Tower progress");
        }
    }

    private Paid PayLocked(Payment payment)
    {
        if (payment.Floor == 0)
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

        foreach (KeyValuePair<ulong, PlayerState> climber in players)
        {
            if (climber.Value.SourceCharacter.Id == payment.CharacterId)
            {
                TowerProgressRecord rest = payout.Pay(climber.Key, climber.Value, payment.Owed);
                outbound.Pending.TowerStatuses.Add((climber.Key, Notice(payment.Floor, payment.Rolled, rest.HasWaiting)));
                return new Paid(true, TowerError.None, rest);
            }
        }

        return new Paid(true, TowerError.None, payment.Owed);
    }

    private static TowerStatusSnapshot Notice(int floor, TowerProgressRecord rolled, bool held) =>
        new(
            OpStatus.Ok,
            TowerError.None,
            IsReply: false,
            TowerPhase.None,
            TowerEndReason.None,
            0,
            0,
            0,
            PaidFloor: (ushort)floor,
            Gold: (int)Math.Min(rolled.WaitingGold, int.MaxValue),
            IsHeld: held,
            Items: Wire(rolled.WaitingItems));

    private static TowerItemWire[] Wire(IReadOnlyList<TowerHolding>? items)
    {
        TowerItemWire[] wired = new TowerItemWire[items?.Count ?? 0];
        for (int i = 0; i < wired.Length; i++)
        {
            wired[i] = new TowerItemWire { ItemId = (ushort)items![i].ItemId, Count = (ushort)Math.Min(items[i].Count, ushort.MaxValue) };
        }

        return wired;
    }

    private static TowerStatusSnapshot Progress(TowerTable table, TowerProgressRecord row)
    {
        (TowerHeightWire[] heights, TowerItemWire[] items) = Heights(table);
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
            Items: Wire(row.WaitingItems),
            Heights: heights,
            ChestItems: items);
    }

    // What a chest can hold, without the chances: the sure gems first, then everything else its table names.
    private static (TowerHeightWire[] Heights, TowerItemWire[] Items) Heights(TowerTable table)
    {
        TowerHeightWire[] heights = new TowerHeightWire[table.Heights.Count];
        List<TowerItemWire> items = [];
        for (int i = 0; i < heights.Length; i++)
        {
            TowerHeight height = table.Heights[i];
            int first = items.Count;
            List<uint> drawn = [];
            foreach (TowerLoot loot in height.Chest)
            {
                foreach (uint id in loot.Items)
                {
                    if (!drawn.Contains(id))
                    {
                        drawn.Add(id);
                    }
                }
            }

            // A gem can be both the sure one and a drawn one, and the floors without a sure gem show only the drawn.
            foreach (uint id in (IEnumerable<uint>)[.. height.SureGems, .. drawn])
            {
                items.Add(new TowerItemWire { ItemId = (ushort)id });
            }

            heights[i] = new TowerHeightWire
            {
                FromFloor = (ushort)height.FromFloor,
                Gold = (int)height.Gold,
                ChestGold = (int)height.ChestGold,
                Picks = (byte)height.Picks,
                Items = (byte)(items.Count - first),
                SureGems = (byte)height.SureGems.Count,
            };
        }

        return (heights, [.. items]);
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

    // Floor 0 is a claim at the keeper; any other is that floor's pay on its way to the climber.
    private readonly record struct Payment(
        ulong ConnectionId, ulong NpcNetworkId, Guid CharacterId, TowerProgressRecord Owed, int Floor, TowerProgressRecord Rolled);

    // Not run is the answer of a closed queue: nothing was handed over.
    private readonly record struct Paid(bool Ran, TowerError Error, TowerProgressRecord Rest);
}
