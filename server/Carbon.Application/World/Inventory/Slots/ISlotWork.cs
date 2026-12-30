// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Inventory.Slots;

/// <summary>One command on the slots of a bag. <see cref="BagWorkRunner"/> runs it under the world lock.</summary>
internal interface ISlotWork
{
    /// <summary>Gets whether the player must stand somewhere for it.</summary>
    bool NeedsPosition { get; }

    /// <summary>Changes the slots and records the changed ones, in the order they are told, or changes nothing.</summary>
    OpStatus ArrangeLocked(PlayerState state, Vector2 position, in WorldCommand command, List<(ushort SlotIndex, ItemSlot Slot)> changed);
}
