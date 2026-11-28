// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Simulation.ECS;

/// <summary>
/// Non-generic pool contract allowing <see cref="EntityRegistry"/> to manage heterogeneous component pools
/// without runtime reflection or boxing.
/// </summary>
internal interface IComponentPool
{
    void RemoveBySlot(int slotId);

    void GrowEntityCapacity(int newEntityCapacity);

    void Clear();
}
