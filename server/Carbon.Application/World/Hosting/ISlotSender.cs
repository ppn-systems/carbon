// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Hosting;

/// <summary>Sends changed inventory slots at once, for a request served outside the tick. Call after the world lock is released.</summary>
internal interface ISlotSender
{
    void SendSlots(ulong connectionId, ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots);
}
