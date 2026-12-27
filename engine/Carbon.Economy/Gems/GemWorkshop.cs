// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Sockets;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Gems;

/// <summary>
/// Runs one forge socket action atomically (ADR-093, ADR-099): insert, remove, cut or combine. Every check passes before
/// anything is spent, so a refusal keeps every item and all gold. Gems move only between sockets and the bag
/// (<c>0..35</c>). The caller holds the world lock, checks the forge, persists and replicates.
/// </summary>
public static class GemWorkshop
{
    /// <summary>Derives the stream of one cut from the secret roll key (ADR-026).</summary>
    /// <param name="key">Secret roll key of the tick's epoch.</param>
    /// <param name="tick">Server tick.</param>
    /// <param name="ownerId">Character id.</param>
    /// <param name="attemptNonce">Monotonic per-world attempt counter.</param>
    /// <returns>The roll stream.</returns>
    public static DeterministicRandom CreateRandom(in GameplayKey key, ulong tick, ulong ownerId, ulong attemptNonce) =>
        key.CreateRandom(GameplayDomain.GemCut, tick, ownerId, attemptNonce);

    /// <summary>Runs <paramref name="action"/>.</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="wallet">Wallet charged the fee.</param>
    /// <param name="inventory">Inventory holding the items.</param>
    /// <param name="action">What to do.</param>
    /// <param name="slotIndex">The item to socket or unsocket (bag or equipped), or the bag slot of the rough gem or gem.</param>
    /// <param name="socketIndex">Socket of an insert or removal.</param>
    /// <param name="gemSlotIndex">Bag slot of the gem an insert takes.</param>
    /// <param name="random">Server roll stream; only a cut draws from it.</param>
    /// <param name="tick">Tick recorded on the wallet ledger.</param>
    /// <returns>What happened.</returns>
    public static SocketAttempt TryApply(
        ItemRules rules,
        Wallet wallet,
        InventoryContainer inventory,
        SocketAction action,
        int slotIndex,
        int socketIndex,
        int gemSlotIndex,
        ref DeterministicRandom random,
        ulong tick = 0)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(inventory);
        if ((uint)slotIndex >= (uint)inventory.Capacity || inventory.GetSlot(slotIndex).IsEmpty)
        {
            return new SocketAttempt(SocketError.InvalidRequest);
        }

