// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Items.Bags;
using Carbon.Contracts.Items.Bags.S2C;
using Carbon.Economy.Bags;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Actions;

/// <summary>
/// Opens the bag in the hand (ADR-230 D3): room for the largest draw first, then the draw, then the bag out and its
/// contents in. Called only under the world lock, so a bag gives once.
/// </summary>
internal sealed class BagUse(
    ItemBagTable? bags, ItemRules rules, RewardDelivery delivery, BagReplicator replicator, HeldItemUse held, GameplayEntropy entropy, WorldTicks ticks)
{
    // Keeps the openings apart from the loot tables that share their domain.
    private const ulong Salt = 0x47414245UL;

    private ulong _ordinal;

    /// <summary>Opens <paramref name="item"/> when it is a bag; returns whether it is one, opened or not.</summary>
    public bool TryUse(PlayerState state, ItemArchetype item, in ItemSlot activeSlot)
    {
        if (item.BagPlaces == 0)
        {
            return false;
        }

        // The client asks the same room before it sends, and says why not.
        if (bags is null || !bags.TryGet(item.Id, out ItemBag? bag) || !ItemBagRoom.Fits(EmptySlots(state), activeSlot.Quantity, item.BagPlaces))
        {
            return true;
        }

        DeterministicRandom random = entropy.KeyAt(ticks.Now).CreateRandom(GameplayDomain.Loot, Salt, ticks.Now, ++_ordinal);
        ItemBagDrop[] drops = bag.Draw(ref random);
        Span<ItemSlot> stacks = stackalloc ItemSlot[drops.Length];
        for (int i = 0; i < stacks.Length; i++)
        {
            stacks[i] = rules.FreshStack(drops[i].ItemId, drops[i].Count);
        }

        // The bag goes and its contents arrive in one change, or neither happens.
        if (delivery.TryExchange(state, state.Session.SelectedHotbarSlot, stacks))
        {
            held.Show(state, in activeSlot, isMeal: false);
            held.Used(state, item.Id, inventoryChanged: true);
            this.Tell(state, bag, drops);
        }

        return true;
    }

    // Once per opening, after the contents are in the bag.
    private void Tell(PlayerState state, ItemBag bag, ReadOnlySpan<ItemBagDrop> drops)
    {
        ItemBagDropWire[] things = new ItemBagDropWire[Math.Min(drops.Length, ItemBagOpenedEvent.MaxDrops)];
        for (int i = 0; i < things.Length; i++)
        {
            things[i] = new ItemBagDropWire { ItemId = (ushort)drops[i].ItemId, Count = (ushort)drops[i].Count };
        }

        Span<uint> others = stackalloc uint[ItemBagOpenedEvent.MaxPassing];
        int count = bag.Others(drops, _ordinal, others);
        ushort[] passing = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            passing[i] = (ushort)others[i];
        }

        replicator.StageBagOpened(state, (ushort)bag.ItemId, things, passing);
    }

    private static int EmptySlots(PlayerState state)
    {
        int empty = 0;
        int count = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        for (int i = 0; i < count; i++)
        {
            if (state.Inventory.GetSlot(i).IsEmpty)
            {
                empty++;
            }
        }

        return empty;
    }
}
