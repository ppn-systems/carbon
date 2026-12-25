// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.ECS;

/// <summary>
/// What holds something per entity slot, a component pool or an attachment store, as <see cref="EntityStorage"/> sees it
/// without knowing its type.
/// </summary>
internal interface ISlotStorage
{
    /// <summary>Drops what the slot holds, if anything.</summary>
    void RemoveSlot(int slot);

    /// <summary>Makes room for slots up to <paramref name="capacity"/>.</summary>
    void GrowSlots(int capacity);
}
