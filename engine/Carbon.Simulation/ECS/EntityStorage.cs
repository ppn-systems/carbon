// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;

namespace Carbon.Simulation.ECS;

/// <summary>
/// Every component pool and attachment store of one registry, each at the index of the type it holds.
/// </summary>
internal sealed class EntityStorage
{
    private static int s_nextTypeId;

    private ISlotStorage?[] _storages = new ISlotStorage?[16];

    private static class TypeId<T>
    {
        public static readonly int Id = Interlocked.Increment(ref s_nextTypeId) - 1;
    }

    /// <summary>
    /// Gets the place of the storage for <typeparamref name="T"/>, <see langword="null"/> until its caller puts one there.
    /// </summary>
    /// <typeparam name="T">The component or attachment type.</typeparam>
    public ref ISlotStorage? Of<T>()
    {
        int typeId = TypeId<T>.Id;
        if (typeId >= _storages.Length)
        {
            int nextSize = _storages.Length;
            while (nextSize <= typeId)
            {
                nextSize *= 2;
            }

            Array.Resize(ref _storages, nextSize);
        }

        return ref _storages[typeId];
    }

    /// <summary>Drops everything a slot holds.</summary>
    public void RemoveSlot(int slot)
    {
        ISlotStorage?[] storages = _storages;
        for (int i = 0; i < storages.Length; i++)
        {
            storages[i]?.RemoveSlot(slot);
        }
    }

    /// <summary>Makes every storage hold slots up to <paramref name="capacity"/>.</summary>
    public void GrowSlots(int capacity)
    {
        for (int i = 0; i < _storages.Length; i++)
        {
            _storages[i]?.GrowSlots(capacity);
        }
    }
}
