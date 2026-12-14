// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Npgsql;
using NpgsqlTypes;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of per-character Codex &amp; Cosmetic Wardrobe state (<c>character_codex</c>, ADR-079).</summary>
public sealed class PostgresCodexStore : ICodexStore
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
            kills_blob = EXCLUDED.kills_blob,
            discovered_biome_mask = EXCLUDED.discovered_biome_mask,
            discovered_items_blob = EXCLUDED.discovered_items_blob,
            updated_at_utc = EXCLUDED.updated_at_utc;
        """;

    private readonly NpgsqlDataSource _dataSource;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="PostgresCodexStore"/> class.</summary>
    /// <param name="dataSource">Npgsql data source.</param>
    /// <param name="time">Optional time provider for <c>updated_at_utc</c>.</param>
    public PostgresCodexStore(NpgsqlDataSource dataSource, TimeProvider? time = null)
    {
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<CharacterCodexRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(LoadSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("charId", NpgsqlDbType.Uuid) { Value = characterId });

        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        byte[] killsBlob = await reader.IsDBNullAsync(0, ct).ConfigureAwait(false) ? [] : (byte[])reader.GetValue(0);
        uint biomeMask = unchecked((uint)reader.GetInt64(1));
        byte[] itemsBlob = await reader.IsDBNullAsync(2, ct).ConfigureAwait(false) ? [] : (byte[])reader.GetValue(2);
        DateTimeOffset updatedAt = await reader.GetFieldValueAsync<DateTimeOffset>(3, ct).ConfigureAwait(false);

        return new CharacterCodexRecord(
            characterId,
            killsBlob,
            biomeMask,
            itemsBlob,
            updatedAt);
    }

    /// <inheritdoc/>
    public async Task UpsertAsync(CharacterCodexRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(UpsertSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("charId", NpgsqlDbType.Uuid) { Value = record.CharacterId });
        _ = cmd.Parameters.Add(new NpgsqlParameter("killsBlob", NpgsqlDbType.Bytea) { Value = record.KillsBlob });
        _ = cmd.Parameters.Add(new NpgsqlParameter("biomeMask", NpgsqlDbType.Bigint) { Value = unchecked((long)record.DiscoveredBiomeMask) });
        _ = cmd.Parameters.Add(new NpgsqlParameter("itemsBlob", NpgsqlDbType.Bytea) { Value = record.DiscoveredItemsBlob });
        _ = cmd.Parameters.Add(new NpgsqlParameter("updated", NpgsqlDbType.TimestampTz) { Value = _time.GetUtcNow() });
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
