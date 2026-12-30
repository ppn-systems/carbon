// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Application.World.Farming.Harvesting;

/// <summary>What a player holds while working: the hotbar slot, the stack in it and the code of its item.</summary>
internal readonly record struct HeldTool(byte SlotIndex, ItemSlot Stack, string Code);
