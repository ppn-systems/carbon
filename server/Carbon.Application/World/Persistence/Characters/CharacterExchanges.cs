// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Persistence.Characters;

/// <summary>
/// Who exchanged items with something saved apart from their bag, and whether that is saved yet. Call under the world lock.
/// </summary>
internal sealed class CharacterExchanges : IExchangeMarks
{
    /// <summary>Characters that traded and are not yet part of a save batch with their partner (ADR-059 D4).</summary>
    private readonly HashSet<Guid> _traded = [];

    /// <summary>
    /// Characters that exchanged items with a chest, a furnace, a plot, a build or a trade partner whose row is not yet
    /// saved: <see cref="_exchanged"/> until collected, <see cref="_exchangeSaving"/> until that save commits.
    /// </summary>
    private readonly HashSet<Guid> _exchanged = [];
    private readonly Dictionary<Guid, CharacterRecord> _exchangeSaving = new();

    /// <summary>The character traded: it and its partner are dirty and go into the next batch together.</summary>
    public void MarkTraded(Guid characterId)
    {
        _ = _traded.Add(characterId);
        _ = _exchanged.Add(characterId);
    }

    /// <summary>The character's bag and a chunk or plot row changed against each other: both go into one save.</summary>
    public void MarkExchanged(Guid characterId) => _ = _exchanged.Add(characterId);

    /// <summary>Gets whether something the character exchanged items with is not yet saved together with it.</summary>
    public bool OwesExchange(Guid characterId) => _exchanged.Contains(characterId) || _exchangeSaving.ContainsKey(characterId);

    /// <summary>Gets whether a trade of the character is not yet in a save batch.</summary>
    public bool OwesTrade(Guid characterId) => _traded.Contains(characterId);

    /// <summary>The record went into a save batch.</summary>
    public void Collected(CharacterRecord record)
    {
        _ = _traded.Remove(record.Id);
        if (_exchanged.Remove(record.Id))
        {
            _exchangeSaving[record.Id] = record;
        }
    }

    /// <summary>The save of the record finished; a later record of the character stays.</summary>
    public void Released(CharacterRecord record)
    {
        if (_exchangeSaving.TryGetValue(record.Id, out CharacterRecord? exchange) && ReferenceEquals(exchange, record))
        {
            _ = _exchangeSaving.Remove(record.Id);
        }
    }

    /// <summary>The save of the character failed: its exchange is unsaved again. Call before <see cref="Released"/>.</summary>
    public void Failed(Guid characterId)
    {
        if (_exchangeSaving.ContainsKey(characterId))
        {
            _ = _exchanged.Add(characterId);
        }
    }

    /// <summary>The character is no longer this world's to write. Returns whether an exchange of it was unsaved.</summary>
    public bool Forget(Guid characterId)
    {
        bool owed = this.OwesExchange(characterId);
        _ = _traded.Remove(characterId);
        _ = _exchanged.Remove(characterId);
        _ = _exchangeSaving.Remove(characterId);
        return owed;
    }
}
