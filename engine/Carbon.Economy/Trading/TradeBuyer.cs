// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Currency;
using Carbon.Items.Containers;

namespace Carbon.Economy.Trading;

/// <summary>What a buyer pays from and receives into.</summary>
/// <param name="Wallet">Buyer wallet.</param>
/// <param name="Inventory">Buyer inventory.</param>
/// <param name="SlotLimit">Only the first this many inventory slots receive items (the bag).</param>
public readonly record struct TradeBuyer(Wallet Wallet, InventoryContainer Inventory, int SlotLimit);
