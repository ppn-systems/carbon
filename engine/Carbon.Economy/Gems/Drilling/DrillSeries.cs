// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Currency;
using Carbon.Economy.Series;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Gems.Drilling;

/// <summary>
/// Runs a series of attempts at drilling one socket (ADR-197 D8): the same attempts, rolls and prices as as many single
/// ones, one after another until <see cref="AttemptSeries"/> ends it. The next socket takes a series of its own. The caller
/// holds the world lock, persists and replicates.
/// </summary>
public static class DrillSeries
{
    /// <summary>Runs the series <paramref name="order"/> asks for and writes what it did to <paramref name="report"/>.</summary>
    /// <param name="rules">Item rules holding the drill numbers.</param>
    /// <param name="wallet">Wallet charged the gold fees.</param>
    /// <param name="inventory">Inventory holding the item and the drill bits.</param>
    /// <param name="order">What is asked.</param>
    /// <param name="key">Secret roll key of the tick's epoch (server-only, never the world seed).</param>
    /// <param name="tick">Current server tick.</param>
    /// <param name="ownerId">Character or wallet owner id.</param>
    /// <param name="nonce">The last attempt number taken; advanced by one for every attempt made.</param>
    /// <param name="report">Takes what the series did.</param>
    /// <returns><see cref="OpStatus.Ok"/> once an attempt ran; otherwise why nothing was spent.</returns>
    public static OpStatus Run(
        ItemRules rules,
        Wallet wallet,
        InventoryContainer inventory,
        in DrillSeriesOrder order,
        in GameplayKey key,
        ulong tick,
        ulong ownerId,
        ref ulong nonce,
        DrillSeriesReport report)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(report);
        if (order.MaxAttempts < 1 || (uint)order.SlotIndex >= (uint)inventory.Capacity)
        {
            report.Begin(0U, 0);
            return OpStatus.Invalid;
        }

        ItemSlot target = inventory.GetSlot(order.SlotIndex);
        report.Begin(target.ItemId, (byte)target.Sockets.Drilled);
        DrillReadiness first = SocketDrill.Examine(rules, wallet, inventory, order.SlotIndex);
        if (first != DrillReadiness.Ready)
        {
            return first == DrillReadiness.NotDrillable ? OpStatus.Invalid : OpStatus.Conflict;
        }

        DrillSeriesStep step = new(rules, wallet, inventory, order, key, tick, ownerId, nonce, report);
        SeriesStop stop = AttemptSeries.Run(order.MaxAttempts, ref step, out _);
        nonce = step.Nonce;
        report.End(stop);
        return OpStatus.Ok;
    }
}
