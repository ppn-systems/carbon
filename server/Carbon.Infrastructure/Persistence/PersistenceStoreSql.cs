// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Nalix.Abstractions.Primitives;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// Shared SQL statements and <see cref="DbDataReader"/> row mappers used across SQLite and PostgreSQL stores.
/// </summary>
internal static class PersistenceStoreSql
{
    internal const string AccountFindSql = """
        SELECT id, username, normalized_username, password_hash, password_salt, created_at_utc, is_banned
        FROM accounts
        WHERE normalized_username = @norm
        LIMIT 1;
        """;

    internal const string AccountFindByIdSql = """
        SELECT id, username, normalized_username, password_hash, password_salt, created_at_utc, is_banned
        FROM accounts
        WHERE id = @id
        LIMIT 1;
        """;

    internal const string AccountInsertSql = """
        INSERT INTO accounts (id, username, normalized_username, password_hash, password_salt, created_at_utc, is_banned)
        VALUES (@id, @name, @norm, @hash, @salt, @created, @banned)
        ON CONFLICT (normalized_username) DO NOTHING;
        """;

    internal const string ChunkDeltaLoadAllSql = """
        SELECT chunk_x, chunk_y, revision, generator_version, payload, updated_at_utc
        FROM world_chunk_deltas;
        """;

    internal const string TraderStockLoadAllSql = "SELECT trader_key, epoch, sold FROM trader_stock;";

    internal const string BuildPermissionLoadAllSql = "SELECT owner_id, guest_id FROM build_permissions;";

    internal const string BuildPermissionRevokeSql = "DELETE FROM build_permissions WHERE owner_id = @owner AND guest_id = @guest;";

    internal const string GameplaySecretInsertIfAbsentSql = """
        INSERT INTO gameplay_secret (id, secret, created_at_utc)
        VALUES (1, @secret, @created)
        ON CONFLICT (id) DO NOTHING;
        """;

    internal const string GameplaySecretSelectSql = "SELECT secret FROM gameplay_secret WHERE id = 1;";

    internal const string RememberTokenFindSql = """
        SELECT account_id, expires_at_utc FROM remember_tokens WHERE token_hash = @hash LIMIT 1;
        """;

    internal const string RememberTokenDeleteSql = "DELETE FROM remember_tokens WHERE token_hash = @hash;";

    internal static async Task<AccountRecord?> ReadAccountAsync(DbCommand cmd, bool isSqlite, CancellationToken ct)
    {
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        Guid id = isSqlite ? Guid.Parse(reader.GetString(0)) : reader.GetGuid(0);
        Bytes32 hash = PasswordHashColumn.Read(await reader.GetFieldValueAsync<byte[]>(3, ct).ConfigureAwait(false));
        byte[] salt = await reader.GetFieldValueAsync<byte[]>(4, ct).ConfigureAwait(false);
        DateTimeOffset created = isSqlite
            ? DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5))
            : await reader.GetFieldValueAsync<DateTimeOffset>(5, ct).ConfigureAwait(false);
        bool isBanned = isSqlite ? reader.GetInt64(6) != 0 : reader.GetBoolean(6);

        return new AccountRecord(
            id,
            reader.GetString(1),
            reader.GetString(2),
            hash,
            salt,
            created,
            isBanned);
    }

    internal static async Task<IReadOnlyList<PersistedChunkDelta>> ReadChunkDeltasAsync(DbCommand cmd, bool isSqlite, CancellationToken ct)
    {
        List<PersistedChunkDelta> results = [];
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            byte[] payload = await reader.GetFieldValueAsync<byte[]>(4, ct).ConfigureAwait(false);
            DateTimeOffset updated = isSqlite
                ? DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5))
                : await reader.GetFieldValueAsync<DateTimeOffset>(5, ct).ConfigureAwait(false);
            results.Add(new PersistedChunkDelta(
                reader.GetInt32(0),
                reader.GetInt32(1),
                (uint)reader.GetInt64(2),
                (ushort)reader.GetInt32(3),
                payload,
                updated));
        }

        return results;
    }

    internal static async Task<IReadOnlyList<PersistedTraderSales>> ReadTraderStocksAsync(DbCommand cmd, CancellationToken ct)
    {
        List<PersistedTraderSales> results = [];
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            byte[] sold = await reader.GetFieldValueAsync<byte[]>(2, ct).ConfigureAwait(false);
            results.Add(new PersistedTraderSales(reader.GetInt64(0), reader.GetInt64(1), sold));
        }

        return results;
    }

    internal static async Task<IReadOnlyList<(ulong OwnerId, ulong GuestId)>> ReadBuildPermissionsAsync(DbCommand cmd, CancellationToken ct)
    {
        List<(ulong OwnerId, ulong GuestId)> results = [];
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            ulong ownerId = unchecked((ulong)reader.GetInt64(0));
            ulong guestId = unchecked((ulong)reader.GetInt64(1));
            results.Add((ownerId, guestId));
        }

        return results;
    }

    internal static async Task<RememberTokenRecord?> ReadRememberTokenAsync(DbCommand cmd, Bytes32 tokenHash, bool isSqlite, CancellationToken ct)
    {
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        Guid accountId = isSqlite ? Guid.Parse(reader.GetString(0)) : reader.GetGuid(0);
        DateTimeOffset expires = isSqlite
            ? DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(1))
            : await reader.GetFieldValueAsync<DateTimeOffset>(1, ct).ConfigureAwait(false);
        return new RememberTokenRecord(tokenHash, accountId, expires);
    }
}
