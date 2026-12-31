// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Gems;

/// <summary>One action asked of the gem workshop and the slots it is about.</summary>
/// <param name="Action">What to do.</param>
/// <param name="SlotIndex">The item to socket or unsocket (bag or equipped), or the bag slot of the rough gem or gem.</param>
/// <param name="SocketIndex">Socket of an insert or removal.</param>
/// <param name="GemSlotIndex">Bag slot of the gem an insert takes.</param>
public readonly record struct SocketOrder(SocketAction Action, int SlotIndex, int SocketIndex = 0, int GemSlotIndex = 0);
