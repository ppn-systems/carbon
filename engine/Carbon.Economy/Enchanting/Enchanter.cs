// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Enchanting;

/// <summary>
/// Runs one Enchanting panel action atomically (ADR-052). Every check (item kind, scroll grade against item tier, line
/// cap, a non-empty compatible pool within the category budgets, the scroll in the bag, the gold) passes before
/// anything is spent; then the gold and the scroll are taken exactly once and the server rolls on its
/// <see cref="DeterministicRandom"/> stream. A refusal spends nothing. The caller holds the world lock, persists and
/// replicates; clients never roll.
/// </summary>
public static class Enchanter
{
    /// <summary>
    /// Derives the roll stream of one action from the secret roll key (ADR-026), the tick, the character and a per-world
    /// attempt counter, like the forge.
    /// </summary>
    /// <param name="key">Secret roll key of the tick's epoch.</param>
    /// <param name="tick">Server tick.</param>
    /// <param name="ownerId">Character id.</param>
    /// <param name="attemptNonce">Monotonic per-world attempt counter.</param>
    /// <returns>The roll stream.</returns>
    public static DeterministicRandom CreateRandom(in GameplayKey key, ulong tick, ulong ownerId, ulong attemptNonce) =>
        key.CreateRandom(GameplayDomain.Enchant, tick, ownerId, attemptNonce);

    /// <summary>Gets the gold the next enchant of the item in <paramref name="slot"/> costs.</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="slot">The item.</param>
    /// <returns>Gold.</returns>
    public static long GetEnchantGold(ItemRules rules, in ItemSlot slot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Enchantments.Cost.GetEnchantGold(rules.GetItemTier(slot.ItemId), slot.Enchantments.AppliedCount);
    }

    /// <summary>
    /// Runs the action <paramref name="order"/> asks for on its item with its scroll: add one random line, remove a line,
    /// or re-roll its rank.
    /// </summary>
    /// <param name="rules">Item rules (enchant pool, item tiers).</param>
    /// <param name="wallet">Wallet charged the gold.</param>
    /// <param name="inventory">Inventory holding the item and the scroll.</param>
    /// <param name="order">What is asked.</param>
    /// <param name="random">Server roll stream.</param>
    /// <param name="tick">Tick recorded on the wallet ledger.</param>
    /// <returns>What happened.</returns>
    public static EnchantAttempt TryApply(
        ItemRules rules,
        Wallet wallet,
        InventoryContainer inventory,
        in EnchantOrder order,
        ref DeterministicRandom random,
        ulong tick = 0)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(inventory);
        (int slotIndex, uint expectedItemId, EnchantAction action, uint scrollItemId, _) = order;
        if ((uint)slotIndex >= (uint)inventory.Capacity || scrollItemId == 0U)
        {
            return EnchantAttempt.Refused(EnchantError.InvalidRequest, action);
        }

        ItemSlot target = inventory.GetSlot(slotIndex);
        if (target.IsEmpty)
        {
            return EnchantAttempt.Refused(EnchantError.InvalidRequest, action);
        }

        if (expectedItemId != 0U && target.ItemId != expectedItemId)
        {
            return EnchantAttempt.Refused(EnchantError.ItemMismatch, action);
        }

        if (!rules.Items.TryGet(target.ItemId, out ItemArchetype? item) ||
            EnchantmentCatalog.GetTargetKind(item) == EnchantTargets.None ||
            target.Quantity != 1)
        {
            return EnchantAttempt.Refused(EnchantError.NotEnchantable, action);
        }

