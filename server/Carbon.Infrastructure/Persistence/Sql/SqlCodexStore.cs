// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Codex progress per character in SQL (table <c>character_codex</c>, ADR-079).</summary>
public sealed class SqlCodexStore : ICodexStore
{
    private const string LoadSql = """
        SELECT kills_blob, discovered_biome_mask, discovered_items_blob, updated_at_ms
        FROM character_codex
        WHERE character_id = @charId;
        """;

    private const string UpsertSql = """
        INSERT INTO character_codex (
            character_id, kills_blob, discovered_biome_mask, discovered_items_blob, updated_at_ms)
        VALUES (
            @charId, @killsBlob, @biomeMask, @itemsBlob, @updated)
        ON CONFLICT (character_id)
        DO UPDATE SET
            kills_blob = excluded.kills_blob,
            discovered_biome_mask = excluded.discovered_biome_mask,
            discovered_items_blob = excluded.discovered_items_blob,
            updated_at_ms = excluded.updated_at_ms;
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlCodexStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlCodexStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<CharacterCodexRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, LoadSql, ("@charId", _database.IdValue(characterId)));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        byte[] killsBlob = await reader.IsDBNullAsync(0, ct).ConfigureAwait(false) ? [] : (byte[])reader.GetValue(0);
        uint biomeMask = unchecked((uint)reader.GetInt64(1));
        byte[] itemsBlob = await reader.IsDBNullAsync(2, ct).ConfigureAwait(false) ? [] : (byte[])reader.GetValue(2);

        return new CharacterCodexRecord(characterId, killsBlob, biomeMask, itemsBlob, DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3)));
    }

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
            ("@updated", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
    }
}
