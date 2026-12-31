// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;

namespace Carbon.Economy.Repair;

/// <summary>The repair a player asks for.</summary>
/// <param name="SlotIndex">Slot of the item.</param>
/// <param name="ExpectedItemId">Item the client saw in the slot (<c>0</c>: any).</param>
/// <param name="Steps">Steps to buy.</param>
/// <param name="Venue">Venue asked for.</param>
public readonly record struct RepairOrder(int SlotIndex, uint ExpectedItemId, int Steps, RepairVenue Venue);
