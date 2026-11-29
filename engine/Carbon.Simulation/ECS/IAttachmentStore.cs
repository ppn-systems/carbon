// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Simulation.ECS;

/// <summary>
/// Non-generic abstraction allowing <see cref="EntityRegistry"/> to clean up and resize reference-type attachment stores.
/// </summary>
internal interface IAttachmentStore
{
    void RemoveBySlot(int entityId);

    void GrowEntityCapacity(int newCapacity);

    void Clear();
}
