// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Networking.Player.Inventory;

/// <summary>What the selected hotbar slot holds.</summary>
/// <param name="Slot">The selected slot.</param>
/// <param name="Stack">What lies in it.</param>
/// <param name="Item">The item's archetype, <c>null</c> for an empty or unknown one.</param>
internal readonly record struct HeldItem(byte Slot, ItemSlot Stack, ItemArchetype? Item);
