// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Application.World.Replication.Visibility;

/// <summary>
/// When a body that changed is told once more: <see cref="FirstRepeat"/> and <see cref="LastRepeat"/> ticks after its last
/// change (ADR-169). The key is what is owed the word: a body, or a body and the one observer it is new to. Reuses its
/// storage, so the steady state does not allocate.
/// </summary>
internal sealed class RepeatTimetable<TKey>
    where TKey : notnull
{
    /// <summary>Ticks after its last change at which a body is told a second time.</summary>
    private const uint FirstRepeat = 3;

    /// <summary>Ticks after its last change at which a body is told for the last time.</summary>
    private const uint LastRepeat = 15;

    // The tick of the last change of each body still owed a repetition.
    private readonly Dictionary<TKey, uint> _changedAt = new(64);
    private uint _tick;

    /// <summary>Gets whether nothing is owed to any key.</summary>
    public bool IsEmpty => _changedAt.Count == 0;

    /// <summary>Takes note that <paramref name="key"/> changed in this tick.</summary>
    public void NoteChange(TKey key) => _changedAt[key] = _tick;

    /// <summary>Gets whether <paramref name="key"/> is owed a repetition in this tick.</summary>
    public bool IsDue(TKey key) =>
        _changedAt.TryGetValue(key, out uint at) && _tick - at is FirstRepeat or LastRepeat;

    /// <summary>
    /// Gets whether <paramref name="key"/>, to which nothing was said when it was noted, is owed a word in this tick: in
    /// the tick after, and at each repetition.
    /// </summary>
    public bool IsDueFromTheNextTick(TKey key) =>
        _changedAt.TryGetValue(key, out uint at) && _tick - at is 1 or FirstRepeat or LastRepeat;

    /// <summary>Moves to the next tick and forgets the bodies that are owed nothing more.</summary>
    public void NextTick()
    {
        foreach ((TKey key, uint at) in _changedAt)
        {
            if (_tick - at >= LastRepeat)
            {
                _ = _changedAt.Remove(key);
            }
        }

        _tick++;
    }
}
