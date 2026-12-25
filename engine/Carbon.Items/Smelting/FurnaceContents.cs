// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Items.Smelting;

/// <summary>The three stacks that came out of an emptied furnace; a stack with nothing in it is empty.</summary>
/// <param name="Input">What was waiting to be smelted.</param>
/// <param name="Fuel">The fuel not yet burned.</param>
/// <param name="Output">What had been smelted.</param>
public readonly record struct FurnaceContents(ItemSlot Input, ItemSlot Fuel, ItemSlot Output);
