// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Codex progress per character in SQL (table <c>character_codex</c>, ADR-079).</summary>
public sealed class SqlCodexStore : ICodexStore
{
    private const string LoadSql = """
        SELECT kills_blob, discovered_biome_mask, discovered_items_blob, fish_records_blob
        FROM character_codex
        WHERE character_id = @charId;
        """;

    private const string UpsertSql = """
        INSERT INTO character_codex (
            character_id, kills_blob, discovered_biome_mask, discovered_items_blob, fish_records_blob)
        VALUES (
            @charId, @killsBlob, @biomeMask, @itemsBlob, @fishBlob)
        ON CONFLICT (character_id)
        DO UPDATE SET
            kills_blob = excluded.kills_blob,
            discovered_biome_mask = excluded.discovered_biome_mask,
            discovered_items_blob = excluded.discovered_items_blob,
            fish_records_blob = excluded.fish_records_blob;
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlCodexStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlCodexStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public Task<CharacterCodexRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) =>
        _database.FirstAsync<CharacterCodexRecord>(
            LoadSql,
            reader => new CharacterCodexRecord(
                characterId,
                reader.IsDBNull(0) ? [] : (byte[])reader.GetValue(0),
                unchecked((uint)reader.Number(1)),
                reader.IsDBNull(2) ? [] : (byte[])reader.GetValue(2),
                (byte[])reader.GetValue(3)),
            ct,
            ("@charId", _database.IdValue(characterId)));

    /// <inheritdoc/>
    public Task UpsertAsync(CharacterCodexRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _database.ExecuteAsync(
            UpsertSql,
            ct,
            ("@charId", _database.IdValue(record.CharacterId)),
            ("@killsBlob", record.KillsBlob),
            ("@biomeMask", unchecked((long)record.DiscoveredBiomeMask)),
            ("@itemsBlob", record.DiscoveredItemsBlob),
            ("@fishBlob", record.FishRecordsBlob));
    }
}
