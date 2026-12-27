// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Sockets;

namespace Carbon.Economy.Tests;

/// <summary>Shared setup of the gem tests: the shipped config, a bag and a wallet.</summary>
internal static class GemKit
{
    public static GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));

    public static uint Id(string code) => Economy.Items.ResolveId(code);

    public static uint GemId(GemKind kind, int level) => Economy.ItemRules.Gems.ItemOf(Gem.Of(kind, level));

    public static InventoryContainer Bag(params (int Slot, ItemSlot Item)[] items)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        foreach ((int slot, ItemSlot item) in items)
        {
            bag.SetSlot(slot, in item);
        }

        return bag;
    }

    /// <summary>A piece with every socket its tier allows drilled, holding <paramref name="gems"/> in order.</summary>
    public static ItemSlot Gear(string code, params Gem[] gems)
    {
        ItemSockets sockets = default;
        for (int i = 0; i < Economy.ItemRules.Gems.GetSocketCount(Id(code)); i++)
        {
            sockets = sockets.DrillNext();
        }

        for (int i = 0; i < gems.Length; i++)
        {
            sockets = sockets.With(i, gems[i]);
        }

        return new ItemSlot(Id(code), 1, InstanceId: 9UL, Durability: 50f, Sockets: sockets);
    }

    /// <summary>The same piece as it comes: no socket drilled.</summary>
    public static ItemSlot Fresh(string code) => Gear(code) with { Sockets = default };

    public static Wallet Wallet(long gold)
    {
        Wallet wallet = new(1UL);
        if (gold > 0)
        {
            _ = wallet.TryCredit(CurrencyKind.Gold, gold, CurrencyReason.Admin);
        }

        return wallet;
    }
}
