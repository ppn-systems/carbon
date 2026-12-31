// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.Data.Stores.Identity;

namespace Carbon.Application.World.Persistence.Characters;

/// <summary>Writes character records to their store, each in its turn in the write ledger.</summary>
internal sealed class CharacterRows(CharacterStore store, CharacterWriteLedger writes)
{
    private readonly CharacterStore _store = store ?? throw new ArgumentNullException(nameof(store));

    /// <summary>Saves the records that are not behind what is written already.</summary>
    public Task SaveAsync(IReadOnlyList<CharacterRecord> characters, CancellationToken ct) =>
        writes.WriteAsync(characters, current => current.Count > 0 ? _store.SaveBatchAsync(current, ct) : Task.CompletedTask, ct);

    /// <summary>
    /// Saves a single transferred character record without flushing unrelated dirty chunks or other players (ADR-050).
    /// </summary>
    public Task SaveOneAsync(CharacterRecord character, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(character);
        return this.SaveAsync([character], ct);
    }
}
