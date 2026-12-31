// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Currency;
using Carbon.Items.Containers;

namespace Carbon.Economy.Series;

/// <summary>What a series of attempts spends from.</summary>
/// <param name="Wallet">Wallet charged the gold fees.</param>
/// <param name="Inventory">Inventory holding the item and what the attempts use up.</param>
public readonly record struct Holdings(Wallet Wallet, InventoryContainer Inventory);
