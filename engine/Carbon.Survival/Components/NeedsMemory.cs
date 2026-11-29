// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Survival.Components;

/// <summary>
/// Static accessors operating on the fixed-capacity mood-memory buffer inside <see cref="NeedsComponent"/>.
/// </summary>
public static class NeedsMemory
{
    /// <summary>
    /// Reads a timed mood memory slot from <paramref name="needs"/>.
    /// </summary>
    /// <param name="needs">The needs component.</param>
    /// <param name="index">Slot index, 0..<see cref="NeedsComponent.MoodMemoryCapacity"/>-1.</param>
    /// <returns>The memory in that slot; inactive slots have <see cref="MoodThought.None"/>.</returns>
    public static MoodMemory GetMemory(in NeedsComponent needs, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, NeedsComponent.MoodMemoryCapacity);
        return needs.Memories[index];
    }

    /// <summary>
    /// Adds or refreshes a timed mood memory on <paramref name="needs"/>. A memory of the same kind is replaced;
    /// otherwise an empty slot is used, or the slot closest to expiring is overwritten.
    /// </summary>
    /// <param name="needs">The needs component to mutate.</param>
    /// <param name="memory">Memory to add.</param>
    public static void AddMemory(ref NeedsComponent needs, MoodMemory memory)
    {
        int target = -1;
        int weakest = 0;
        for (int i = 0; i < NeedsComponent.MoodMemoryCapacity; i++)
        {
            MoodMemory slot = needs.Memories[i];
            if (slot.Thought == memory.Thought && slot.IsActive)
            {
                target = i;
                break;
            }

            if (target < 0 && !slot.IsActive)
            {
                target = i;
            }

            if (slot.RemainingSeconds < needs.Memories[weakest].RemainingSeconds)
            {
                weakest = i;
            }
        }

        needs.Memories[target >= 0 ? target : weakest] = memory;
    }
}
