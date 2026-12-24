// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// Counts the character saves that are on their way to the store, across every world, so a guild vault commit (ADR-085)
/// is written after all older ones; and which characters only one world may save, because it holds farm plots they
/// changed (ADR-103 D9). Thread-safe.
/// </summary>
internal sealed class CharacterWriteLedger
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, (int Count, TaskCompletionSource? Idle)> _writes = [];

    private readonly Dictionary<Guid, object> _owed = [];
    private readonly Dictionary<Guid, long> _finished = [];
    private volatile int _owedCount;

    /// <summary>Only <paramref name="owner"/> may save the character until <see cref="Settle"/>.</summary>
    public void Owe(Guid characterId, object owner)
    {
        lock (_gate)
        {
            _owed[characterId] = owner;
            _owedCount = _owed.Count;
        }
    }

    /// <summary>The owner saved the character.</summary>
    public void Settle(Guid characterId)
    {
        lock (_gate)
        {
            _ = _owed.Remove(characterId);
            _owedCount = _owed.Count;
        }
    }

    /// <summary>Gets whether another than <paramref name="owner"/> still owes the character its save.</summary>
    public bool IsOwedElsewhere(Guid characterId, object owner)
    {
        if (_owedCount == 0)
        {
            return false;
        }

        lock (_gate)
        {
            return _owed.TryGetValue(characterId, out object? holder) && !ReferenceEquals(holder, owner);
        }
    }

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

            _finished[characterId] = _finished.GetValueOrDefault(characterId) + 1L;

            if (entry.Count > 1)
            {
                _writes[characterId] = (entry.Count - 1, entry.Idle);
                return;
            }

            _ = _writes.Remove(characterId);
            _ = entry.Idle?.TrySetResult();
        }
    }

    /// <summary>Gets how many saves of the character have finished: a row read before the latest may be stale.</summary>
    public long FinishedCount(Guid characterId)
    {
        lock (_gate)
        {
            return _finished.GetValueOrDefault(characterId);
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
