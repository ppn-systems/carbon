// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.Progression;

namespace Carbon.Application.Data.Stores.Progression;

/// <summary>Codex progress per character over <c>Nalix.Database</c> (table <c>character_codex</c>, ADR-079).</summary>
public sealed class CodexStore
{
    private readonly CarbonDatabase _database;

    internal CodexStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads codex progress for <paramref name="characterId"/>.</summary>
    public Task<CharacterCodexRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return _database.ReadAsync(characterId, static (snap, id) =>
            snap.TryFindByKey<Guid, CharacterCodex>(id, out CharacterCodex row)
                ? new CharacterCodexRecord(
                    id, row.KillsBlob, row.DiscoveredBiomeMask, row.DiscoveredItemsBlob, row.FishRecordsBlob)
                : null, ct);
    }

    /// <summary>Upserts codex progress for a character.</summary>
    public Task UpsertAsync(CharacterCodexRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _database.WriteAsync("character_codex", "UPSERT", record, static (tx, r) =>
        {
            tx.Table<Guid, CharacterCodex>().Upsert(new CharacterCodex
            {
                CharacterId = r.CharacterId,
                KillsBlob = r.KillsBlob,
                DiscoveredBiomeMask = r.DiscoveredBiomeMask,
                DiscoveredItemsBlob = r.DiscoveredItemsBlob,
                FishRecordsBlob = r.FishRecordsBlob,
            });
        }, ct);
    }
}
