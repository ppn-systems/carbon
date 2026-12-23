// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// Counts the character saves that are on their way to the store, across every world, so a guild vault commit (ADR-085)
/// is written after all older ones. Thread-safe.
/// </summary>
internal sealed class CharacterWriteLedger
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, (int Count, TaskCompletionSource? Idle)> _writes = [];

    /// <summary>A save of the character was handed out.</summary>
    public void Begin(Guid characterId)
    {
        lock (_gate)
        {
            (int count, TaskCompletionSource? idle) = _writes.GetValueOrDefault(characterId);
            _writes[characterId] = (count + 1, idle);
        }
    }

    /// <summary>A save finished, well or not.</summary>
    public void End(Guid characterId)
    {
        lock (_gate)
        {
            if (!_writes.TryGetValue(characterId, out (int Count, TaskCompletionSource? Idle) entry))
            {
                return;
            }

            if (entry.Count > 1)
            {
                _writes[characterId] = (entry.Count - 1, entry.Idle);
                return;
            }

            _ = _writes.Remove(characterId);
            _ = entry.Idle?.TrySetResult();
        }
    }

    /// <summary>Completes once no save of the character is running.</summary>
    public Task WhenIdleAsync(Guid characterId)
    {
        lock (_gate)
        {
            if (!_writes.TryGetValue(characterId, out (int Count, TaskCompletionSource? Idle) entry))
            {
                return Task.CompletedTask;
            }

            TaskCompletionSource idle = entry.Idle ?? new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _writes[characterId] = (entry.Count, idle);
            return idle.Task;
        }
    }
}