        EnchantPiece piece = new(target, item, rules.GetItemTier(target.ItemId));
        return action switch
        {
            EnchantAction.Enchant => Enchant(rules, wallet, inventory, in order, in piece, ref random, tick),
            EnchantAction.Cleanse => EditLine(rules.Enchantments, wallet, inventory, in order, in piece, ref random, tick),
            EnchantAction.Reroll => EditLine(rules.Enchantments, wallet, inventory, in order, in piece, ref random, tick),
            _ => EnchantAttempt.Refused(EnchantError.InvalidRequest, action),
        };
    }

    private static EnchantAttempt Enchant(
        ItemRules rules,
        Wallet wallet,
        InventoryContainer inventory,
        in EnchantOrder order,
        in EnchantPiece piece,
        ref DeterministicRandom random,
        ulong tick)
    {
        const EnchantAction action = EnchantAction.Enchant;
        EnchantmentCatalog catalog = rules.Enchantments;
        (ItemSlot target, ItemArchetype item, int tier) = piece;
        ItemEnchantments lines = target.Enchantments;
        uint scrollItemId = order.ScrollItemId;
        int slotIndex = order.SlotIndex;
        if (catalog.Scrolls.GetScrollGrade(scrollItemId) == ScrollGrade.None)
        {
            return EnchantAttempt.Refused(EnchantError.InvalidRequest, action);
        }

        if (!catalog.Scrolls.ScrollReachesTier(scrollItemId, tier))
        {
            return EnchantAttempt.Refused(EnchantError.ScrollTooWeak, action);
        }

        int count = lines.Count;
        if (count >= catalog.GetMaxLines(tier) || count >= ItemEnchantments.MaxLines)
        {
            return EnchantAttempt.Refused(EnchantError.LineCapReached, action);
        }

        if (EnchantPool.PoolWeight(catalog, item, tier, in lines) <= 0)
        {
            return EnchantAttempt.Refused(EnchantError.PoolExhausted, action);
        }

        if (inventory.CountItem(scrollItemId) < 1)
        {
            return EnchantAttempt.Refused(EnchantError.MissingScroll, action);
        }

        long gold = GetEnchantGold(rules, in target);
        EnchantError payment = Pay(wallet, gold, tick);
        if (payment != EnchantError.None)
        {
            return EnchantAttempt.Refused(payment, action);
        }

        // Every check passed: the scroll is taken and the line rolled. The pool is known non-empty, so the roll succeeds.
        _ = inventory.TryRemove(scrollItemId, 1);
        ItemSlot current = inventory.GetSlot(slotIndex);
        _ = EnchantPool.TryRollLine(catalog, item, tier, in lines, catalog.Scrolls.GetRankWeights(scrollItemId), ref random, out EnchantLine line);
        _ = lines.TryAppend(line, out ItemEnchantments next);
        inventory.SetSlot(slotIndex, current with { Enchantments = next });
        return new EnchantAttempt(EnchantError.None, action, target.ItemId, (byte)count, line.EnchantId, line.Rank, gold);
    }

    private static EnchantAttempt EditLine(
        EnchantmentCatalog catalog,
        Wallet wallet,
        InventoryContainer inventory,
        in EnchantOrder order,
        in EnchantPiece piece,
        ref DeterministicRandom random,
        ulong tick)
    {
        (int slotIndex, _, EnchantAction action, uint scrollItemId, int lineIndex) = order;
        (ItemSlot target, _, int tier) = piece;
        ItemEnchantments lines = target.Enchantments;
        uint expectedScroll = action == EnchantAction.Cleanse ? catalog.Scrolls.CleansingScrollId : catalog.Scrolls.RerollScrollId;
        if (expectedScroll == 0U || scrollItemId != expectedScroll)
        {
            return EnchantAttempt.Refused(EnchantError.InvalidRequest, action);
        }

        if ((uint)lineIndex >= (uint)lines.Count || !catalog.TryGet(lines[lineIndex].EnchantId, out EnchantDefinition def))
        {
            return EnchantAttempt.Refused(EnchantError.NoSuchLine, action);
        }

        if (inventory.CountItem(scrollItemId) < 1)
        {
            return EnchantAttempt.Refused(EnchantError.MissingScroll, action);
        }

        long gold = catalog.Cost.GetServiceGold(tier, lines.AppliedCount);
        EnchantError payment = Pay(wallet, gold, tick);
        if (payment != EnchantError.None)
        {
            return EnchantAttempt.Refused(payment, action);
        }

        _ = inventory.TryRemove(scrollItemId, 1);
        ItemSlot current = inventory.GetSlot(slotIndex);
        EnchantLine line = lines[lineIndex];
        if (action == EnchantAction.Cleanse)
        {
            inventory.SetSlot(slotIndex, current with { Enchantments = lines.RemoveAt(lineIndex) });
            return new EnchantAttempt(EnchantError.None, action, target.ItemId, (byte)lineIndex, line.EnchantId, 0, gold);
        }

        float room = catalog.GetBudget(def.Category) - catalog.GetUsedBudget(in lines, def.Category, lineIndex);
        byte rank = EnchantPool.RollRank(def, catalog.Scrolls.RerollWeights, room, ref random);
        inventory.SetSlot(slotIndex, current with { Enchantments = lines.WithRank(lineIndex, rank) });
        return new EnchantAttempt(EnchantError.None, action, target.ItemId, (byte)lineIndex, line.EnchantId, rank, gold);
    }

    private static EnchantError Pay(Wallet wallet, long gold, ulong tick)
    {
        if (gold <= 0L)
        {
            return EnchantError.None;
        }

        if (!wallet.CanAfford(CurrencyKind.Gold, gold) || !wallet.TrySpend(CurrencyKind.Gold, gold, CurrencyReason.Enchanting, tick).IsOk)
        {
            return EnchantError.NotEnoughGold;
        }

        return EnchantError.None;
    }

    // The item an action works on, as it stood when the action began.
    private readonly record struct EnchantPiece(ItemSlot Slot, ItemArchetype Item, int Tier);
}
