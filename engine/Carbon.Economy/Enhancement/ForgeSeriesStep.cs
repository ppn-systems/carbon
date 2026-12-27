// Copyright (c) 2026 PPN Systems. All rights reserved.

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
/// applies, and the series ends when the item rises above where it began or breaks.
/// </summary>
internal struct ForgeSeriesStep(
    ItemRules rules, Wallet wallet, InventoryContainer inventory, ForgeSeriesOrder order, GameplayKey key, ulong tick, ulong ownerId,
    ulong nonce, ForgeSeriesReport report) : ISeriesStep
{
    /// <summary>Gets the number of the last roll stream taken.</summary>
    public ulong Nonce { get; private set; } = nonce;

    /// <summary>Gets why the first attempt was refused, when it was.</summary>
    public ForgeReadiness Refusal { get; private set; }

    public SeriesStop Shortage()
    {
        ForgeReadiness readiness = ForgeEnhancer.Examine(
            rules, wallet, inventory, order.SlotIndex, this.ScrollForNext(), out _, out _);
        if (readiness == ForgeReadiness.Ready)
        {
            return SeriesStop.None;
        }

        if (report.Attempts == 0)
        {
            this.Refusal = readiness;
        }

        return readiness switch
        {
            ForgeReadiness.ShortOfGold => SeriesStop.ShortOfGold,
            ForgeReadiness.ShortOfProtection => SeriesStop.ShortOfProtection,
            ForgeReadiness.ShortOfMaterial => SeriesStop.ShortOfMaterial,
            ForgeReadiness.Ready or ForgeReadiness.NotForgeable or ForgeReadiness.ScrollMisfit or _ => SeriesStop.CountUsed,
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
            : attempt.NewLevel > report.LevelBefore ? SeriesStop.Reached
            : SeriesStop.None;
    }

    // The first attempt takes the scroll as picked, so that a scroll that cannot apply is refused; later ones spend it
    // only on the rows it can change something on (a dropped item may stand where nothing can be lost).
    private readonly uint ScrollForNext()
    {
        if (order.ProtectionItemId == 0U || report.Attempts == 0)
        {
            return order.ProtectionItemId;
        }

        ItemSlot target = inventory.GetSlot(order.SlotIndex);
        return ItemEnhancementPolicy.TryGetStep(rules, in target, out EnhancementStep? row) &&
            rules.Enhancement.TryGetProtection(order.ProtectionItemId, out EnhancementProtection protection) &&
            !protection.AppliesTo(row)
                ? 0U
                : order.ProtectionItemId;
    }
}
