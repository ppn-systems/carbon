// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Gems;

/// <summary>
/// Runs one forge socket action atomically (ADR-093, ADR-099): insert, remove, cut, combine or combine all. Every check passes before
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

    /// <summary>Runs the action <paramref name="order"/> asks for.</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="wallet">Wallet charged the fee.</param>
    /// <param name="inventory">Inventory holding the items.</param>
    /// <param name="order">What is asked.</param>
    /// <param name="random">Server roll stream; only a cut draws from it.</param>
    /// <param name="tick">Tick recorded on the wallet ledger.</param>
    /// <returns>What happened.</returns>
    public static SocketAttempt TryApply(
        ItemRules rules,
        Wallet wallet,
        InventoryContainer inventory,
        in SocketOrder order,
        ref DeterministicRandom random,
        ulong tick = 0)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(inventory);
        (SocketAction action, int slotIndex, int socketIndex, int gemSlotIndex, GemKind kind) = order;
        if (action == SocketAction.CombineAll)
        {
            return CombineAll(rules, wallet, inventory, kind, tick);
        }

        if ((uint)slotIndex >= (uint)inventory.Capacity || inventory.GetSlot(slotIndex).IsEmpty)
        {
            return new SocketAttempt(SocketError.InvalidRequest);
        }

        return action switch
        {
            SocketAction.Insert => Insert(rules, wallet, inventory, slotIndex, socketIndex, gemSlotIndex, tick),
            SocketAction.Remove => Remove(rules, wallet, inventory, slotIndex, socketIndex, tick),
            SocketAction.Cut => Cut(rules, inventory, slotIndex, ref random),
            SocketAction.Combine => Combine(rules, wallet, inventory, slotIndex, tick),
            SocketAction.CombineAll or _ => new SocketAttempt(SocketError.InvalidRequest),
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

        if (!item.Sockets.IsDrilled(socketIndex))
        {
            return new SocketAttempt(SocketError.NotDrilled);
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
        Gem gem = rules.Gems.GemOf(loose.ItemId);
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

        uint gemItem = rules.Gems.ItemOf(gem);
        int target = FindRoom(rules, inventory, gemItem);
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
        AddOne(inventory, target, gemItem);
        return new SocketAttempt(SocketError.None, gemItem, gold);
    }

    private static SocketAttempt Cut(ItemRules rules, InventoryContainer inventory, int slotIndex, ref DeterministicRandom random)
    {
        ItemSlot rough = inventory.GetSlot(slotIndex);
        if (!IsBagSlot(inventory, slotIndex) || rough.ItemId != rules.Gems.RoughGemItemId || !rough.IsStackable)
        {
            return new SocketAttempt(SocketError.NotAGem);
        }

        // The room must not depend on the roll: otherwise a full bag with a half stack or two would reroll for free until the
        // wanted gems came up.
        if (!HasRoomForAnyCut(rules, inventory, rough.Quantity == 1))
        {
            return new SocketAttempt(SocketError.BagFull);
        }

        Span<uint> cut = stackalloc uint[rules.Gems.CutCount];
        for (int i = 0; i < cut.Length; i++)
        {
            cut[i] = rules.Gems.ItemOf(Gem.Of((GemKind)random.NextInt(0, Gem.Kinds), 1));
        }

        inventory.SetSlot(slotIndex, rough.Quantity > 1 ? rough with { Quantity = rough.Quantity - 1 } : ItemSlot.Empty);
        foreach (uint item in cut)
        {
            AddOne(inventory, FindRoom(rules, inventory, item), item);
        }

        return new SocketAttempt(SocketError.None, cut[0], CutItems: [.. cut]);
    }

    private static SocketAttempt Combine(ItemRules rules, Wallet wallet, InventoryContainer inventory, int slotIndex, ulong tick)
    {
        ItemSlot first = inventory.GetSlot(slotIndex);
        Gem gem = rules.Gems.GemOf(first.ItemId);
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

        long gold = rules.Gems.GetCombineGold(gem.Level + 1);
        if (gold > 0L && !wallet.CanAfford(CurrencyKind.Gold, gold))
        {
            return new SocketAttempt(SocketError.NotEnoughGold);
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
        uint resultItem = rules.Gems.ItemOf(result);
        int target = FindRoom(rules, inventory, resultItem);
        if (target < 0 || !Pay(wallet, gold, tick))
        {
            for (int i = 0; i < bag; i++)
            {
                inventory.SetSlot(i, in before[i]);
            }

            return new SocketAttempt(target < 0 ? SocketError.BagFull : SocketError.NotEnoughGold);
        }

        AddOne(inventory, target, resultItem);
        return new SocketAttempt(SocketError.None, resultItem, gold);
    }

    // Only the bag's loose gems are touched; when what comes out does not all fit, the bag is put back as it was.
    private static SocketAttempt CombineAll(ItemRules rules, Wallet wallet, InventoryContainer inventory, GemKind kind, ulong tick)
    {
        if ((uint)kind >= Gem.Kinds)
        {
            return new SocketAttempt(SocketError.InvalidRequest);
        }

        int bag = Math.Min(PlayerInventoryLayout.BagLimit, inventory.Capacity);
        Span<ItemSlot> before = stackalloc ItemSlot[PlayerInventoryLayout.BagLimit];
        for (int i = 0; i < bag; i++)
        {
            before[i] = inventory.GetSlot(i);
        }

        Span<int> held = stackalloc int[Gem.Levels];
        for (int level = 1; level <= Gem.Levels; level++)
        {
            held[level - 1] = InventoryContainer.CountItem(before[..bag], rules.Gems.ItemOf(Gem.Of(kind, level)));
        }

        Span<int> change = stackalloc int[Gem.Levels];
        CombineQuote quote = GemCombining.Quote(rules.Gems, held, wallet.GetBalance(CurrencyKind.Gold), change);
        if (quote.Count == 0)
        {
            return new SocketAttempt(GemCombining.HasEnough(rules.Gems, held) ? SocketError.NotEnoughGold : SocketError.NotEnoughGems);
        }

        // Every gem that goes leaves first, so that the slots it frees are free for what comes out.
        for (int level = 1; level <= Gem.Levels; level++)
        {
            uint item = rules.Gems.ItemOf(Gem.Of(kind, level));
            for (int i = 0, left = -change[level - 1]; i < bag && left > 0; i++)
            {
                if (inventory.GetSlot(i).ItemId == item && !inventory.GetSlot(i).IsEmpty)
                {
                    left = Take(inventory, i, left);
                }
            }
        }

        for (int level = 1; level <= Gem.Levels; level++)
        {
            uint item = rules.Gems.ItemOf(Gem.Of(kind, level));
            for (int made = 0; made < change[level - 1]; made++)
            {
                int target = FindRoom(rules, inventory, item);
                if (target < 0)
                {
                    Restore(inventory, before[..bag]);
                    return new SocketAttempt(SocketError.BagFull);
                }

                AddOne(inventory, target, item);
            }
        }

        if (!Pay(wallet, quote.Gold, tick))
        {
            Restore(inventory, before[..bag]);
            return new SocketAttempt(SocketError.NotEnoughGold);
        }

        return new SocketAttempt(SocketError.None, rules.Gems.ItemOf(Gem.Of(kind, quote.Highest)), quote.Gold);
    }

    private static void Restore(InventoryContainer inventory, ReadOnlySpan<ItemSlot> before)
    {
        for (int i = 0; i < before.Length; i++)
        {
            inventory.SetSlot(i, in before[i]);
        }
    }

    private static bool IsBagSlot(InventoryContainer inventory, int slot) =>
        (uint)slot < (uint)Math.Min(PlayerInventoryLayout.BagLimit, inventory.Capacity);

    // Whether whatever the cut rolls fits. A kind whose stacks take fewer than the whole cut can need one empty slot more,
    // so the worst roll spreads the gems over as many such kinds as the cut can fill.
    private static bool HasRoomForAnyCut(ItemRules rules, InventoryContainer inventory, bool freesASlot)
    {
        int bag = Math.Min(PlayerInventoryLayout.BagLimit, inventory.Capacity);
        int empty = freesASlot ? 1 : 0;
        for (int i = 0; i < bag; i++)
        {
            empty += inventory.GetSlot(i).IsEmpty ? 1 : 0;
        }

        Span<int> room = stackalloc int[Gem.Kinds];
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            uint item = rules.Gems.ItemOf(Gem.Of((GemKind)kind, 1));
            for (int i = 0; i < bag; i++)
            {
                ItemSlot slot = inventory.GetSlot(i);
                if (!slot.IsEmpty && slot.ItemId == item && slot.IsStackable)
                {
                    room[kind] += Math.Max(0, rules.GetMaxStackSize(item) - slot.Quantity);
                }
            }
        }

        room.Sort();
        int gems = rules.Gems.CutCount;
        int needed = 0;
        for (int kind = 0; kind < Gem.Kinds && gems > room[kind]; kind++)
        {
            gems -= room[kind] + 1;
            needed++;
        }

        return needed <= empty;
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
