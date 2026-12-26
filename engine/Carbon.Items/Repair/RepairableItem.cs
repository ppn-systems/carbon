// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Definitions;

namespace Carbon.Items.Repair;

/// <summary>An item some family repairs.</summary>
internal readonly record struct RepairableItem(RepairFamily Family, ItemCatalogEntry Item);