        return action switch
        {
            SocketAction.Insert => Insert(rules, wallet, inventory, slotIndex, socketIndex, gemSlotIndex, tick),
            SocketAction.Remove => Remove(rules, wallet, inventory, slotIndex, socketIndex, tick),
            SocketAction.Cut => Cut(rules, inventory, slotIndex, ref random),
            SocketAction.Combine => Combine(rules, inventory, slotIndex),
            _ => new SocketAttempt(SocketError.InvalidRequest),
        };
    }

    private static SocketAttempt Insert(
        ItemRules rules,
        Wallet wallet,
        InventoryContainer inventory,
        int slotIndex,
        int socketIndex,
        int gemSlotIndex,
        ulong tick)
    {
        ItemSlot item = inventory.GetSlot(slotIndex);
        if (item.Quantity != 1 || (uint)socketIndex >= (uint)rules.Gems.GetSocketCount(item.ItemId))
        {
            return new SocketAttempt(SocketError.NotSocketable);
        }

        if (item.Sockets[socketIndex].IsValid)
        {
            return new SocketAttempt(SocketError.SocketFull);
        }

        if (!IsBagSlot(inventory, gemSlotIndex) || gemSlotIndex == slotIndex)
        {
            return new SocketAttempt(SocketError.InvalidRequest);
        }

        ItemSlot loose = inventory.GetSlot(gemSlotIndex);
        Gem gem = Gem.FromItem(loose.ItemId);
        if (loose.IsEmpty || !gem.IsValid)
        {
            return new SocketAttempt(SocketError.NotAGem);
        }

        long gold = rules.Gems.GetInsertGold(rules.GetItemTier(item.ItemId));
        if (!Pay(wallet, gold, tick))
        {
            return new SocketAttempt(SocketError.NotEnoughGold);
        }

        inventory.SetSlot(gemSlotIndex, loose.Quantity > 1 ? loose with { Quantity = loose.Quantity - 1 } : ItemSlot.Empty);
        inventory.SetSlot(slotIndex, item with { Sockets = item.Sockets.With(socketIndex, gem) });
        return new SocketAttempt(SocketError.None, GoldSpent: gold);
    }

    private static SocketAttempt Remove(ItemRules rules, Wallet wallet, InventoryContainer inventory, int slotIndex, int socketIndex, ulong tick)
    {
        ItemSlot item = inventory.GetSlot(slotIndex);
        if ((uint)socketIndex >= (uint)rules.Gems.GetSocketCount(item.ItemId))
        {
            return new SocketAttempt(SocketError.NotSocketable);
        }

        Gem gem = item.Sockets[socketIndex];
        if (!gem.IsValid)
        {
            return new SocketAttempt(SocketError.SocketEmpty);
        }

        int target = FindRoom(rules, inventory, gem.ItemId);
        if (target < 0)
        {
            return new SocketAttempt(SocketError.BagFull);
        }

        long gold = rules.Gems.GetRemoveGold(rules.GetItemTier(item.ItemId));
        if (!Pay(wallet, gold, tick))
        {
            return new SocketAttempt(SocketError.NotEnoughGold);
        }

        inventory.SetSlot(slotIndex, item with { Sockets = item.Sockets.With(socketIndex, default) });
        AddOne(inventory, target, gem.ItemId);
        return new SocketAttempt(SocketError.None, gem.ItemId, gold);
    }

    private static SocketAttempt Cut(ItemRules rules, InventoryContainer inventory, int slotIndex, ref DeterministicRandom random)
    {
        ItemSlot rough = inventory.GetSlot(slotIndex);
        if (!IsBagSlot(inventory, slotIndex) || rough.ItemId != rules.Gems.RoughGemItemId || !rough.IsStackable)
        {
            return new SocketAttempt(SocketError.NotAGem);
        }

        // The room must not depend on the roll: otherwise a full bag with one half stack of rubies would reroll for free
        // until a ruby came up.
        if (rough.Quantity > 1 && !HasRoomForAnyCut(rules, inventory))
        {
            return new SocketAttempt(SocketError.BagFull);
        }

        Gem gem = Gem.Of((GemKind)random.NextInt(0, Gem.Kinds), 1);
        inventory.SetSlot(slotIndex, rough.Quantity > 1 ? rough with { Quantity = rough.Quantity - 1 } : ItemSlot.Empty);
        AddOne(inventory, FindRoom(rules, inventory, gem.ItemId), gem.ItemId);
        return new SocketAttempt(SocketError.None, gem.ItemId);
    }

    private static SocketAttempt Combine(ItemRules rules, InventoryContainer inventory, int slotIndex)
    {
        ItemSlot first = inventory.GetSlot(slotIndex);
        Gem gem = Gem.FromItem(first.ItemId);
        if (!IsBagSlot(inventory, slotIndex) || !gem.IsValid || gem.Level >= Gem.Levels)
        {
            return new SocketAttempt(SocketError.NotAGem);
        }

        int bag = Math.Min(PlayerInventoryLayout.BagLimit, inventory.Capacity);
        int held = 0;
        for (int i = 0; i < bag; i++)
        {
            ItemSlot slot = inventory.GetSlot(i);
            held += slot.ItemId == first.ItemId && !slot.IsEmpty ? slot.Quantity : 0;
        }

        if (held < rules.Gems.CombineCount)
        {
            return new SocketAttempt(SocketError.NotEnoughGems);
        }

        Span<ItemSlot> before = stackalloc ItemSlot[PlayerInventoryLayout.BagLimit];
        for (int i = 0; i < bag; i++)
        {
            before[i] = inventory.GetSlot(i);
        }

        // The named stack first, then the others in bag order.
        int left = Take(inventory, slotIndex, rules.Gems.CombineCount);
        for (int i = 0; i < bag && left > 0; i++)
        {
            if (inventory.GetSlot(i).ItemId == first.ItemId)
            {
                left = Take(inventory, i, left);
            }
        }

        Gem result = Gem.Of(gem.Kind, gem.Level + 1);
        int target = FindRoom(rules, inventory, result.ItemId);
        if (target < 0)
        {
            for (int i = 0; i < bag; i++)
            {
                inventory.SetSlot(i, in before[i]);
            }

            return new SocketAttempt(SocketError.BagFull);
        }

        AddOne(inventory, target, result.ItemId);
        return new SocketAttempt(SocketError.None, result.ItemId);
    }

    private static bool IsBagSlot(InventoryContainer inventory, int slot) =>
        (uint)slot < (uint)Math.Min(PlayerInventoryLayout.BagLimit, inventory.Capacity);

    private static bool HasRoomForAnyCut(ItemRules rules, InventoryContainer inventory)
    {
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            if (FindRoom(rules, inventory, Gem.Of((GemKind)kind, 1).ItemId) < 0)
            {
                return false;
            }
        }

        return true;
    }

    private static int Take(InventoryContainer inventory, int slotIndex, int count)
    {
        ItemSlot slot = inventory.GetSlot(slotIndex);
        int taken = Math.Min(count, slot.Quantity);
        inventory.SetSlot(slotIndex, slot.Quantity > taken ? slot with { Quantity = slot.Quantity - taken } : ItemSlot.Empty);
        return count - taken;
    }

    // The bag slot one more unit fits in: a stack with room first, then an empty slot; -1 for a full bag.
    private static int FindRoom(ItemRules rules, InventoryContainer inventory, uint itemId)
    {
        int bag = Math.Min(PlayerInventoryLayout.BagLimit, inventory.Capacity);
        int empty = -1;
        for (int i = 0; i < bag; i++)
        {
            ItemSlot slot = inventory.GetSlot(i);
            if (slot.IsEmpty)
            {
                empty = empty < 0 ? i : empty;
            }
            else if (slot.ItemId == itemId && slot.IsStackable && slot.Quantity < rules.GetMaxStackSize(itemId))
            {
                return i;
            }
        }

        return empty;
    }

    private static void AddOne(InventoryContainer inventory, int slotIndex, uint itemId)
    {
        ItemSlot slot = inventory.GetSlot(slotIndex);
        inventory.SetSlot(slotIndex, slot.IsEmpty ? new ItemSlot(itemId, 1) : slot with { Quantity = slot.Quantity + 1 });
    }

    private static bool Pay(Wallet wallet, long gold, ulong tick) =>
        gold <= 0L || (wallet.CanAfford(CurrencyKind.Gold, gold) && wallet.TrySpend(CurrencyKind.Gold, gold, CurrencyReason.Socketing, tick).IsOk);
}
