// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Currency;
using Carbon.Economy.Series;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Enhancement;

/// <summary>
/// One attempt of a forge series (ADR-197 D2): each rolls on a stream of its own, the picked scroll is spent only where it
/// applies, and the series ends when an attempt raises the item a level or breaks it. <see cref="ForgeSeries"/> has
/// checked the first attempt before.
/// </summary>
internal struct ForgeSeriesStep(
    ItemRules rules, Wallet wallet, InventoryContainer inventory, ForgeSeriesOrder order, GameplayKey key, ulong tick, ulong ownerId,
    ulong nonce, ForgeSeriesReport report) : ISeriesStep
{
    /// <summary>Gets the number of the last roll stream taken.</summary>
    public ulong Nonce { get; private set; } = nonce;

    public readonly SeriesStop Shortage()
    {
        ForgeReadiness readiness = ForgeEnhancer.Examine(
            rules, wallet, inventory, order.SlotIndex, this.ScrollForNext(), out _, out _);
        return readiness switch
        {
            ForgeReadiness.Ready => SeriesStop.None,
            ForgeReadiness.ShortOfGold => SeriesStop.ShortOfGold,
            ForgeReadiness.ShortOfMaterial => SeriesStop.ShortOfMaterial,
            ForgeReadiness.ShortOfProtection => SeriesStop.ShortOfProtection,
            // An item an attempt left unraised can be forged again, and a scroll that does not apply is not taken.
            ForgeReadiness.NotForgeable or ForgeReadiness.ScrollMisfit or _ =>
                throw new InvalidOperationException($"A forge series cannot go on from {readiness}."),
        };
    }

    public SeriesStop Attempt()
    {
        ItemSlot target = inventory.GetSlot(order.SlotIndex);
        _ = ItemEnhancementPolicy.TryGetStep(rules, in target, out EnhancementStep? row);
        uint scroll = this.ScrollForNext();
        DeterministicRandom random = ForgeEnhancer.CreateRandom(key, tick, ownerId, ++this.Nonce);
        ForgeAttempt attempt = ForgeEnhancer.TryEnhance(rules, wallet, inventory, order.SlotIndex, scroll, ref random, tick);
        report.Add(in attempt, row!);
        return attempt.IsDestroyed ? SeriesStop.Broken
            : attempt.Outcome == EnhancementOutcome.Success ? SeriesStop.Reached
            : SeriesStop.None;
    }

    // A dropped item may stand where the scroll has nothing to keep: that attempt runs without it.
    private readonly uint ScrollForNext()
    {
        ItemSlot target = inventory.GetSlot(order.SlotIndex);
        return ItemEnhancementPolicy.TryGetStep(rules, in target, out EnhancementStep? row) &&
            rules.Enhancement.TryGetProtectionFor(order.ProtectionItemId, row, out _)
                ? order.ProtectionItemId
                : 0U;
    }
}
