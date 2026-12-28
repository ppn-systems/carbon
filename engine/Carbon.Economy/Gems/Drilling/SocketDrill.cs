// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Economy.Series;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Gems.Drilling;

/// <summary>
/// Runs one attempt at drilling the next socket of an item (ADR-197 D6): every check passes before anything is spent; then
/// the gold and one drill bit are taken and the server rolls. A miss takes the cost and does nothing else: the item, its
/// level and its gems are never harmed. The caller holds the world lock, persists and replicates.
/// </summary>
public static class SocketDrill
{
    /// <summary>Derives the roll stream of one attempt from the secret roll key (ADR-026).</summary>
    /// <param name="key">Secret roll key of the tick's epoch.</param>
    /// <param name="tick">Server tick.</param>
    /// <param name="ownerId">Character id.</param>
    /// <param name="attemptNonce">Monotonic per-world attempt counter.</param>
    /// <returns>The roll stream.</returns>
    public static DeterministicRandom CreateRandom(in GameplayKey key, ulong tick, ulong ownerId, ulong attemptNonce) =>
        key.CreateRandom(GameplayDomain.Drill, tick, ownerId, attemptNonce);

    /// <summary>Says whether one attempt on the item in <paramref name="slotIndex"/> can run. Spends nothing.</summary>
    /// <param name="rules">Item rules holding the drill numbers.</param>
    /// <param name="wallet">Wallet that would pay the gold fee.</param>
    /// <param name="inventory">Inventory holding the item and the drill bits.</param>
    /// <param name="slotIndex">Slot of the item, bag or worn.</param>
    public static DrillReadiness Examine(ItemRules rules, Wallet wallet, InventoryContainer inventory, int slotIndex)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(inventory);
        if ((uint)slotIndex >= (uint)inventory.Capacity)
        {
            return DrillReadiness.NotDrillable;
        }

        ItemSlot target = inventory.GetSlot(slotIndex);
        if (!CanBeDrilled(rules, in target))
        {
            return DrillReadiness.NotDrillable;
        }

        if (inventory.CountItem(rules.Gems.Drill.BitItemId) <= 0)
        {
            return DrillReadiness.ShortOfBit;
        }

        return wallet.CanAfford(CurrencyKind.Gold, GoldOf(rules, in target)) ? DrillReadiness.Ready : DrillReadiness.ShortOfGold;
    }

    /// <summary>Gets whether <paramref name="item"/> is one piece with a socket its tier still allows.</summary>
    public static bool CanBeDrilled(ItemRules rules, in ItemSlot item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return !item.IsEmpty && item.Quantity == 1 && item.Sockets.Drilled < rules.Gems.GetSocketCount(item.ItemId);
    }

    /// <summary>Gets the gold of one attempt on <paramref name="item"/>.</summary>
    public static long GoldOf(ItemRules rules, in ItemSlot item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Gems.Drill.GoldOf(rules.GetItemTier(item.ItemId));
    }

    /// <summary>Gets how many attempts <paramref name="gold"/> and <paramref name="bits"/> pay for.</summary>
    public static int Payable(long gold, int bits, long price) =>
        AttemptFunds.OfGold(gold, price).LimitedBy(bits, 1).Attempts;

    /// <summary>Makes one attempt on the item in <paramref name="slotIndex"/>.</summary>
    /// <param name="rules">Item rules holding the drill numbers.</param>
    /// <param name="wallet">Wallet charged the gold fee.</param>
    /// <param name="inventory">Inventory holding the item and the drill bits.</param>
    /// <param name="slotIndex">Slot of the item.</param>
    /// <param name="random">Server roll stream.</param>
    /// <param name="tick">Tick recorded on the wallet ledger.</param>
    /// <returns>What happened.</returns>
    public static DrillAttempt TryDrill(
        ItemRules rules,
        Wallet wallet,
        InventoryContainer inventory,
        int slotIndex,
        ref DeterministicRandom random,
        ulong tick = 0)
    {
        DrillReadiness readiness = Examine(rules, wallet, inventory, slotIndex);
        if (readiness != DrillReadiness.Ready)
        {
            return new DrillAttempt(readiness == DrillReadiness.NotDrillable ? OpStatus.Invalid : OpStatus.Conflict);
        }

        ItemSlot target = inventory.GetSlot(slotIndex);
        long gold = GoldOf(rules, in target);
        if (gold > 0L && !wallet.TrySpend(CurrencyKind.Gold, gold, CurrencyReason.Socketing, tick).IsOk)
        {
            return new DrillAttempt(OpStatus.Conflict);
        }

        _ = inventory.TryRemove(rules.Gems.Drill.BitItemId, 1);
        int socket = target.Sockets.Drilled;
        bool opened = random.NextBool(rules.Gems.Drill.ChanceOf(socket));
        if (opened)
        {
            inventory.SetSlot(slotIndex, target with { Sockets = target.Sockets.DrillNext() });
        }

        return new DrillAttempt(OpStatus.Ok, opened, gold);
    }
}
