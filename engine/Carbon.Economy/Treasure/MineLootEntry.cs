// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Definitions;

namespace Carbon.Economy.Treasure;

/// <summary>One thing a mine chest may hold.</summary>
public readonly record struct MineLootEntry(ItemCatalogEntry Item, int Weight, int Min, int Max);
