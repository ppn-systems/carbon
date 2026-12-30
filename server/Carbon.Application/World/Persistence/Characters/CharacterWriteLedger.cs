// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;

namespace Carbon.Application.World.Persistence.Characters;

/// <summary>
/// Counts the character saves that are on their way to the store, across every world, so a guild vault commit (ADR-085)
/// is written after all older ones; and which characters only one world may save, because it holds farm plots they
/// changed (ADR-103 D9). It also writes the saves of one character one after another and never an older state over a
/// newer one. Thread-safe.
/// </summary>
internal sealed class CharacterWriteLedger
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, (int Count, TaskCompletionSource? Idle)> _writes = [];

    private readonly Dictionary<Guid, object> _owed = [];
    private readonly Dictionary<Guid, long> _finished = [];
    private volatile int _owedCount;
    private readonly Dictionary<Guid, SemaphoreSlim> _turns = [];
    private readonly Dictionary<Guid, DateTimeOffset> _stored = [];
    private long _lastStamp;

    /// <summary>
    /// The time a snapshot of a character is taken at, later than every one before it, also when the clock stands still
    /// or steps back: it orders the states of a character.
    /// </summary>
    public DateTimeOffset Stamp(DateTimeOffset now)
    {
        lock (_gate)
        {
            _lastStamp = Math.Max(now.UtcTicks, _lastStamp + 1L);
            return new DateTimeOffset(_lastStamp, TimeSpan.Zero);
        }
    }

    /// <summary>
    /// Runs <paramref name="write"/> once no other save of these characters is in the store, with the records that are not
    /// older than what the store already holds; a newer save holds what a left out one says.
    /// </summary>
    public async Task WriteAsync(IReadOnlyList<CharacterRecord> records, Func<List<CharacterRecord>, Task> write, CancellationToken ct)
    {
        // Every writer takes its turns in the same order, so two never wait for each other.
        SortedSet<Guid> ids = [];
        foreach (CharacterRecord record in records)
        {
            _ = ids.Add(record.Id);
        }

        SemaphoreSlim[] turns = new SemaphoreSlim[ids.Count];
        lock (_gate)
        {
            int next = 0;
            foreach (Guid id in ids)
            {
                if (!_turns.TryGetValue(id, out SemaphoreSlim? turn))
                {
                    _turns[id] = turn = new SemaphoreSlim(1, 1);
                }

                turns[next++] = turn;
            }
        }

        int taken = 0;
        try
        {
            for (; taken < turns.Length; taken++)
            {
                await turns[taken].WaitAsync(ct).ConfigureAwait(false);
            }

            List<CharacterRecord> current = new(records.Count);
            lock (_gate)
            {
                foreach (CharacterRecord record in records)
                {
                    if (!_stored.TryGetValue(record.Id, out DateTimeOffset held) || record.UpdatedAtUtc >= held)
                    {
                        current.Add(record);
                    }
                }
            }

            await write(current).ConfigureAwait(false);
            lock (_gate)
            {
                foreach (CharacterRecord record in current)
                {
                    _stored[record.Id] = record.UpdatedAtUtc;
                }
            }
        }
        finally
        {
            while (--taken >= 0)
            {
                _ = turns[taken].Release();
            }
        }
    }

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
