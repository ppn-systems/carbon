// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>One socket action the player confirmed on the forge window (ADR-093).</summary>
/// <param name="Action">What to do.</param>
/// <param name="SlotIndex">Item slot, or the slot of the rough gem or gem.</param>
/// <param name="SocketIndex">Socket of an insert or removal.</param>
/// <param name="GemSlotIndex">Bag slot of the gem an insert takes.</param>
/// <param name="IsValid">Whether there is anything to send.</param>
public readonly record struct SocketRequest(SocketAction Action, ushort SlotIndex, byte SocketIndex, ushort GemSlotIndex, bool IsValid = true);
