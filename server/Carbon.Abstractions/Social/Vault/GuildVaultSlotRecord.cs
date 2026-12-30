// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Abstractions.Social.Vault;

/// <summary>One vault slot (ADR-085). An empty <paramref name="Item"/> clears the slot when written.</summary>
/// <param name="Slot">Zero-based vault slot.</param>
/// <param name="Item">The stack, with every field of the bag stack it came from.</param>
public readonly record struct GuildVaultSlotRecord(byte Slot, ItemSlot Item);
