// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.World.Core.Persistence;

namespace Carbon.Application.World.Codex;

/// <summary>
/// The newest codex of every character who is in a world or not yet saved, one for all worlds (ADR-079). A zone transfer
/// reads it without waiting for the database. Each snapshot gets a number, and only a number above the last written one is
/// ever written, by one flush at a time across the worlds, so an older snapshot cannot replace a newer row. A record
/// leaves once its character is in no world and the store has it. Thread-safe.
/// </summary>
public sealed class CodexTransferCache
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Entry> _records = [];

    // Worlds the character is in: two for a moment while a transfer is undone, none between two worlds.
    private readonly Dictionary<Guid, int> _holders = [];

    /// <summary>Gets what was found while a codex could not be read, waiting to be added to the stored one.</summary>
    internal CodexUnsaved Unsaved { get; } = new();

    /// <summary>Gets the turns the codex writes of all worlds take.</summary>
    internal FlushTurns Flushes { get; } = new();

    /// <summary>Gets the number of characters with a record.</summary>
    internal int Count
    {
        get
        {
            lock (_gate)
            {
                return _records.Count;
            }
        }
    }

    /// <summary>Stores a newer snapshot of <see cref="CharacterCodexRecord.CharacterId"/>, still to be written.</summary>
    public void Store(CharacterCodexRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        lock (_gate)
        {
            Entry last = _records.GetValueOrDefault(record.CharacterId);
            _records[record.CharacterId] = new Entry(record, last.Number + 1UL, last.Written);
        }
    }

    /// <summary>Attempts to read the latest cached Codex snapshot for <paramref name="characterId"/>.</summary>
    public bool TryGet(Guid characterId, out CharacterCodexRecord? record)
    {
        lock (_gate)
        {
            bool found = _records.TryGetValue(characterId, out Entry entry);
            record = entry.Record;
            return found;
        }
    }

    /// <summary>Keeps a record as the store has it, for a character in a world. A snapshot still to be written stays.</summary>
    internal void StoreSaved(CharacterCodexRecord record)
    {
        lock (_gate)
        {
            if (_records.TryGetValue(record.CharacterId, out Entry last) && last.Written < last.Number)
            {
                return;
            }

            if (_holders.ContainsKey(record.CharacterId))
            {
                _records[record.CharacterId] = new Entry(record, 1UL, 1UL);
            }
            else
            {
                _ = _records.Remove(record.CharacterId);
            }
        }
    }

    /// <summary>Gets the newest snapshot of a character when the store does not have it yet, with its number.</summary>
    internal bool TryGetUnwritten(Guid characterId, out CharacterCodexRecord? record, out ulong number)
    {
        lock (_gate)
        {
            bool unwritten = _records.TryGetValue(characterId, out Entry entry) && entry.Written < entry.Number;
            record = unwritten ? entry.Record : null;
            number = entry.Number;
            return unwritten;
        }
    }

    /// <summary>The store now has snapshot <paramref name="number"/> of the character.</summary>
    internal void MarkWritten(Guid characterId, ulong number)
    {
        lock (_gate)
        {
            if (_records.TryGetValue(characterId, out Entry entry))
            {
                _records[characterId] = entry with { Written = number };
                this.DropIfSavedLocked(characterId);
            }
        }
    }

    /// <summary>A world has the character now.</summary>
    internal void Enter(Guid characterId)
    {
        lock (_gate)
        {
            _holders[characterId] = _holders.GetValueOrDefault(characterId) + 1;
        }
    }

    /// <summary>A world let the character go.</summary>
    internal void Leave(Guid characterId)
    {
        lock (_gate)
        {
            int left = _holders.GetValueOrDefault(characterId) - 1;
            if (left > 0)
            {
                _holders[characterId] = left;
                return;
            }

            _ = _holders.Remove(characterId);
            this.DropIfSavedLocked(characterId);
        }
    }

    private void DropIfSavedLocked(Guid characterId)
    {
        if (!_holders.ContainsKey(characterId) && _records.TryGetValue(characterId, out Entry entry) && entry.Written >= entry.Number)
        {
            _ = _records.Remove(characterId);
        }
    }

    private readonly record struct Entry(CharacterCodexRecord Record, ulong Number, ulong Written);
}
