// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Crafting.Drilling;
using Carbon.Economy.Gems;
using Carbon.Economy.Gems.Drilling;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting.Gems;

/// <summary>
/// The rules of the gem tab (ADR-093): which of the four actions the chosen piece or gem offers, what it costs and why
/// it cannot run. Nothing is drawn here; the server does the work.
/// </summary>
internal static class GemPlanner
{
    /// <summary>Reads the piece in <paramref name="target"/>.</summary>
    /// <param name="rules">The synced rules.</param>
    /// <param name="slots">What is carried.</param>
    /// <param name="target">The chosen piece.</param>
    /// <param name="socket">The picked socket.</param>
    /// <param name="gem">The picked gem.</param>
    /// <param name="economy">The gold and the station.</param>
    public static GemPlan Plan(ItemRules rules, ReadOnlySpan<ItemSlot> slots, in ItemSlot target, int socket, Gem gem, IWorldEconomyView economy)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(economy);
        if (target.IsEmpty)
        {
            return new GemPlan(target, 0, 0, default, 0, "forge.socket.none", -1, 0, 0, default);
        }

        GemPlan plan = rules.Gems.GetSocketCount(target.ItemId) > 0
            ? PlanSocket(rules, slots, in target, socket, gem, economy.LocalPlayerGold)
            : PlanLoose(rules, slots, in target);
        return economy.IsNearForgeStation() ? plan : plan with { Reason = "forge.station_missing" };
    }

    /// <summary>Gets how many of an item the bag holds.</summary>
    public static int Carried(ReadOnlySpan<ItemSlot> slots, uint itemId) =>
        InventoryContainer.CountItem(slots[..PlayerInventoryLayout.BagLimit], itemId);

    /// <summary>Gets how many gems of <paramref name="kind"/>, of every level, the bag holds.</summary>
    public static int CarriedOfKind(ItemRules rules, ReadOnlySpan<ItemSlot> slots, GemKind kind)
    {
        ArgumentNullException.ThrowIfNull(rules);
        int held = 0;
        for (int level = 1; level <= Gem.Levels; level++)
        {
            held += Carried(slots, rules.Gems.ItemOf(Gem.Of(kind, level)));
        }

        return held;
    }

    /// <summary>Gets the highest level of <paramref name="kind"/> the bag holds, level I when it holds none.</summary>
    public static Gem Best(ItemRules rules, ReadOnlySpan<ItemSlot> slots, GemKind kind)
    {
        ArgumentNullException.ThrowIfNull(rules);
        for (int level = Gem.Levels; level > 1; level--)
        {
            if (Carried(slots, rules.Gems.ItemOf(Gem.Of(kind, level))) > 0)
            {
                return Gem.Of(kind, level);
            }
        }

        return Gem.Of(kind, 1);
    }

    /// <summary>Gets the gem the shelf shows: the picked one, else the best of the first kind the bag holds.</summary>
    public static Gem Shown(ItemRules rules, ReadOnlySpan<ItemSlot> slots, Gem picked)
    {
        if (picked.IsValid)
        {
            return picked;
        }

        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            if (CarriedOfKind(rules, slots, (GemKind)kind) > 0)
            {
                return Best(rules, slots, (GemKind)kind);
            }
        }

        return Gem.Of(GemKind.Ruby, 1);
    }

    private static GemPlan PlanSocket(ItemRules rules, ReadOnlySpan<ItemSlot> slots, in ItemSlot target, int socket, Gem gem, long gold)
    {
        int sockets = rules.Gems.GetSocketCount(target.ItemId);
        int picked = Math.Clamp(socket, 0, sockets - 1);
        int tier = rules.GetItemTier(target.ItemId);
        if (!target.Sockets.IsDrilled(picked))
        {
            return PlanDrill(rules, slots, in target, sockets, gold);
        }
        if (target.Sockets[picked].IsValid)
        {
            long remove = rules.Gems.GetRemoveGold(tier);
            return new GemPlan(target, sockets, picked, SocketAction.Remove, remove, gold >= remove ? null : "forge.not_enough_gold", -1, 0, 0, default);
        }

        long insert = rules.Gems.GetInsertGold(tier);
        int gemSlot = gem.IsValid ? FindInBag(slots, rules.Gems.ItemOf(gem)) : -1;
        string? reason = gold < insert ? "forge.not_enough_gold" : gemSlot < 0 ? "forge.socket.pick_gem" : null;
        return new GemPlan(target, sockets, picked, SocketAction.Insert, insert, reason, gemSlot, 0, 0, default);
    }

    /// <summary>Gets the socket a piece shows first: an open and empty one, else the next to drill.</summary>
    public static int FirstSocket(ItemRules rules, in ItemSlot target)
    {
        ArgumentNullException.ThrowIfNull(rules);
        int sockets = rules.Gems.GetSocketCount(target.ItemId);
        for (int i = 0; i < sockets; i++)
        {
            if (target.Sockets.IsDrilled(i) && !target.Sockets[i].IsValid)
            {
                return i;
            }
        }

        return Math.Max(0, Math.Min(target.Sockets.Drilled, sockets - 1));
    }

    // Sockets open in order: whichever undrilled one is picked, the next is the one to drill.
    private static GemPlan PlanDrill(ItemRules rules, ReadOnlySpan<ItemSlot> slots, in ItemSlot target, int sockets, long gold)
    {
        int next = target.Sockets.Drilled;
        long price = SocketDrill.GoldOf(rules, in target);
        int bits = Carried(slots, rules.Gems.Drill.BitItemId);
        int payable = SocketDrill.Payable(gold, bits, price);
        string? reason = payable > 0 ? null : bits == 0 ? "forge.socket.no_bit" : "forge.not_enough_gold";
        return new GemPlan(target, sockets, next, default, price, reason, -1, 0, 0, default)
        {
            Drill = new DrillQuote(true, rules.Gems.Drill.ChanceOf(next), bits, payable),
        };
    }

    private static GemPlan PlanLoose(ItemRules rules, ReadOnlySpan<ItemSlot> slots, in ItemSlot target)
    {
        Gem loose = rules.Gems.GemOf(target.ItemId);
        int held = Carried(slots, target.ItemId);
        if (!loose.IsValid)
        {
            return new GemPlan(target, 0, 0, SocketAction.Cut, 0, null, -1, held, 0, default);
        }

        // A gem of the last level goes no higher: the server refuses to combine it.
        if (loose.Level >= Gem.Levels)
        {
            return new GemPlan(target, 0, 0, SocketAction.Combine, 0, "forge.socket.none", -1, held, 0, loose);
        }

        int need = rules.Gems.CombineCount;
        return new GemPlan(target, 0, 0, SocketAction.Combine, 0, held >= need ? null : "forge.socket.need_gems", -1, held, need, loose);
    }

    private static int FindInBag(ReadOnlySpan<ItemSlot> slots, uint itemId)
    {
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!slots[i].IsEmpty && slots[i].ItemId == itemId)
            {
                return i;
            }
        }

        return -1;
    }
}
