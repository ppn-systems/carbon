// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Activities;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Common;
using Carbon.Economy.LuckyWheel;
using Carbon.Items.Containers;

namespace Carbon.Application.World.LuckyWheel;

/// <summary>
/// One spin, from the player to the prize (ADR-082). The order of the refusals is: player, bag lock, wheel, number of spins,
/// fortune teller, tickets, bag, purse. A refused spin changes nothing. Called under the world lock.
/// </summary>
internal sealed class LuckyWheelSpin(
    LivingPlayers living,
    BagLocks bags,
    WorldTables tables,
    FortuneTellerReach teller,
    LuckyWheelDraws draws,
    LuckyWheelAward award)
{
    public LuckyWheelSpinReceipt SpinLocked(ulong connectionId, ulong npcNetworkId, byte spinCount)
    {
        if (!living.TryGet(connectionId, out PlayerState? state, out _))
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.Forbidden, LuckyWheelError.InvalidRequest);
        }

        if (bags.IsBagLocked(connectionId))
        {
            return LuckyWheelSpinReceipt.Refused(OpStatus.Forbidden, LuckyWheelError.BagFrozen);
        }

        LuckyWheelRefusal priced = LuckyWheelPayment.Quote(tables.ItemRules, tables.LuckyWheelOdds, spinCount, out LuckyWheelQuote quote);
        if (priced != LuckyWheelRefusal.None)
        {
            return Refused(priced);
        }

        (OpStatus status, LuckyWheelError error) = teller.Check(state.Entity, npcNetworkId);
        if (error != LuckyWheelError.None)
        {
            return LuckyWheelSpinReceipt.Refused(status, error);
        }

        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        Span<ItemSlot> buffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft bag = InventoryDraft.Begin(state.Inventory, buffer, bagLimit);
        LuckyWheelOutcome outcome = draws.PayLocked(in quote, in bag, state);
        if (outcome.Refusal != LuckyWheelRefusal.None)
        {
            return Refused(outcome.Refusal);
        }

        award.ApplyLocked(state, in bag, in outcome);
        return new LuckyWheelSpinReceipt(OpStatus.Ok, LuckyWheelError.None, spinCount, outcome.Wedges);
    }

    private static LuckyWheelSpinReceipt Refused(LuckyWheelRefusal refusal) => refusal switch
    {
        LuckyWheelRefusal.NotConfigured => LuckyWheelSpinReceipt.Refused(OpStatus.NotFound, LuckyWheelError.NotConfigured),
        LuckyWheelRefusal.InvalidSpinCount => LuckyWheelSpinReceipt.Refused(OpStatus.Invalid, LuckyWheelError.InvalidRequest),
        LuckyWheelRefusal.MissingTickets => LuckyWheelSpinReceipt.Refused(OpStatus.Conflict, LuckyWheelError.InsufficientTickets),
        LuckyWheelRefusal.BagFull => LuckyWheelSpinReceipt.Refused(OpStatus.InventoryFull, LuckyWheelError.InventoryFull),
        LuckyWheelRefusal.WalletCapReached => LuckyWheelSpinReceipt.Refused(OpStatus.Conflict, LuckyWheelError.WalletCapReached),
        LuckyWheelRefusal.None or _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "A spin that is not refused has no refusal receipt."),
    };
}
