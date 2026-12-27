// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Currency;
using Carbon.Economy.Series;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Gems.Drilling;

/// <summary>
/// One attempt of a drill series (ADR-197 D8): each rolls on a stream of its own, and the series ends when the socket
/// opens. <see cref="DrillSeries"/> has checked the first attempt before.
/// </summary>
internal struct DrillSeriesStep(
    ItemRules rules, Wallet wallet, InventoryContainer inventory, DrillSeriesOrder order, GameplayKey key, ulong tick, ulong ownerId,
    ulong nonce, DrillSeriesReport report) : ISeriesStep
{
    /// <summary>Gets the number of the last roll stream taken.</summary>
    public ulong Nonce { get; private set; } = nonce;

    public readonly SeriesStop Shortage() => SocketDrill.Examine(rules, wallet, inventory, order.SlotIndex) switch
    {
        DrillReadiness.Ready => SeriesStop.None,
        DrillReadiness.ShortOfGold => SeriesStop.ShortOfGold,
        DrillReadiness.ShortOfBit => SeriesStop.ShortOfMaterial,

        // An attempt that opened nothing leaves the same socket to drill.
        DrillReadiness.NotDrillable or _ => throw new InvalidOperationException("A drill series cannot go on without a socket to drill."),
    };

    public SeriesStop Attempt()
    {
        DeterministicRandom random = SocketDrill.CreateRandom(key, tick, ownerId, ++this.Nonce);
        DrillAttempt attempt = SocketDrill.TryDrill(rules, wallet, inventory, order.SlotIndex, ref random, tick);
        report.Add(in attempt);
        return attempt.Opened ? SeriesStop.Reached : SeriesStop.None;
    }
}
