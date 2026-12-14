// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of per-character Codex &amp; Cosmetic Wardrobe state (<c>character_codex</c>, ADR-079).</summary>
public sealed class SqliteCodexStore : ICodexStore
{
    private const string LoadSql = """
        SELECT kills_blob, discovered_biome_mask, discovered_items_blob, updated_at_utc
        FROM character_codex
        WHERE character_id = @charId;
        """;

    private const string UpsertSql = """
        INSERT INTO character_codex (
            character_id, kills_blob, discovered_biome_mask, discovered_items_blob, updated_at_utc)
        VALUES (
            @charId, @killsBlob, @biomeMask, @itemsBlob, @updated)
        ON CONFLICT (character_id)
        DO UPDATE SET
            kills_blob = excluded.kills_blob,
            discovered_biome_mask = excluded.discovered_biome_mask,
            discovered_items_blob = excluded.discovered_items_blob,
            updated_at_utc = excluded.updated_at_utc;
        """;

    private readonly SqliteConnectionFactory _factory;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="SqliteCodexStore"/> class.</summary>
    /// <param name="factory">SQLite connection factory.</param>
    /// <param name="time">Optional time provider for <c>updated_at_utc</c>.</param>
    public SqliteCodexStore(SqliteConnectionFactory factory, TimeProvider? time = null)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<CharacterCodexRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(LoadSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId.ToString("D"));

        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        byte[] killsBlob = await reader.IsDBNullAsync(0, ct).ConfigureAwait(false) ? [] : (byte[])reader.GetValue(0);
        uint biomeMask = unchecked((uint)reader.GetInt64(1));
        byte[] itemsBlob = await reader.IsDBNullAsync(2, ct).ConfigureAwait(false) ? [] : (byte[])reader.GetValue(2);
        long updatedMs = reader.GetInt64(3);

        return new CharacterCodexRecord(
            characterId,
            killsBlob,
            biomeMask,
            itemsBlob,
            DateTimeOffset.FromUnixTimeMilliseconds(updatedMs));
    }

    /// <inheritdoc/>
    public async Task UpsertAsync(CharacterCodexRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(UpsertSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", record.CharacterId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@killsBlob", record.KillsBlob);
        _ = cmd.Parameters.AddWithValue("@biomeMask", unchecked((long)record.DiscoveredBiomeMask));
        _ = cmd.Parameters.AddWithValue("@itemsBlob", record.DiscoveredItemsBlob);
        _ = cmd.Parameters.AddWithValue("@updated", _time.GetUtcNow().ToUnixTimeMilliseconds());
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
