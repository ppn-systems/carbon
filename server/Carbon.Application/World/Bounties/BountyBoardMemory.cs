// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// The boards that are in memory: a character's stays while they are in a world, it loads or is written, has paid a claim
/// that is not saved yet, or the store has not got it as it is. Its lock is taken inside the world lock, never the other way round.
/// </summary>
internal sealed class BountyBoardMemory
{
    private readonly Dictionary<Guid, BountyBoardEntry> _entries = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _loadTurns = new();

    public Lock Gate { get; } = new();

    public BountyBoardEntry GetOrCreateLocked(Guid characterId)
    {
        if (!_entries.TryGetValue(characterId, out BountyBoardEntry? entry))
        {
            entry = new BountyBoardEntry();
            _entries[characterId] = entry;
        }

        return entry;
    }

    public bool TryGetLocked(Guid characterId, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out BountyBoardEntry? entry) =>
        _entries.TryGetValue(characterId, out entry);

    /// <summary>All boards, for one walk under the lock.</summary>
    public Dictionary<Guid, BountyBoardEntry>.Enumerator EntriesLocked() => _entries.GetEnumerator();

    /// <summary>What makes the loads of one character's board take turns.</summary>
    public SemaphoreSlim LoadTurnOf(Guid characterId) => _loadTurns.GetOrAdd(characterId, static _ => new SemaphoreSlim(1, 1));

    public void DropIfSavedLocked(Guid characterId)
    {
        if (!_entries.TryGetValue(characterId, out BountyBoardEntry? entry) ||
            entry.Holder is not null || entry.PaidBy is not null || entry.IsHydrating || entry.IsWriting || entry.Day.HasChanges)
        {
            return;
        }

        _ = _entries.Remove(characterId);

        // Not disposed: a board request may be waiting on it, and only a release wakes it.
        _ = _loadTurns.TryRemove(characterId, out _);
    }
}
