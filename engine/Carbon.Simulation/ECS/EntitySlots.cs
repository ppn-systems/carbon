// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Carbon.Simulation.ECS;

/// <summary>
/// Which entity slots are alive: their generations and the dense list of the living. A freed slot is taken again in the
/// order it was freed, before a slot never used.
/// </summary>
internal sealed class EntitySlots
{
    private readonly Queue<int> _free = new(512);
    private readonly List<Entity> _active;
    private int[] _generations;

    // Index of a slot's entity in _active, -1 while the slot is free.
    private int[] _activeIndices;
    private int _highestId;

    public EntitySlots(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        this.Capacity = capacity;
        _active = new List<Entity>(capacity);

        // Slot 0 is reserved for Entity.Null
        _generations = new int[capacity + 1];
        _activeIndices = new int[capacity + 1];
        Array.Fill(_generations, 1, 1, capacity);
        Array.Fill(_activeIndices, -1);
    }

    /// <summary>Gets the highest slot there is room for.</summary>
    public int Capacity { get; private set; }

    /// <summary>Gets the living entities. Valid until one is allocated or released.</summary>
    public ReadOnlySpan<Entity> Active => CollectionsMarshal.AsSpan(_active);

    /// <summary>Takes a slot, doubling <see cref="Capacity"/> first when there is none left.</summary>
    public Entity Allocate()
    {
        if (!_free.TryDequeue(out int id))
        {
            _highestId++;
            if (_highestId >= this.Capacity)
            {
                this.Grow(this.Capacity * 2);
            }

            id = _highestId;
        }

        Entity entity = new(id, _generations[id]);
        _activeIndices[id] = _active.Count;
        _active.Add(entity);
        return entity;
    }

    /// <summary>Frees the slot of a living entity, moving the last of the list into its place.</summary>
    public void Release(Entity entity)
    {
        int id = entity.Id;
        _generations[id]++;
        _free.Enqueue(id);

        int index = _activeIndices[id];
        int lastIndex = _active.Count - 1;
        if (index != lastIndex)
        {
            Entity last = _active[lastIndex];
            _active[index] = last;
            _activeIndices[last.Id] = index;
        }

        _activeIndices[id] = -1;
        _active.RemoveAt(lastIndex);
    }

    public bool IsAlive(Entity entity) =>
        entity.Id > 0 && entity.Id <= _highestId && _generations[entity.Id] == entity.Generation && _activeIndices[entity.Id] >= 0;

    /// <summary>Gets the living entity of a slot, or <see cref="Entity.Null"/>.</summary>
    public Entity At(int id) =>
        id > 0 && id <= _highestId && _activeIndices[id] >= 0 ? new Entity(id, _generations[id]) : Entity.Null;

    private void Grow(int capacity)
    {
        int old = this.Capacity;
        this.Capacity = capacity;

        Array.Resize(ref _generations, capacity + 1);
        Array.Resize(ref _activeIndices, capacity + 1);
        Array.Fill(_generations, 1, old + 1, capacity - old);
        Array.Fill(_activeIndices, -1, old + 1, capacity - old);
    }
}
