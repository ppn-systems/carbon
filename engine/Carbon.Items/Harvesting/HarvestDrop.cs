// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Items.Containers;

namespace Carbon.Items.Harvesting;

/// <summary>One stack a broken prop leaves.</summary>
/// <param name="Item">The stack.</param>
/// <param name="Offset">Where it falls, from the centre of the prop's tile.</param>
public readonly record struct HarvestDrop(ItemSlot Item, Vector2 Offset);
